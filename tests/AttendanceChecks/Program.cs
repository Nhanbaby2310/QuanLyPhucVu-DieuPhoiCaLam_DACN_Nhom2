using System.Security.Claims;
using DACN_Nhom2.Controllers;
using DACN_Nhom2.Data;
using DACN_Nhom2.Models;
using DACN_Nhom2.Options;
using DACN_Nhom2.Services.Attendance;
using DACN_Nhom2.Services.Scheduling;
using DACN_Nhom2.ViewModels;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

int checks = 0;
void Check(bool value, string name)
{
    if (!value) throw new Exception("FAIL: " + name);
    checks++;
    Console.WriteLine("PASS: " + name);
}
await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseSqlite(connection).Options);
await db.Database.EnsureCreatedAsync();
var role = new VaiTro { TenVaiTro = "Nhân viên" };
var account = new TaiKhoan { TenDangNhap = "test", MatKhau = "not-used", HoTenHienThi = "Test",
    NgayTao = DateTime.Now, TrangThai = "Hoạt động", MaVaiTroNavigation = role };
var nv = new NhanVien { MaNhanVienCode = "TEST", HoTen = "Test", GioiTinh = "Nam",
    SoDienThoai = "0000000000", DiaChi = "", ChucVu = "Phục vụ", LoaiNhanVien = "Part-time",
    TrangThai = "Đang làm", SoCaToiThieuTuan = 4, SoGioToiThieuTuan = 16,
    MaTaiKhoanNavigation = account };
var shift = new CaLam { MaCaCode = "TEST", TenCa = "Test", LoaiCa = "Chuẩn",
    TrangThai = "Hoạt động", GioBatDau = new(10,0), GioKetThuc = new(14,0),
    SoLuongNhanVienToiThieu = 1, SoLuongNhanVienToiDa = 10 };
var today = DateOnly.FromDateTime(AttendanceCalculator.VietnamNow);
PhanCongCa Assignment(DateOnly date) => new() { MaNhanVienNavigation = nv, MaCaNavigation = shift,
    NgayLam = date, NgayTao = AttendanceCalculator.VietnamNow, TrangThai = "Đã phân công" };
var full = Assignment(today);
var partial = Assignment(today.AddDays(-7));
var legacy = Assignment(today.AddDays(-14));
var missing = Assignment(today.AddDays(-21));
// Different shift IDs let the records share the same reporting day without violating unique indexes.
foreach (var p in new[] { partial, legacy, missing })
{
    p.NgayLam = today;
    p.MaCaNavigation = new CaLam { MaCaCode = Guid.NewGuid().ToString("N")[..12],
        TenCa = "Test", LoaiCa = "Chuẩn", TrangThai = "Hoạt động",
        GioBatDau = new(10,0), GioKetThuc = new(14,0),
        SoLuongNhanVienToiThieu = 1, SoLuongNhanVienToiDa = 10 };
}
var options = new AttendanceOptions();
var start = today.ToDateTime(new TimeOnly(10,0));
var end = start.AddHours(4);
var sixHourShift = new CaLam { MaCaCode = "SIXHOUR", TenCa = "Ca sáu giờ", LoaiCa = "Chuẩn",
    TrangThai = "Hoạt động", GioBatDau = new(10,0), GioKetThuc = new(16,0),
    SoLuongNhanVienToiThieu = 1, SoLuongNhanVienToiDa = 10 };
PhanCongCa SixHourAssignment() => new() { MaNhanVienNavigation = nv,
    MaCaNavigation = sixHourShift, NgayLam = today, NgayTao = start,
    TrangThai = "Đã phân công" };
var shortDemo = SixHourAssignment();
shortDemo.ChamCong = new ChamCongCa { PhanCong = shortDemo,
    GioVao = start, GioRa = start.AddSeconds(135) };
AttendanceCalculator.Calculate(shortDemo.ChamCong, options, start.AddSeconds(135));
Check(shortDemo.ChamCong.DaChot && shortDemo.ChamCong.GiayDuocGhiNhan == 135,
    "checkout after 2m15s credits only the time present");
Check(!AttendanceCalculator.IsFullShift(shortDemo), "2m15s of a six-hour shift does not earn a shift");
Check(AttendanceCalculator.ActualElapsedSeconds(shortDemo.ChamCong, end) == 135 &&
    AttendanceCalculator.FormatDuration(135) == "00:02:15", "closed duration stops at checkout and keeps seconds");
var justShort = SixHourAssignment();
justShort.ChamCong = new ChamCongCa { PhanCong = justShort,
    GioVao = start, GioRa = start.AddHours(6).AddSeconds(-1) };
AttendanceCalculator.Calculate(justShort.ChamCong, options, start.AddHours(6));
Check(AttendanceCalculator.IsFullShift(justShort) && justShort.ChamCong.GiayDuocGhiNhan == 21600,
    "leaving one second early stays inside tolerance and earns the full shift");
