using DACN_Nhom2.Data;
using DACN_Nhom2.Models;
using DACN_Nhom2.Options;
using DACN_Nhom2.Services.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DACN_Nhom2.Services.Attendance;

public sealed class AttendanceRuleException : Exception
{
    public AttendanceRuleException(string message)
        : base(message)
    {
    }
}

public sealed class AttendanceService
{
    private readonly ApplicationDbContext _db;
    private readonly AttendanceQrService _qr;
    private readonly AttendanceOptions _options;
    private readonly TimeProvider _clock;
    private DateTime Now => _clock.GetUtcNow().UtcDateTime.AddHours(7);

    public AttendanceService(
        ApplicationDbContext db,
        AttendanceQrService qr,
        IOptions<AttendanceOptions> options,
        TimeProvider? clock = null)
    {
        _db = db;
        _qr = qr;
        _options = options.Value;
        _clock = clock ?? TimeProvider.System;
    }

    private async Task AcquireLockAsync()
    {
        // Dùng cùng khóa với module phân công ca.
        // Chỉ gọi sau khi đã mở transaction.
        if (!_db.Database.IsSqlServer())
            return;

        await _db.Database.ExecuteSqlRawAsync(
            """
            DECLARE @Result int;

            EXEC @Result = sys.sp_getapplock
                @Resource = N'DACN_Scheduling_Write',
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = 10000;

            IF @Result < 0
            BEGIN
                THROW 51001,
                    N'Hệ thống đang cập nhật lịch. Vui lòng thử lại.',
                    1;
            END;
            """);
    }

    public async Task<string> RecordAsync(
        int accountId,
        int assignmentId,
        string token)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        await AcquireLockAsync();

        // Kiểm tra lại tại lúc lưu, không chỉ ở trang xem.
        var payload = _qr.Read(token);

        if (payload == null || !await _qr.IsUsableAsync(token))
        {
            throw new AttendanceRuleException(
                "QR đã được sử dụng, thu hồi, hết hạn hoặc không hợp lệ. Hãy quét mã mới tại quầy.");
        }

