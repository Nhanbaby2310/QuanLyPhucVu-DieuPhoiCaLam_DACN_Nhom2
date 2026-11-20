using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using Microsoft.EntityFrameworkCore;

namespace DACS_Nhom19.Services.Scheduling;

public sealed class ShiftSchedulingService
{
    private readonly ApplicationDbContext _db;
    private readonly ShiftApprovalEvaluator _evaluator;

    public ShiftSchedulingService(
        ApplicationDbContext db,
        ShiftApprovalEvaluator evaluator)
    {
        _db = db;
        _evaluator = evaluator;
    }

    // Giờ nghiệp vụ của nhà hàng tại Việt Nam.
    public static DateTime VietnamNow =>
        DateTime.UtcNow.AddHours(7);

    private void RequireTransaction()
    {
        if (_db.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException(
                "Thao tác lịch làm phải chạy trong giao dịch có khóa.");
        }
    }

    public async Task<ShiftApprovalResult> CheckAsync(
        int employeeId,
        int shiftId,
        DateOnly workDate,
        int? ignoreAssignmentId = null,
        int? ignoreRegistrationId = null,
        bool checkRegistration = true,
        bool checkDeadline = true)
    {
        if (workDate.Year < 2000 || workDate.Year > 2100)
        {
            return new ShiftApprovalResult(
                ShiftDecision.Rejected,
                "INVALID_DATE",
                "Ngày làm không hợp lệ.");
        }

        var employee = await _db.NhanViens
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.MaNhanVien == employeeId);

