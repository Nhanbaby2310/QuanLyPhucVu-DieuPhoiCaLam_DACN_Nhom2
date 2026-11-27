using System.Security.Claims;
using DACS_Nhom19.Controllers;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.Options;
using DACS_Nhom19.Services.Attendance;
using DACS_Nhom19.Services.Scheduling;
using DACS_Nhom19.ViewModels;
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
full.ChamCong = new ChamCongCa { PhanCong = full, GioVao = start.AddMinutes(-5), GioRa = end.AddMinutes(10) };
partial.ChamCong = new ChamCongCa { PhanCong = partial, GioVao = start.AddHours(1), GioRa = end };
missing.ChamCong = new ChamCongCa { PhanCong = missing, GioVao = start };
AttendanceCalculator.Calculate(full.ChamCong, options, end.AddMinutes(10));
AttendanceCalculator.Calculate(partial.ChamCong, options, end.AddMinutes(10));
AttendanceCalculator.Calculate(missing.ChamCong, options, end.AddHours(3));
legacy.TrangThai = "Hoàn thành";
db.PhanCongCas.AddRange(full, partial, legacy, missing);
await db.SaveChangesAsync();
Check(full.ChamCong.DuCa && AttendanceCalculator.RecognizedHours(full) == 4m, "clip early/late punches to scheduled hours");
Check(!partial.ChamCong.DuCa && AttendanceCalculator.RecognizedHours(partial) == 3m, "partial shift keeps actual hours");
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
Check(adminVm.CaHoanThanhHomNay == 2, "admin daily full-shift count");
Check(adminVm.NhanVienChuaDat.Single().SoCaDaLam == 2 &&
    adminVm.NhanVienChuaDat.Single().TongGioLam == 11d, "weekly dashboard includes partial hours without full-shift credit");
var employeeHome = WithUser(new HomeController(NullLogger<HomeController>.Instance, db), "Nhân viên");
var employeeVm = (NhanVienDashboardViewModel)((ViewResult)await employeeHome.Index()).Model!;
Check(employeeVm.SoCaTrongTuan == 2 && employeeVm.TongGioTrongTuan == 11m, "employee dashboard agrees with manager");
var reports = WithUser(new ThongKeController(db), "Nhân viên");
var personal = (ThongKeCaNhanViewModel)((ViewResult)await reports.CaNhan(today,today)).Model!;
Check(personal.TongSoCa == 2 && personal.TongSoGio == 11m, "personal report uses actual credited hours");
var total = (ThongKeTongHopPageViewModel)((ViewResult)await reports.TongHop(null,today,today)).Model!;
Check(total.DanhSach.Single().TongSoCa == 2 && total.DanhSach.Single().TongSoGio == 11m, "aggregate report agrees");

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

var qr = new AttendanceQrService(new EphemeralDataProtectionProvider(), Options.Create(options));
var token = qr.Create("Vào");
Check(qr.Read(token)?.Loai == "Vào" && qr.Read(token + "invalid") == null, "signed QR validates and rejects tampering");
var service = new AttendanceService(db, qr, Options.Create(options));
try { await service.RecordAsync(account.MaTaiKhoan + 1000, full.MaPhanCong,token); throw new Exception("Expected rejection"); }
catch (AttendanceRuleException) { Check(true, "reject unrecognized account"); }
// Drop tracked snapshots and query again to verify Include paths, not cached navigation fixup.
db.ChangeTracker.Clear();
var reportAgain = (ThongKeCaNhanViewModel)((ViewResult)await reports.CaNhan(today,today)).Model!;
Check(reportAgain.TongSoGio == 11m, "fresh database query loads attendance navigation");
Console.WriteLine($"All {checks} checks passed. Only an isolated in-memory database was used.");

sealed class MemoryTempData : ITempDataProvider
{
    public IDictionary<string,object> LoadTempData(HttpContext context) => new Dictionary<string,object>();
    public void SaveTempData(HttpContext context, IDictionary<string,object> values) { }
}
