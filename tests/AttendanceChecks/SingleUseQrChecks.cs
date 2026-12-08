using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.Options;
using DACS_Nhom19.Services.Attendance;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;

static class SingleUseQrChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var failure = new FailAttendanceSave();
        var contextOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).AddInterceptors(failure).Options;
        await using var db = new ApplicationDbContext(contextOptions);
        await db.Database.EnsureCreatedAsync();
        var options = Options.Create(new AttendanceOptions());
        var provider = new EphemeralDataProtectionProvider();
        var date = DateOnly.FromDateTime(AttendanceCalculator.VietnamNow);
        var clock = new AttendanceTestClock(date.ToDateTime(new(7,0)));
        var role = new VaiTro { TenVaiTro = "Nhân viên" };
        var managerRole = new VaiTro { TenVaiTro = "Quản lý" };
        TaiKhoan Account(string login, VaiTro accountRole) => new()
        {
            TenDangNhap=login, MatKhau="not-used", HoTenHienThi=login,
            TrangThai="Hoạt động", NgayTao=clock.VietnamNow, MaVaiTroNavigation=accountRole
        };
        var manager = Account("qr_manager",managerRole);
        var otherManager = Account("qr_manager2",managerRole);
        var accounts = new[] { Account("qr_employee1",role), Account("qr_employee2",role) };
        var shift = new CaLam { MaCaCode="QR_AM", TenCa="Ca sáng", LoaiCa="Chuẩn", TrangThai="Hoạt động",
            GioBatDau=new(7,0), GioKetThuc=new(13,0), SoLuongNhanVienToiThieu=1, SoLuongNhanVienToiDa=10 };
        var assignments = accounts.Select((account,index) => new PhanCongCa
        {
            MaNhanVienNavigation = new NhanVien { MaNhanVienCode="QRNV"+index, HoTen=account.TenDangNhap,
                GioiTinh="Nam", SoDienThoai="090000000"+index, ChucVu="Phục vụ", LoaiNhanVien="Part-time",
                TrangThai="Đang làm", MaTaiKhoanNavigation=account },
            MaCaNavigation=shift, NgayLam=date, NgayTao=clock.VietnamNow, TrangThai="Đã phân công"
        }).ToArray();
        db.TaiKhoans.AddRange(manager,otherManager);
        db.PhanCongCas.AddRange(assignments);
        await db.SaveChangesAsync();
        var qr = new AttendanceQrService(provider,options,db,clock);
        var attendance = new AttendanceService(db,qr,options,clock);
        string token = await qr.CreateAsync("Vào",manager.MaTaiKhoan);
        check(await qr.IsUsableAsync(token),"issued QR exists durably and is usable");
        await ExpectRule(()=>attendance.RecordAsync(accounts[1].MaTaiKhoan,assignments[0].MaPhanCong,token));
        check(await qr.IsUsableAsync(token) && !await db.NhatKyChamCongs.AnyAsync(),
            "wrong employee or assignment cannot consume a valid kiosk QR");
        failure.FailNextLog = true;
        try
        {
            await attendance.RecordAsync(accounts[0].MaTaiKhoan,assignments[0].MaPhanCong,token);
            throw new Exception("Expected simulated save failure");
        }
        catch (SimulatedAttendanceSaveException) { }
        db.ChangeTracker.Clear();
        check(await qr.IsUsableAsync(token) && !await db.ChamCongCas.AnyAsync()
            && !await db.NhatKyChamCongs.AnyAsync(),"failed attendance save rolls QR consumption and punch back together");
        await attendance.RecordAsync(accounts[0].MaTaiKhoan,assignments[0].MaPhanCong,token);
        check(!await qr.IsUsableAsync(token),"successful attendance consumes the QR globally");
        await ExpectRule(()=>attendance.RecordAsync(accounts[1].MaTaiKhoan,assignments[1].MaPhanCong,token));
        await ExpectRule(()=>attendance.RecordAsync(accounts[0].MaTaiKhoan,assignments[0].MaPhanCong,token));
        check(await db.NhatKyChamCongs.CountAsync()==1 && await db.ChamCongCas.CountAsync()==1,
            "same token cannot be replayed by another employee or its original employee");
        var row = await db.MaQrChamCongs.AsNoTracking().SingleAsync();
        check(row.MaTaiKhoanSuDung==accounts[0].MaTaiKhoan && row.MaPhanCong==assignments[0].MaPhanCong
            && row.DaDungLucUtc!=null,"used QR retains employee, assignment and UTC consumption time");
        await using (var restartedDb = new ApplicationDbContext(contextOptions))
        {
            var restartedQr = new AttendanceQrService(provider,options,restartedDb,clock);
            check(!await restartedQr.IsUsableAsync(token),"fresh service and context retain single-use state after restart");
        }
        string old = await qr.CreateAsync("Vào",manager.MaTaiKhoan);
        string replacement = await qr.CreateAsync("Ra",manager.MaTaiKhoan,old);
        var oldPayload = qr.Read(old)!;
        var revoked = await db.MaQrChamCongs.AsNoTracking().SingleAsync(x=>x.Nonce==oldPayload.Nonce);
        check(!await qr.IsUsableAsync(old) && await qr.IsUsableAsync(replacement)
            && revoked.HuyLucUtc!=null && revoked.DaDungLucUtc==null,
            "switch or refresh revokes previous QR atomically without faking successful usage");
        string foreignReplacement = await qr.CreateAsync("Vào",otherManager.MaTaiKhoan,replacement);
        check(await qr.IsUsableAsync(replacement) && await qr.IsUsableAsync(foreignReplacement),
            "another kiosk manager cannot revoke a foreign manager's current QR");
        string duplicate = await qr.CreateAsync("Vào",manager.MaTaiKhoan);
        await ExpectRule(()=>attendance.RecordAsync(accounts[0].MaTaiKhoan,assignments[0].MaPhanCong,duplicate));
        check(await qr.IsUsableAsync(duplicate),"already checked-in assignment does not waste a new code for waiting staff");
        clock.VietnamNow=clock.VietnamNow.AddSeconds(options.Value.QrLifetimeSeconds+1);
        check(qr.Read(duplicate)==null && !await qr.IsUsableAsync(duplicate),"expired QR is rejected even when never consumed");
    }

    static async Task ExpectRule(Func<Task> action)
    {
        try { await action(); }
        catch (AttendanceRuleException) { return; }
        throw new Exception("Expected attendance rule rejection");
    }
}

sealed class SimulatedAttendanceSaveException : Exception { }
sealed class FailAttendanceSave : SaveChangesInterceptor
{
    public bool FailNextLog { get; set; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (FailNextLog && eventData.Context!.ChangeTracker.Entries<NhatKyChamCong>()
            .Any(x=>x.State==EntityState.Added))
        {
            FailNextLog=false;
            throw new SimulatedAttendanceSaveException();
        }
        return ValueTask.FromResult(result);
    }
}