        var shift = await _db.CaLams
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.MaCa == shiftId);

        if (employee == null || shift == null)
        {
            return new ShiftApprovalResult(
                ShiftDecision.Rejected,
                "NOT_FOUND",
                "Nhân viên hoặc ca làm không tồn tại.");
        }

        bool duplicateRegistration = false;

        if (checkRegistration)
        {
            duplicateRegistration = await _db.DangKyCas
                .AnyAsync(x =>
                    x.MaNhanVien == employeeId &&
                    x.MaCa == shiftId &&
                    x.NgayLam == workDate &&
                    x.MaDangKy != ignoreRegistrationId &&
                    x.TrangThai != "Từ chối" &&
                    x.TrangThai != "Đã hủy");
        }

        // Lấy lịch chính thức từ database.
        // Bản đồ án tải toàn bộ lịch còn hiệu lực của một nhân viên
        // để không bỏ sót giới hạn tuần hoặc khoảng nghỉ giữa ca.
        var assignments = await _db.PhanCongCas
            .AsNoTracking()
            .Include(x => x.MaCaNavigation)
            .Where(x =>
                x.MaNhanVien == employeeId &&
                x.MaPhanCong != ignoreAssignmentId &&
                x.TrangThai != "Đã hủy" &&
                x.TrangThai != "Nghỉ")
            .ToListAsync();

        var existing = new List<ExistingAssignment>();

        foreach (var assignment in assignments)
        {
            var oldShift = assignment.MaCaNavigation;

            if (oldShift.GioBatDau == oldShift.GioKetThuc)
            {
                return new ShiftApprovalResult(
                    ShiftDecision.Rejected,
                    "INVALID_EXISTING_SHIFT",
                    "Một ca đã phân công có giờ bắt đầu bằng giờ kết thúc.");
            }

            var interval = ShiftTimeCalculator.CreateInterval(
                assignment.NgayLam,
                oldShift.GioBatDau,
                oldShift.GioKetThuc);

            existing.Add(new ExistingAssignment(
                assignment.MaCa,
                assignment.NgayLam,
                interval.Start,
                interval.End));
        }

        int assignedCount = await _db.PhanCongCas
            .CountAsync(x =>
                x.MaCa == shiftId &&
                x.NgayLam == workDate &&
                x.MaPhanCong != ignoreAssignmentId &&
                x.TrangThai != "Đã hủy" &&
                x.TrangThai != "Nghỉ");

        return _evaluator.Evaluate(new ShiftApprovalRequest
        {
            EmployeeId = employeeId,
            EmployeeIsActive = employee.TrangThai == "Đang làm",

            // Hệ thống cũ chỉ có trạng thái nghỉ trên hồ sơ.
            // Chưa có đơn nghỉ phép theo khoảng ngày.
            EmployeeHasApprovedLeave =
                employee.TrangThai == "Nghỉ phép",

            // Chưa có cấu hình chức danh bắt buộc của từng ca.
            EmployeeMeetsPositionRequirement = true,

            ShiftId = shiftId,
            ShiftIsActive = shift.TrangThai == "Hoạt động",
            RegistrationIsOpen = shift.TrangThai == "Hoạt động",

            WorkDate = workDate,
            StartTime = shift.GioBatDau,
            EndTime = shift.GioKetThuc,

            MaximumEmployees = shift.SoLuongNhanVienToiDa,
            CurrentAssignedCount = assignedCount,
            HasDuplicateRegistration = duplicateRegistration,

            // Khi chỉ sửa thông tin của phân công đã tồn tại,
            // có thể bỏ kiểm tra thời hạn đăng ký mới.
            Now = checkDeadline ? VietnamNow : DateTime.MinValue,

            ExistingAssignments = existing
        });
    }

    public async Task<ShiftApprovalResult> RegisterAsync(
        int employeeId,
        int shiftId,
        DateOnly workDate,
        string? note)
    {
        RequireTransaction();

        if (note?.Length > 255)
        {
            return new ShiftApprovalResult(
                ShiftDecision.Rejected,
                "NOTE_TOO_LONG",
                "Ghi chú không được vượt quá 255 ký tự.");
        }

        // Xét người đã chờ trước khi tiếp nhận đăng ký mới.
        await ProcessWaitingAsync();

        var result = await CheckAsync(
            employeeId,
            shiftId,
            workDate);

        if (result.Decision == ShiftDecision.Rejected)
        {
            return result;
        }

        var registration = new DangKyCa
        {
            MaNhanVien = employeeId,
            MaCa = shiftId,
            NgayLam = workDate,
            GhiChu = string.IsNullOrWhiteSpace(note)
                ? null
                : note.Trim(),

            NgayDangKy = VietnamNow,
            TrangThai = "Chờ duyệt",
            TuDongDuyet = false,
            KetQuaXuLy = result.Message
        };

        _db.DangKyCas.Add(registration);
        await _db.SaveChangesAsync();

        // Xét cả bản ghi vừa được thêm theo thứ tự trong database.
        await ProcessWaitingAsync();

        return registration.TrangThai switch
        {
            "Đã duyệt" => new ShiftApprovalResult(
                ShiftDecision.Approved,
                "APPROVED",
                "Hệ thống đã duyệt và tạo phân công chính thức."),

            "Chờ duyệt" => new ShiftApprovalResult(
                ShiftDecision.WaitingList,
                "WAITING",
                "Ca đã đủ người. Đăng ký được đưa vào danh sách chờ."),

            _ => new ShiftApprovalResult(
                ShiftDecision.Rejected,
                "REJECTED",
                registration.KetQuaXuLy
                    ?? "Đăng ký không đủ điều kiện.")
        };
    }

    public async Task ProcessWaitingAsync()
    {
        RequireTransaction();

        var waiting = await _db.DangKyCas
            .Where(x => x.TrangThai == "Chờ duyệt")
            .OrderBy(x => x.NgayDangKy)
            .ThenBy(x => x.MaDangKy)
            .ToListAsync();

        foreach (var registration in waiting)
        {
            // Nếu quản lý đã phân công trực tiếp đúng ca này,
            // đồng bộ đăng ký thay vì tạo thêm phân công trùng.
            var matchingAssignment = await _db.PhanCongCas
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.MaNhanVien == registration.MaNhanVien &&
                    x.MaCa == registration.MaCa &&
                    x.NgayLam == registration.NgayLam &&
                    x.TrangThai != "Đã hủy" &&
                    x.TrangThai != "Nghỉ");

            if (matchingAssignment != null)
            {
                registration.TrangThai = "Đã duyệt";
                registration.NgayDuyet = VietnamNow;
                registration.NguoiDuyet =
                    matchingAssignment.NguoiTao;
                registration.TuDongDuyet = false;
                registration.KetQuaXuLy =
                    "Đã đồng bộ với phân công chính thức.";

                await _db.SaveChangesAsync();
                continue;
            }

            var result = await CheckAsync(
                registration.MaNhanVien,
                registration.MaCa,
                registration.NgayLam,
                ignoreRegistrationId: registration.MaDangKy);

            registration.KetQuaXuLy =
                LimitMessage(result.Message);

            if (result.Decision == ShiftDecision.WaitingList)
            {
                await _db.SaveChangesAsync();
                continue;
            }

            registration.NgayDuyet = VietnamNow;
            registration.NguoiDuyet = null;

            if (result.Decision == ShiftDecision.Rejected)
            {
                registration.TrangThai = "Từ chối";
                registration.TuDongDuyet = false;

                await _db.SaveChangesAsync();
                continue;
            }

            registration.TrangThai = "Đã duyệt";
            registration.TuDongDuyet = true;

            _db.PhanCongCas.Add(new PhanCongCa
            {
                MaNhanVien = registration.MaNhanVien,
                MaCa = registration.MaCa,
                NgayLam = registration.NgayLam,
                TrangThai = "Đã phân công",
                NgayTao = VietnamNow,
                NguoiTao = null,
                GhiChu =
                    $"Hệ thống duyệt đăng ký #{registration.MaDangKy}."
            });

            // Lưu trước khi xét người kế tiếp để lần đếm sau
            // nhìn thấy số chỗ vừa được sử dụng.
            await _db.SaveChangesAsync();
        }
    }

    public async Task SynchronizeAndProcessAsync()
    {
        RequireTransaction();

        // Khi phân công bị hủy, nghỉ hoặc xóa,
        // đăng ký tương ứng không được tiếp tục hiện Đã duyệt.
        var registrationsWithoutAssignment = await _db.DangKyCas
            .Where(r =>
                r.TrangThai == "Đã duyệt" &&
                !_db.PhanCongCas.Any(p =>
                    p.MaNhanVien == r.MaNhanVien &&
                    p.MaCa == r.MaCa &&
                    p.NgayLam == r.NgayLam &&
                    p.TrangThai != "Đã hủy" &&
                    p.TrangThai != "Nghỉ"))
            .ToListAsync();

        foreach (var registration in registrationsWithoutAssignment)
        {
            registration.TrangThai = "Đã hủy";
            registration.KetQuaXuLy =
                "Phân công tương ứng đã bị hủy, cho nghỉ hoặc xóa.";
        }

        await _db.SaveChangesAsync();
        await ProcessWaitingAsync();
    }

    private static string LimitMessage(string message)
    {
        return message.Length <= 255
            ? message
            : message[..255];
    }
}