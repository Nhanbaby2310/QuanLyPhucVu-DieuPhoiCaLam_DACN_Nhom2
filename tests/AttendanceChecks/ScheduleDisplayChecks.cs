using System.Security.Claims;
using DACS_Nhom19.Controllers;
using DACS_Nhom19.Data;
using DACS_Nhom19.Models;
using DACS_Nhom19.Services.Attendance;
using DACS_Nhom19.Services.Scheduling;
using DACS_Nhom19.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

internal static class ScheduleDisplayChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        // Chỉ dùng bộ nhớ RAM; không kết nối hoặc sửa CSDL của người dùng.
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var now = AttendanceCalculator.VietnamNow;
        var today = DateOnly.FromDateTime(now);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var role = new VaiTro { TenVaiTro = "Nhân viên" };
        NhanVien Employee(string code) => new()
        {
            MaNhanVienCode = code, HoTen = code, GioiTinh = "Nam", SoDienThoai = code == "SCHEDULE1" ? "0000000001" : "0000000002",
            DiaChi = "", ChucVu = "Phục vụ", LoaiNhanVien = "Part-time", TrangThai = "Đang làm",
            SoCaToiThieuTuan = 4, SoGioToiThieuTuan = 16,
            MaTaiKhoanNavigation = new TaiKhoan { TenDangNhap = code, MatKhau = "not-used",
                HoTenHienThi = code, NgayTao = now, TrangThai = "Hoạt động", MaVaiTroNavigation = role }
        };
        var employee = Employee("SCHEDULE1");
        var other = Employee("SCHEDULE2");
        var shift = new CaLam { MaCaCode = "SCHEDULE", TenCa = "Ca kiểm tra lịch", LoaiCa = "Chuẩn",
            TrangThai = "Hoạt động", GioBatDau = new(7, 0), GioKetThuc = new(11, 0),
            SoLuongNhanVienToiThieu = 1, SoLuongNhanVienToiDa = 10 };
        PhanCongCa Assignment(NhanVien nv, DateOnly date, string status = "Đã phân công") => new()
        {
            MaNhanVienNavigation = nv, MaCaNavigation = shift, NgayLam = date,
            NgayTao = now, TrangThai = status
        };
        DangKyCa Registration(NhanVien nv, DateOnly date, string status) => new()
        {
            MaNhanVienNavigation = nv, MaCaNavigation = shift, NgayLam = date,
            NgayDangKy = now, TrangThai = status
        };
        // Thêm theo thứ tự ngược để kiểm tra sắp xếp và loại bỏ giới hạn 5 dòng.
        for (int i = 8; i >= -1; i--)
        {
            db.PhanCongCas.Add(Assignment(employee, today.AddDays(i), i == 1 ? "Đổi ca" : "Đã phân công"));
            db.DangKyCas.Add(Registration(employee, today.AddDays(i),
                i % 3 == 0 ? "Đã duyệt" : i % 3 == 1 ? "Chờ duyệt" : "Từ chối"));
        }
        db.PhanCongCas.AddRange(Assignment(employee, today.AddDays(9), "Đã hủy"),
            Assignment(employee, today.AddDays(10), "Hoàn thành"),
            Assignment(employee, today.AddDays(11), "Nghỉ"));
        foreach (var date in new[] { today.AddDays(2), monday.AddDays(-1), monday, monday.AddDays(6), monday.AddDays(7) }.Distinct())
            db.PhanCongCas.Add(Assignment(other, date));
        db.DangKyCas.Add(Registration(other, today, "Chờ duyệt"));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        HomeController Home(int accountId) => new(NullLogger<HomeController>.Instance, db)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, accountId.ToString()),
                    new Claim(ClaimTypes.Role, "Nhân viên")
                }, "test"))
            } }
        };
        var home = Home(employee.MaTaiKhoan!.Value);
        var view = (ViewResult)await home.LichLamCuaToi();
        var model = (LichLamCuaToiViewModel)view.Model!;
        check(model.CaSapToi.Count == 9, "personal schedule includes every upcoming assignment beyond five");
        check(model.DangKySapToi.Count == 9, "personal schedule includes every upcoming registration beyond five");
        check(model.CaSapToi.All(x => x.MaNhanVien == employee.MaNhanVien)
            && model.DangKySapToi.All(x => x.MaNhanVien == employee.MaNhanVien), "personal schedule excludes other employees");
        check(model.CaSapToi.Select(x => x.NgayLam).SequenceEqual(Enumerable.Range(0, 9).Select(today.AddDays)),
            "personal assignments include today and sort nearest date first");
        check(model.DangKySapToi.Select(x => x.NgayLam).SequenceEqual(Enumerable.Range(0, 9).Select(today.AddDays)),
            "personal registrations exclude past dates and sort nearest date first");
        check(model.DangKySapToi.Select(x => x.TrangThai).Distinct().Count() == 3,
            "pending approved and rejected registrations retain their actual statuses");
        check(model.CaSapToi.Any(x => x.TrangThai == "Đổi ca")
            && model.CaSapToi.All(x => x.TrangThai is "Đã phân công" or "Đổi ca"),
            "upcoming assignments include changed shifts and exclude canceled completed or leave records");
        check(model.HoTen == employee.HoTen && model.TuNgay == today, "personal schedule uses signed-in employee and Vietnam date");
        var dashboard = (NhanVienDashboardViewModel)((ViewResult)await home.Index()).Model!;
        check(dashboard.SoCaSapToi == model.CaSapToi.Count
            && dashboard.CaSapToi.Select(x => x.MaPhanCong).SequenceEqual(model.CaSapToi.Select(x => x.MaPhanCong))
            && dashboard.DangKyCuaToi.Select(x => x.MaDangKy).SequenceEqual(model.DangKySapToi.Select(x => x.MaDangKy)),
            "employee dashboard and personal schedule show identical upcoming records");
        var empty = (LichLamCuaToiViewModel)((ViewResult)await Home(other.MaTaiKhoan!.Value).LichLamCuaToi()).Model!;
        check(empty.CaSapToi.All(x => x.MaNhanVien == other.MaNhanVien), "switching account never reuses first employee schedule");
        check(((ViewResult)await Home(int.MaxValue).LichLamCuaToi()).ViewName == "NhanVienChuaLienKet",
            "unlinked account displays existing employee-link notice");
        var invalidHome = new HomeController(NullLogger<HomeController>.Instance, db)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        check(await invalidHome.LichLamCuaToi() is ForbidResult, "missing account claim cannot read personal schedule");
        var action = typeof(HomeController).GetMethod(nameof(HomeController.LichLamCuaToi))!;
        check(action.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()
            .Any(x => x.Roles == "Nhân viên") && action.GetParameters().Length == 0,
            "personal schedule requires employee role and accepts no employee ID parameter");

        var manager = new PhanCongCaController(db, null!);
        var all = (IEnumerable<PhanCongCa>)((ViewResult)await manager.Index("", "", null, "")).Model!;
        check(all.Count() == await db.PhanCongCas.CountAsync(), "assignment list keeps show-all behavior when week filter is absent");
        var week = ((IEnumerable<PhanCongCa>)((ViewResult)await manager.Index("", "2000-01-01", null, "", true)).Model!).ToList();
        check(week.Count == await db.PhanCongCas.CountAsync(x => x.NgayLam >= monday && x.NgayLam <= monday.AddDays(6)),
            "current-week button replaces old day filter with Monday through Sunday");
        check(week.All(x => x.NgayLam >= monday && x.NgayLam <= monday.AddDays(6))
            && week.Any(x => x.NgayLam == monday) && week.Any(x => x.NgayLam == monday.AddDays(6)),
            "current-week boundaries include Monday and Sunday without adjacent weeks");
        var filtered = ((IEnumerable<PhanCongCa>)((ViewResult)await manager.Index(employee.HoTen, "", shift.MaCa, "Đã phân công", true)).Model!).ToList();
        check(filtered.Count > 0 && filtered.All(x => x.MaNhanVien == employee.MaNhanVien && x.MaCa == shift.MaCa
            && x.TrangThai == "Đã phân công" && x.NgayLam >= monday && x.NgayLam <= monday.AddDays(6)),
            "current-week filter retains employee shift and status filters");
        var singleDay = (IEnumerable<PhanCongCa>)((ViewResult)await manager.Index("", today.ToString("yyyy-MM-dd"), null, "")).Model!;
        check(singleDay.Any() && singleDay.All(x => x.NgayLam == today), "existing single-day filter remains available");
        manager.Calendar();
        check((string)manager.ViewBag.HomNay == today.ToString("yyyy-MM-dd"), "calendar current-week target uses Vietnam date");
        check(!db.ChangeTracker.HasChanges(), "schedule reads leave database records unchanged");
    }
}