justShort.ChamCong = new ChamCongCa { PhanCong = justShort, GioVao = start, GioRa = start.AddHours(6) };
AttendanceCalculator.Calculate(justShort.ChamCong, options, start.AddHours(6));
Check(AttendanceCalculator.IsFullShift(justShort) && justShort.ChamCong.GiayDuocGhiNhan == 21600,
    "exactly six scheduled hours earns one shift");
var live = SixHourAssignment();
live.ChamCong = new ChamCongCa { PhanCong = live, GioVao = start };
AttendanceCalculator.Calculate(live.ChamCong, options, start.AddSeconds(135));
Check(AttendanceCalculator.ActualElapsedSeconds(live.ChamCong, start.AddSeconds(135)) == 135 &&
    !live.ChamCong.DaChot && AttendanceCalculator.RecognizedHours(live) == 0,
    "live timer advances without crediting missing checkout");
Check(AttendanceCalculator.FormatDuration(90061) == "25:01:01", "duration does not wrap after 24 hours");
shortDemo.MaCaNavigation = new CaLam { MaCaCode = "EARLY", TenCa = "Ca demo ngắn",
    LoaiCa = "Chuẩn", TrangThai = "Hoạt động", GioBatDau = new(10,0), GioKetThuc = new(16,0),
    SoLuongNhanVienToiThieu = 1, SoLuongNhanVienToiDa = 10 };
full.ChamCong = new ChamCongCa { PhanCong = full, GioVao = start.AddMinutes(-5), GioRa = end.AddMinutes(10) };
partial.ChamCong = new ChamCongCa { PhanCong = partial, GioVao = start.AddHours(1), GioRa = end };
missing.ChamCong = new ChamCongCa { PhanCong = missing, GioVao = start };
AttendanceCalculator.Calculate(full.ChamCong, options, end.AddMinutes(10));
AttendanceCalculator.Calculate(partial.ChamCong, options, end.AddMinutes(10));
AttendanceCalculator.Calculate(missing.ChamCong, options, end.AddHours(3));
legacy.TrangThai = "Hoàn thành";
db.PhanCongCas.AddRange(full, partial, legacy, missing, shortDemo);
await db.SaveChangesAsync();
Check(full.ChamCong.DuCa && AttendanceCalculator.RecognizedHours(full) == 4m, "completed shift earns scheduled hours without extra credit for staying later");
Check(!partial.ChamCong.DuCa && partial.ChamCong.DiTre && AttendanceCalculator.RecognizedHours(partial) == 3m, "one hour late earns three hours present, not a full shift");
Check(!missing.ChamCong.DaChot && AttendanceCalculator.RecognizedHours(missing) == 0m, "missing checkout is not credited");
Check(AttendanceCalculator.IsFullShift(legacy) && AttendanceCalculator.RecognizedHours(legacy) == 4m, "preserve legacy approved history");
AttendanceCalculator.Calculate(full.ChamCong, options, end.AddHours(2));
Check(AttendanceCalculator.RecognizedHours(full) == 4m, "reconciliation does not double count");

T WithUser<T>(T controller, string userRole) where T : Controller
{
    var http = new DefaultHttpContext();
    http.User = new ClaimsPrincipal(new ClaimsIdentity(new[] {
        new Claim(ClaimTypes.NameIdentifier, account.MaTaiKhoan.ToString()),
        new Claim(ClaimTypes.Role, userRole) }, "test"));
    controller.ControllerContext = new ControllerContext { HttpContext = http };
    controller.TempData = new TempDataDictionary(http, new MemoryTempData());
    return controller;
}
db.ChangeTracker.Clear();
var home = WithUser(new HomeController(NullLogger<HomeController>.Instance, db), "Admin");
var adminVm = (DashboardViewModel)((ViewResult)await home.Index()).Model!;
Check(adminVm.CaHoanThanhHomNay == 2, "admin daily count excludes partial shifts");
Check(adminVm.NhanVienChuaDat.Single().SoCaDaLam == 2 &&
    adminVm.NhanVienChuaDat.Single().TongGioLam == 11.0375d, "weekly hours add full shifts and time present in partial shifts");
var employeeHome = WithUser(new HomeController(NullLogger<HomeController>.Instance, db), "Nhân viên");
var employeeVm = (NhanVienDashboardViewModel)((ViewResult)await employeeHome.Index()).Model!;
Check(employeeVm.SoCaTrongTuan == 2 && employeeVm.TongGioTrongTuan == 11.0375m, "employee dashboard agrees with manager");
var reports = WithUser(new ThongKeController(db), "Nhân viên");
var personal = (ThongKeCaNhanViewModel)((ViewResult)await reports.CaNhan(today,today)).Model!;
Check(personal.TongSoCa == 2 && personal.TongSoGio == 11.0375m, "personal report uses recognized credit");
var total = (ThongKeTongHopPageViewModel)((ViewResult)await reports.TongHop(null,today,today)).Model!;
Check(total.DanhSach.Single().TongSoCa == 2 && total.DanhSach.Single().TongSoGio == 11.0375m, "aggregate report agrees");

var scheduling = new ShiftSchedulingService(db,
    new ShiftApprovalEvaluator(Options.Create(new ShiftApprovalOptions())));