        var account = await _db.TaiKhoans
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.MaTaiKhoan == accountId &&
                x.TrangThai == "Hoạt động");

        if (account == null)
        {
            throw new AttendanceRuleException(
                "Tài khoản không còn hoạt động.");
        }

        var employee = await _db.NhanViens
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.MaTaiKhoan == accountId &&
                x.TrangThai == "Đang làm");

        if (employee == null)
        {
            throw new AttendanceRuleException(
                "Tài khoản chưa gắn với nhân viên đang làm việc.");
        }

        var assignment = await _db.PhanCongCas
            .Include(x => x.MaCaNavigation)
            .Include(x => x.ChamCong)
            .FirstOrDefaultAsync(x =>
                x.MaPhanCong == assignmentId &&
                x.MaNhanVien == employee.MaNhanVien);

        if (assignment == null)
        {
            throw new AttendanceRuleException(
                "Không tìm thấy phân công của bạn.");
        }

        if (assignment.TrangThai == "Đã hủy" ||
            assignment.TrangThai == "Nghỉ")
        {
            throw new AttendanceRuleException(
                "Phân công đã bị hủy hoặc được cho nghỉ.");
        }

        var attendance = assignment.ChamCong;

        // Yêu cầu gửi lặp không ghi lại giờ và không thêm nhật ký.
        if (payload.Loai == "Vào" && attendance?.GioVao != null)
        {
            throw new AttendanceRuleException(attendance.GioRa != null
                ? "Ca này đã quét ra và đóng lại. Không thể bắt đầu lại hoặc cộng nối giờ vào ca này."
                : "Ca này đã ghi nhận giờ vào. Giữ nguyên giờ vào ban đầu.");
        }

        if (payload.Loai == "Ra" && attendance?.GioRa != null)
        {
            throw new AttendanceRuleException("Ca này đã ghi nhận giờ ra. Không tạo bản ghi trùng.");
        }

        if (assignment.TrangThai == "Hoàn thành")
        {
            throw new AttendanceRuleException(
                "Phân công đã hoàn thành, không nhận thêm lượt chấm công.");
        }

        var interval = ShiftTimeCalculator.CreateInterval(
            assignment.NgayLam,
            assignment.MaCaNavigation.GioBatDau,
            assignment.MaCaNavigation.GioKetThuc);

        var now = Now;

        if (payload.Loai == "Vào")
        {
            if (now < interval.Start.AddMinutes(
                    -_options.CheckInEarlyMinutes) ||
                now >= interval.End)
            {
                throw new AttendanceRuleException(
                    "Chưa đến khoảng cho phép vào ca hoặc ca đã kết thúc.");
            }

            var otherOpenShifts = await _db.ChamCongCas
                .Include(x => x.PhanCong).ThenInclude(x => x.MaCaNavigation)
                .Where(x =>
                    x.MaPhanCong != assignmentId &&
                    x.PhanCong.MaNhanVien == employee.MaNhanVien &&
                    x.GioVao != null &&
                    x.GioRa == null &&
                    x.PhanCong.TrangThai != "Đã hủy" &&
                    x.PhanCong.TrangThai != "Nghỉ")
                .ToListAsync();

            bool anotherOpenShift = otherOpenShifts.Any(x => now <=
                ShiftTimeCalculator.CreateInterval(x.PhanCong.NgayLam,
                    x.PhanCong.MaCaNavigation.GioBatDau, x.PhanCong.MaCaNavigation.GioKetThuc)
                .End.AddMinutes(_options.CheckOutLateMinutes));

            if (anotherOpenShift)
            {
                throw new AttendanceRuleException(
                    "Bạn còn một ca chưa ghi nhận giờ ra. " +
                    "Hãy kiểm tra ca đó trước.");
            }

            if (attendance == null)
            {
                attendance = new ChamCongCa
                {
                    MaPhanCong = assignment.MaPhanCong,
                    PhanCong = assignment
                };

                assignment.ChamCong = attendance;
                _db.ChamCongCas.Add(attendance);
            }

            attendance.GioVao = now;
        }
        else
        {
            if (attendance?.GioVao == null)
            {
                throw new AttendanceRuleException(
                    "Chưa có giờ vào nên không thể ghi nhận giờ ra.");
            }

            if (now <= attendance.GioVao.Value)
            {
                throw new AttendanceRuleException(
                    "Giờ ra phải sau giờ vào.");
            }

            if (now > interval.End.AddMinutes(
                    _options.CheckOutLateMinutes))
            {
                throw new AttendanceRuleException(
                    "Đã quá thời hạn chấm ra. " +
                    "Cần quản lý kiểm tra dữ liệu thiếu.");
            }

            attendance.GioRa = now;
        }

        AttendanceCalculator.Calculate(
            attendance!,
            _options,
            now);

        _db.NhatKyChamCongs.Add(new NhatKyChamCong
        {
            MaPhanCong = assignmentId,
            ChamCong = attendance!,
            MaTaiKhoan = accountId,
            Loai = payload.Loai,
            ThoiDiem = now
        });

        // UPDATE có điều kiện là hàng rào cuối cùng: cùng một mã chỉ một
        // transaction có thể nhận, kể cả nhiều nhân viên/quầy/máy chủ cùng quét.
        // Nếu SaveChanges thất bại, transaction rollback cả trạng thái QR.
        if (!await _qr.TryConsumeAsync(payload, accountId, assignmentId))
            throw new AttendanceRuleException("QR vừa được sử dụng hoặc hết hạn. Hãy quét mã mới tại quầy.");

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return payload.Loai == "Vào"
            ? $"Đã ghi nhận vào {assignment.MaCaNavigation.TenCa} lúc {now:HH:mm:ss}. " +
              (attendance!.DiTre
                ? $"Đi trễ {AttendanceCalculator.FormatDuration(attendance.SoGiayDiTre ?? 0)}. Ghi nhận vi phạm chuyên cần."
                : "Trong thời gian cho phép, không ghi vi phạm đi trễ.")
            : $"Đã ghi nhận ra ca lúc {now:HH:mm:ss}. " +
              attendance!.KetQua + ". " +
              (attendance.DiTre
                ? $"Đến trễ {AttendanceCalculator.FormatDuration(attendance.SoGiayDiTre ?? 0)}. {attendance.TrangThaiChuyenCan}."
                : "Không vi phạm đi trễ.");
    }

    public async Task ReconcileAsync()
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        await AcquireLockAsync();

        var now = Now;

        // Chỉ đọc bản ghi chưa chốt, kể cả ngoài khoảng 7 ngày. Ca đã chốt giữ nguyên
        // kết quả; ngoại lệ là dữ liệu cũ chưa có số giây đi trễ.
        var openRecords = await _db.ChamCongCas
            .Include(x => x.PhanCong)
                .ThenInclude(x => x.MaCaNavigation)
            .Where(x => !x.DaChot || (x.GioVao != null && x.SoGiayDiTre == null))
            .ToListAsync();

        foreach (var record in openRecords)
        {
            var previous = (
                record.GiayDuocGhiNhan,
                record.DaChot,
                record.DuCa,
                record.KetQua,
                record.PhanCong.TrangThai,
                record.SoGiayDiTre,
                record.DiTre);
            var previousUpdatedAt = record.CapNhatLuc;

            AttendanceCalculator.Calculate(
                record,
                _options,
                now);

            // Không ghi lại những kết quả đã chốt và không đổi.
            if (record.DaChot && previous == (
                    record.GiayDuocGhiNhan,
                    record.DaChot,
                    record.DuCa,
                    record.KetQua,
                    record.PhanCong.TrangThai,
                    record.SoGiayDiTre,
                    record.DiTre))
            {
                record.CapNhatLuc = previousUpdatedAt;
            }
        }

        // Chỉ tạo thông báo thiếu dữ liệu cho lịch gần đây.
        // Không tự chuyển toàn bộ lịch cũ thành vắng mặt.
        var from = DateOnly.FromDateTime(now.AddDays(-7));
        var today = DateOnly.FromDateTime(now);

        var assignmentsWithoutRecord = await _db.PhanCongCas
            .Include(x => x.MaCaNavigation)
            .Where(x =>
                x.NgayLam >= from &&
                x.NgayLam <= today &&
                x.TrangThai != "Đã hủy" &&
                x.TrangThai != "Nghỉ" &&
                x.TrangThai != "Hoàn thành" &&
                x.ChamCong == null)
            .ToListAsync();

        foreach (var assignment in assignmentsWithoutRecord)
        {
            var interval = ShiftTimeCalculator.CreateInterval(
                assignment.NgayLam,
                assignment.MaCaNavigation.GioBatDau,
                assignment.MaCaNavigation.GioKetThuc);

            if (now <= interval.End.AddMinutes(
                    _options.CheckOutLateMinutes))
            {
                continue;
            }

            var record = new ChamCongCa
            {
                MaPhanCong = assignment.MaPhanCong,
                PhanCong = assignment
            };

            AttendanceCalculator.Calculate(
                record,
                _options,
                now);

            _db.ChamCongCas.Add(record);
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task AdjustPunctualityAsync(int managerId, int assignmentId,
        bool exempt, string? reason)
    {
        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > 255)
            throw new AttendanceRuleException("Cần nhập lý do điều chỉnh từ 1 đến 255 ký tự.");
        if (reason.StartsWith(DieuChinhChuyenCan.TienToGioCong, StringComparison.OrdinalIgnoreCase))
            throw new AttendanceRuleException("Lý do không được bắt đầu bằng nhãn dành cho điều chỉnh giờ công.");

        await using var transaction = await _db.Database.BeginTransactionAsync();
        await AcquireLockAsync();

        await RequireManagerAsync(managerId);

        var attendance = await _db.ChamCongCas.Include(x => x.PhanCong)
            .ThenInclude(x => x.MaCaNavigation).SingleOrDefaultAsync(x => x.MaPhanCong == assignmentId);
        if (attendance?.GioVao == null)
            throw new AttendanceRuleException("Ca này chưa có giờ vào để xét chuyên cần.");

        var now = Now;
        AttendanceCalculator.Calculate(attendance, _options, now);
        if (!attendance.DiTre)
            throw new AttendanceRuleException("Ca này không vượt dung sai đi trễ nên không cần miễn vi phạm.");

        attendance.MienViPhamChuyenCan = exempt;
        attendance.LyDoDieuChinhChuyenCan = reason;
        attendance.NguoiDieuChinhChuyenCan = managerId;
        attendance.DieuChinhChuyenCanLuc = now;
        _db.DieuChinhChuyenCans.Add(new DieuChinhChuyenCan
        {
            ChamCong = attendance, MaPhanCong = assignmentId, MaTaiKhoan = managerId,
            MienViPham = exempt, LyDo = reason, ThoiDiem = now
        });

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private async Task RequireManagerAsync(int accountId)
    {
        bool authorized = await _db.TaiKhoans.AnyAsync(x => x.MaTaiKhoan == accountId
            && x.TrangThai == "Hoạt động"
            && (x.MaVaiTroNavigation.TenVaiTro == "Admin" || x.MaVaiTroNavigation.TenVaiTro == "Quản lý"));
        if (!authorized)
            throw new AttendanceRuleException("Chỉ quản lý hoặc quản trị viên đang hoạt động được điều chỉnh chấm công.");
    }

    /// <summary>
    /// Quản lý quyết định giờ công khi thiếu lượt quét hoặc cần sửa kết quả đã chốt.
    /// Không sửa giờ quét. Dùng chung nhật ký DieuChinhChuyenCan, giờ trước/sau nằm trong LyDo.
    /// </summary>
    public async Task AdjustCreditAsync(int managerId, int assignmentId, int minutes, string? reason)
    {
        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > 200)
            throw new AttendanceRuleException("Cần nhập lý do điều chỉnh giờ công từ 1 đến 200 ký tự.");

        await using var transaction = await _db.Database.BeginTransactionAsync();
        await AcquireLockAsync();
        await RequireManagerAsync(managerId);

        var attendance = await _db.ChamCongCas.Include(x => x.PhanCong)
            .ThenInclude(x => x.MaCaNavigation).SingleOrDefaultAsync(x => x.MaPhanCong == assignmentId);
        if (attendance == null)
            throw new AttendanceRuleException("Ca này chưa có hồ sơ chấm công.");
        if (attendance.PhanCong.TrangThai is "Đã hủy" or "Nghỉ")
            throw new AttendanceRuleException("Phân công đã hủy hoặc nghỉ, không tính giờ công.");

        var now = Now;
        var interval = ShiftTimeCalculator.CreateInterval(attendance.PhanCong.NgayLam,
            attendance.PhanCong.MaCaNavigation.GioBatDau, attendance.PhanCong.MaCaNavigation.GioKetThuc);
        // Nhân viên còn được quét ra thì chưa duyệt thay.
        if (!attendance.DaChot && now <= interval.End.AddMinutes(_options.CheckOutLateMinutes))
            throw new AttendanceRuleException("Ca còn trong thời gian chấm công. Chỉ duyệt sau khi hết hạn quét ra.");

        int planned = (int)(interval.End - interval.Start).TotalSeconds;
        if (minutes < 0 || minutes > planned / 60)
            throw new AttendanceRuleException($"Giờ công phải từ 0 đến {planned / 60} phút theo lịch ca.");

        int before = attendance.GiayDuocGhiNhan;
        int after = minutes * 60;
        if (attendance.DaChot && before == after)
            throw new AttendanceRuleException("Giờ công mới trùng với giờ công hiện tại.");

        attendance.GiayDuocGhiNhan = after;
        attendance.DuCa = after == planned;
        attendance.DaChot = true;
        attendance.KetQua = "Quản lý duyệt giờ công";
        attendance.CapNhatLuc = now;
        attendance.PhanCong.TrangThai = "Hoàn thành";
        _db.DieuChinhChuyenCans.Add(new DieuChinhChuyenCan
        {
            ChamCong = attendance, MaPhanCong = assignmentId, MaTaiKhoan = managerId,
            MienViPham = attendance.MienViPhamChuyenCan, ThoiDiem = now,
            LyDo = $"{DieuChinhChuyenCan.TienToGioCong} {AttendanceCalculator.FormatDuration(before)} → " +
                $"{AttendanceCalculator.FormatDuration(after)}] {reason}"
        });

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
