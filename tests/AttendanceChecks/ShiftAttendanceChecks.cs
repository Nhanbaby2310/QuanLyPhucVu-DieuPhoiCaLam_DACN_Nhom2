using System.Security.Claims;
using DACN_Nhom2.Controllers;
using DACN_Nhom2.Data;
using DACN_Nhom2.Models;
using DACN_Nhom2.Options;
using DACN_Nhom2.Services.Attendance;
using DACN_Nhom2.ViewModels;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

static class ShiftAttendanceChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var employeeRole = new VaiTro { TenVaiTro = "Nhân viên" };
        var managerRole = new VaiTro { TenVaiTro = "Quản lý" };
        var employeeAccount = new TaiKhoan { TenDangNhap = "shift_employee", MatKhau = "not-used",
            HoTenHienThi = "Tên hiển thị tài khoản", NgayTao = DateTime.UtcNow, TrangThai = "Hoạt động", MaVaiTroNavigation = employeeRole };
        var manager = new TaiKhoan { TenDangNhap = "shift_manager", MatKhau = "not-used",
            HoTenHienThi = "Quản lý", NgayTao = DateTime.UtcNow, TrangThai = "Hoạt động", MaVaiTroNavigation = managerRole };
        var employee = new NhanVien { MaNhanVienCode = "NVCA", HoTen = "Nhân viên đúng hồ sơ", GioiTinh = "Nam",
            SoDienThoai = "0900000011", ChucVu = "Phục vụ", LoaiNhanVien = "Part-time", TrangThai = "Đang làm",
            MaTaiKhoanNavigation = employeeAccount };
        var date = DateOnly.FromDateTime(AttendanceCalculator.VietnamNow).AddDays(1);
        var morningShift = new CaLam { MaCaCode = "AM", TenCa = "Ca sáng", GioBatDau = new(7,0), GioKetThuc = new(13,0),
            LoaiCa = "Chuẩn", TrangThai = "Hoạt động", SoLuongNhanVienToiThieu = 1, SoLuongNhanVienToiDa = 5 };
        var afternoonShift = new CaLam { MaCaCode = "PM", TenCa = "Ca chiều", GioBatDau = new(14,0), GioKetThuc = new(18,0),
            LoaiCa = "Chuẩn", TrangThai = "Hoạt động", SoLuongNhanVienToiThieu = 1, SoLuongNhanVienToiDa = 5 };
        PhanCongCa Assignment(CaLam shift,DateOnly day) => new() { MaNhanVienNavigation = employee,
            MaCaNavigation = shift, NgayLam = day, TrangThai = "Đã phân công", NgayTao = day.ToDateTime(new(0,0)) };
        var morning = Assignment(morningShift,date);
        var afternoon = Assignment(afternoonShift,date);
        var expired = Assignment(morningShift,date.AddDays(-1));
        expired.ChamCong = new ChamCongCa { PhanCong = expired, GioVao = date.AddDays(-1).ToDateTime(new(7,0)) };
        db.TaiKhoans.Add(manager);
        db.PhanCongCas.AddRange(morning,afternoon,expired);
        await db.SaveChangesAsync();
        var options = new AttendanceOptions();
        var clock = new AttendanceTestClock(date.ToDateTime(new(7,0)));
        var qr = new AttendanceQrService(new EphemeralDataProtectionProvider(),Options.Create(options),db,clock);
        var service = new AttendanceService(db,qr,Options.Create(options),clock);
        Task<string> Code(string kind) => qr.CreateAsync(kind,manager.MaTaiKhoan);
        string entry = await Code("Vào"), exit;

        var boundary = Assignment(morningShift,date);
        boundary.ChamCong = new ChamCongCa { PhanCong = boundary, GioVao = date.ToDateTime(new(7,10)) };
        AttendanceCalculator.Calculate(boundary.ChamCong,options,boundary.ChamCong.GioVao.Value);
        check(!boundary.ChamCong.DiTre && boundary.ChamCong.SoGiayDiTre == 600,"07:10:00 is inside ten-minute grace for a 07:00 shift");
        boundary.ChamCong.GioVao = date.ToDateTime(new(7,10,1));
        AttendanceCalculator.Calculate(boundary.ChamCong,options,boundary.ChamCong.GioVao.Value);
        check(boundary.ChamCong.DiTre && boundary.ChamCong.SoGiayDiTre == 601,"07:10:01 records a punctuality violation");
        check(!AttendanceCalculator.CanScan(afternoon,"Vào",options,date.ToDateTime(new(7,0))),"morning scan does not offer afternoon shift");
        check(!AttendanceCalculator.CanScan(morning,"Vào",options,date.ToDateTime(new(14,0))),"afternoon scan does not offer expired morning shift");

        await service.RecordAsync(employeeAccount.MaTaiKhoan,morning.MaPhanCong,entry);
        check(morning.ChamCong!.GioVao == clock.VietnamNow,"old missing checkout does not block a later day or become its start time");
        clock.VietnamNow = date.ToDateTime(new(7,30));
        await service.RecordAsync(employeeAccount.MaTaiKhoan,morning.MaPhanCong,exit = await Code("Ra"));
        var originalEntry = morning.ChamCong.GioVao;
        var originalExit = morning.ChamCong.GioRa;
        clock.VietnamNow = date.ToDateTime(new(7,35));
        await ExpectRuleAsync(()=>service.RecordAsync(employeeAccount.MaTaiKhoan,morning.MaPhanCong,entry));
        await ExpectRuleAsync(()=>service.RecordAsync(employeeAccount.MaTaiKhoan,morning.MaPhanCong,exit));
        await ExpectRuleAsync(async()=>await service.RecordAsync(employeeAccount.MaTaiKhoan,morning.MaPhanCong,await Code("Vào")));
        check(morning.ChamCong.GioVao == originalEntry && morning.ChamCong.GioRa == originalExit
            && morning.ChamCong.GiayDuocGhiNhan == 1800
            && AttendanceCalculator.ActualElapsedSeconds(morning.ChamCong,clock.VietnamNow)==1800,
            "closed early checkout retains raw punches without restarting or earning a completed shift");
        check(await db.NhatKyChamCongs.CountAsync(x=>x.MaPhanCong==morning.MaPhanCong)==2,"repeated scans do not add attendance logs");
        check(!AttendanceCalculator.CanScan(morning,"Vào",options,clock.VietnamNow),"closed assignment is excluded from scan choices");

        clock.VietnamNow = date.ToDateTime(new(13,29));
        await ExpectRuleAsync(async()=>await service.RecordAsync(employeeAccount.MaTaiKhoan,afternoon.MaPhanCong,await Code("Vào")));
        check(afternoon.ChamCong == null,"forged early afternoon selection is rejected on the server");
        clock.VietnamNow = date.ToDateTime(new(14,30));
        await service.RecordAsync(employeeAccount.MaTaiKhoan,afternoon.MaPhanCong,await Code("Vào"));
        check(afternoon.ChamCong!.GioVao == clock.VietnamNow && AttendanceCalculator.ActualElapsedSeconds(afternoon.ChamCong,clock.VietnamNow)==0,
            "afternoon starts independently with zero elapsed time");
        check(afternoon.ChamCong.DiTre && afternoon.ChamCong.SoGiayDiTre==1800 && afternoon.ChamCong.ViPhamChuyenCan,
            "arrival thirty minutes late records thirty minutes, not twenty");
        clock.VietnamNow = date.ToDateTime(new(15,0));
        await service.RecordAsync(employeeAccount.MaTaiKhoan,afternoon.MaPhanCong,await Code("Ra"));
        check(afternoon.ChamCong.GiayDuocGhiNhan==1800 && morning.ChamCong.GiayDuocGhiNhan==1800
            && await db.NhatKyChamCongs.CountAsync()==4,"morning and afternoon have separate records and four logs");
        check(!AttendanceCalculator.IsFullShift(morning) && !AttendanceCalculator.IsFullShift(afternoon),"two short punches do not earn a complete shift");

        var savedEntry=afternoon.ChamCong.GioVao; var savedExit=afternoon.ChamCong.GioRa;
        await service.AdjustPunctualityAsync(manager.MaTaiKhoan,afternoon.MaPhanCong,true,"Đã xin phép vì việc gia đình");
        check(!afternoon.ChamCong.ViPhamChuyenCan && afternoon.ChamCong.MienViPhamChuyenCan,
            "manager can excuse punctuality violation with a reason");
        check(afternoon.ChamCong.GioVao==savedEntry && afternoon.ChamCong.GioRa==savedExit
            && afternoon.ChamCong.GiayDuocGhiNhan==1800 && !afternoon.ChamCong.DuCa,"late exemption preserves raw times and does not approve early checkout");
        var audit=await db.DieuChinhChuyenCans.SingleAsync();
        check(audit.MaTaiKhoan==manager.MaTaiKhoan && audit.MienViPham && audit.LyDo.Contains("gia đình")
            && audit.ThoiDiem==clock.VietnamNow,"exemption persists actor, reason, decision and timestamp");
        await service.AdjustPunctualityAsync(manager.MaTaiKhoan,afternoon.MaPhanCong,false,"Hủy miễn sau khi kiểm tra lại");
        check(afternoon.ChamCong.ViPhamChuyenCan && await db.DieuChinhChuyenCans.CountAsync()==2,"revocation restores violation and retains earlier audit");
        await ExpectRuleAsync(()=>service.AdjustPunctualityAsync(employeeAccount.MaTaiKhoan,afternoon.MaPhanCong,true,"Tự miễn"));
        await ExpectRuleAsync(()=>service.AdjustPunctualityAsync(manager.MaTaiKhoan,afternoon.MaPhanCong,true,"   "));
        check(await db.DieuChinhChuyenCans.CountAsync()==2,"employee self-exemption and blank reasons cannot create decisions");

        // Duyệt giờ công: quên quét ra của hôm trước, và sửa ca đã chốt.
        await ExpectRuleAsync(()=>service.AdjustCreditAsync(employeeAccount.MaTaiKhoan,expired.MaPhanCong,360,"Tự duyệt"));
        await ExpectRuleAsync(()=>service.AdjustCreditAsync(manager.MaTaiKhoan,expired.MaPhanCong,360,"  "));
        await ExpectRuleAsync(()=>service.AdjustCreditAsync(manager.MaTaiKhoan,expired.MaPhanCong,361,"Quá giờ ca"));
        await ExpectRuleAsync(()=>service.AdjustCreditAsync(manager.MaTaiKhoan,expired.MaPhanCong,-1,"Số âm"));
        check(!expired.ChamCong!.DaChot && await db.DieuChinhChuyenCans.CountAsync()==2,
            "employee, blank reason and out-of-range credit are rejected without audit rows");
        await service.AdjustCreditAsync(manager.MaTaiKhoan,expired.MaPhanCong,360,"Quên quét ra, đã xác nhận");
        var creditAudit=await db.DieuChinhChuyenCans.OrderByDescending(x=>x.MaDieuChinh).FirstAsync();
        check(expired.ChamCong.DaChot && expired.ChamCong.DuCa && expired.ChamCong.GioRa==null
            && AttendanceCalculator.RecognizedHours(expired)==6m && expired.TrangThai=="Hoàn thành",
            "manager credits a missing checkout without inventing a punch");
        check(creditAudit.LaGioCong && creditAudit.MaTaiKhoan==manager.MaTaiKhoan
            && creditAudit.LyDo=="[Giờ công 00:00:00 → 06:00:00] Quên quét ra, đã xác nhận",
            "credit audit records actor, before, after and reason");
        await service.ReconcileAsync();
        check(expired.ChamCong.GiayDuocGhiNhan==21600 && expired.ChamCong.KetQua=="Quản lý duyệt giờ công",
            "background reconciliation never overwrites a manager decision");
        await ExpectRuleAsync(()=>service.AdjustCreditAsync(manager.MaTaiKhoan,expired.MaPhanCong,360,"Trùng"));
        await service.AdjustCreditAsync(manager.MaTaiKhoan,morning.MaPhanCong,120,"Về sớm có phép");
        check(morning.ChamCong.GiayDuocGhiNhan==7200 && !morning.ChamCong.DuCa && morning.ChamCong.GioRa==originalExit,
            "manager can correct a finalized shift while raw punches stay unchanged");
        var open=Assignment(new CaLam { MaCaCode="OPEN",TenCa="Ca đang mở",GioBatDau=new(14,30),GioKetThuc=new(18,0),LoaiCa="Chuẩn",
            TrangThai="Hoạt động",SoLuongNhanVienToiThieu=1,SoLuongNhanVienToiDa=5 },date);
        open.ChamCong=new ChamCongCa { PhanCong=open,GioVao=date.ToDateTime(new(14,30)) };
        db.PhanCongCas.Add(open); await db.SaveChangesAsync();
        await ExpectRuleAsync(()=>service.AdjustCreditAsync(manager.MaTaiKhoan,open.MaPhanCong,60,"Còn quét được"));
        await ExpectRuleAsync(()=>service.AdjustPunctualityAsync(manager.MaTaiKhoan,afternoon.MaPhanCong,true,"[Giờ công giả] x"));
        check(!open.ChamCong.DaChot,"shift still open for checkout cannot be approved early");
        int auditCount=await db.DieuChinhChuyenCans.CountAsync();
        manager.TrangThai="Khóa"; await db.SaveChangesAsync();
        await ExpectRuleAsync(()=>service.AdjustPunctualityAsync(manager.MaTaiKhoan,afternoon.MaPhanCong,true,"Cookie quản lý cũ"));
        check(await db.DieuChinhChuyenCans.CountAsync()==auditCount,"locked manager is rejected despite old authenticated session");

        var controller = new ChamCongController(db,service,qr,Options.Create(options));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier,employeeAccount.MaTaiKhoan.ToString()) },"test")) } };
        var model=(AttendanceScanViewModel)((ViewResult)await controller.Quet(await Code("Vào"))).Model!;
        check(model.HoTenNhanVien==employee.HoTen && model.MaNhanVienCode==employee.MaNhanVienCode,
            "scan confirmation uses employee profile identity instead of editable account display name");
    }

    private static async Task ExpectRuleAsync(Func<Task> action)
    {
        try { await action(); }
        catch (AttendanceRuleException) { return; }
        throw new Exception("Expected attendance rule rejection");
    }
}

sealed class AttendanceTestClock(DateTime vietnamNow) : TimeProvider
{
    public DateTime VietnamNow { get; set; } = vietnamNow;
    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(VietnamNow.AddHours(-7),DateTimeKind.Utc));
}