PhanCongCaController Manager() => WithUser(new PhanCongCaController(db,scheduling),"Admin");
await Manager().Huy(missing.MaPhanCong);
Check((await db.PhanCongCas.FindAsync(missing.MaPhanCong))!.TrangThai == "Đã phân công", "reject cancellation after attendance");
await Manager().DeleteConfirmed(missing.MaPhanCong);
Check(await db.PhanCongCas.AnyAsync(x=>x.MaPhanCong==missing.MaPhanCong), "reject deletion after attendance");
var manager = Manager();
var editResult = await manager.Edit(missing.MaPhanCong, new PhanCongCa {
    MaPhanCong=missing.MaPhanCong, MaNhanVien=nv.MaNhanVien, MaCa=missing.MaCa,
    NgayLam=today, TrangThai="Hoàn thành" });
Check(!manager.ModelState.IsValid && editResult is ViewResult, "reject forged completed status through Edit POST");
Manager().HoanThanh(missing.MaPhanCong);
Check((await db.PhanCongCas.FindAsync(missing.MaPhanCong))!.TrangThai == "Đã phân công", "legacy completion endpoint cannot change status");

var qr = new AttendanceQrService(new EphemeralDataProtectionProvider(), Options.Create(options), db);
var token = await qr.CreateAsync("Vào", account.MaTaiKhoan);
Check(qr.Read(token)?.Loai == "Vào" && qr.Read(token + "invalid") == null, "signed QR validates and rejects tampering");
var service = new AttendanceService(db, qr, Options.Create(options));
var oldThreshold = new PhanCongCa { MaNhanVien = nv.MaNhanVien,
    MaCaNavigation = new CaLam { MaCaCode = "OLD95", TenCa = "Ca theo ngưỡng cũ",
        LoaiCa = "Chuẩn", TrangThai = "Hoạt động", GioBatDau = new(10,0), GioKetThuc = new(14,0),
        SoLuongNhanVienToiThieu = 1, SoLuongNhanVienToiDa = 10 },
    NgayLam = today.AddDays(-1), NgayTao = start.AddDays(-2), TrangThai = "Đã phân công" };
oldThreshold.ChamCong = new ChamCongCa { PhanCong = oldThreshold,
    GioVao = start.AddDays(-1), GioRa = end.AddDays(-1).AddMinutes(-30) };
AttendanceCalculator.Calculate(oldThreshold.ChamCong, options, end.AddDays(-1));
// Mô phỏng ca đã chốt 0 giờ theo quy tắc cũ, trước khi có cột đi trễ.
oldThreshold.ChamCong.GiayDuocGhiNhan = 0;
oldThreshold.ChamCong.SoGiayDiTre = null;
db.PhanCongCas.Add(oldThreshold);
await db.SaveChangesAsync();
await service.ReconcileAsync();
Check(oldThreshold.ChamCong.DaChot && oldThreshold.ChamCong.GiayDuocGhiNhan == 0
    && oldThreshold.ChamCong.SoGiayDiTre == 0
    && oldThreshold.ChamCong.GioRa == end.AddDays(-1).AddMinutes(-30),
    "reconciliation keeps finalized historical credit and only backfills lateness");
var stableTimestamp = await db.ChamCongCas.AsNoTracking()
    .Where(x => x.MaPhanCong == full.MaPhanCong).Select(x => x.CapNhatLuc).SingleAsync();
await service.ReconcileAsync();
var stableTimestampAfter = await db.ChamCongCas.AsNoTracking()
    .Where(x => x.MaPhanCong == full.MaPhanCong).Select(x => x.CapNhatLuc).SingleAsync();
Check(stableTimestampAfter == stableTimestamp, "reconciliation does not rewrite unchanged finalized attendance");
try { await service.RecordAsync(account.MaTaiKhoan + 1000, full.MaPhanCong,token); throw new Exception("Expected rejection"); }
catch (AttendanceRuleException) { Check(true, "reject unrecognized account"); }
// Drop tracked snapshots and query again to verify Include paths, not cached navigation fixup.
db.ChangeTracker.Clear();
var reportAgain = (ThongKeCaNhanViewModel)((ViewResult)await reports.CaNhan(today,today)).Model!;
Check(reportAgain.TongSoGio == 11.0375m && reportAgain.TongSoCa == 2, "fresh database query returns the same recognized credit");
AttendanceCountingPolicyChecks.Run(Check);
await ShiftAttendanceChecks.RunAsync(Check);
await SingleUseQrChecks.RunAsync(Check);
AttendancePublicUrlChecks.Run(Check);
await DiningBatchChecks.RunAsync(Check);
await ScheduleDisplayChecks.RunAsync(Check);
Console.WriteLine($"All {checks} checks passed. Only isolated in-memory databases were used.");

sealed class MemoryTempData : ITempDataProvider
{
    public IDictionary<string,object> LoadTempData(HttpContext context) => new Dictionary<string,object>();
    public void SaveTempData(HttpContext context, IDictionary<string,object> values) { }
}
