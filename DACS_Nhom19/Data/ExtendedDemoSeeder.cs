using DACS_Nhom19.Helpers;
using DACS_Nhom19.Models;
using Microsoft.EntityFrameworkCore;

namespace DACS_Nhom19.Data;

// Synthetic people and operations; only called in the isolated DiningDemo database.
public static class ExtendedDemoSeeder
{
    public static async Task SeedAsync(ApplicationDbContext db)
    {
        if (await db.TaiKhoans.AnyAsync(x => x.TenDangNhap == "test_manager")) return;
        await using var tx = await db.Database.BeginTransactionAsync();
        var roles = await db.VaiTros.ToDictionaryAsync(x => x.TenVaiTro);
        var names = new[] { "Quản lý thử nghiệm", "Bếp thử nghiệm", "Nguyễn An", "Trần Bình", "Lê Chi", "Phạm Dũng", "Võ Hà", "Đỗ Linh", "Bùi Minh", "Hồ Ngọc" };
        var now = DiningClock.VietnamNow;
        var staff = new List<NhanVien>();
        for (var i = 0; i < names.Length; i++)
        {
            var role = i == 0 ? "Quản lý" : i == 1 ? "Bếp" : "Nhân viên";
            var account = new TaiKhoan { TenDangNhap = i == 0 ? "test_manager" : i == 1 ? "test_kitchen" : $"test_staff{i - 1:00}", MatKhau = PasswordHelper.Hash("Demo123!"), HoTenHienThi = names[i], MaVaiTro = roles[role].MaVaiTro, TrangThai = "Hoạt động", NgayTao = now };
            var employee = new NhanVien { MaNhanVienCode = $"TEST{i + 1:000}", HoTen = names[i], GioiTinh = i % 2 == 0 ? "Nam" : "Nữ", NgaySinh = new DateOnly(1995 + i, 3, 15), SoDienThoai = $"00000000{i:00}", Email = $"staff{i}@example.invalid", DiaChi = "Địa chỉ giả lập phục vụ kiểm thử", ChucVu = role, LoaiNhanVien = "Bán thời gian", NgayVaoLam = DateOnly.FromDateTime(now.AddMonths(-3)), SoCaToiThieuTuan = 3, SoGioToiThieuTuan = 12, TrangThai = "Đang làm", MaTaiKhoanNavigation = account };
            db.NhanViens.Add(employee);
            staff.Add(employee);
        }
        var shifts = new[] {
            new CaLam { MaCaCode = "TEST_SANG", TenCa = "Ca sáng", GioBatDau = new TimeOnly(7,0), GioKetThuc = new TimeOnly(11,0), LoaiCa = "Cố định", SoLuongNhanVienToiThieu = 2, SoLuongNhanVienToiDa = 10, TrangThai = "Hoạt động" },
            new CaLam { MaCaCode = "TEST_CHIEU", TenCa = "Ca chiều", GioBatDau = new TimeOnly(12,0), GioKetThuc = new TimeOnly(16,0), LoaiCa = "Cố định", SoLuongNhanVienToiThieu = 2, SoLuongNhanVienToiDa = 10, TrangThai = "Hoạt động" },
            new CaLam { MaCaCode = "TEST_TOI", TenCa = "Ca tối", GioBatDau = new TimeOnly(17,0), GioKetThuc = new TimeOnly(22,0), LoaiCa = "Cố định", SoLuongNhanVienToiThieu = 2, SoLuongNhanVienToiDa = 10, TrangThai = "Hoạt động" }
        };
        db.CaLams.AddRange(shifts);
        for (var i = 5; i <= 20; i++) db.BanAns.Add(new BanAn { TenBan = $"Bàn {i:00}", KhuVuc = i <= 10 ? "Tầng trệt" : "Sân vườn", SoCho = i % 3 == 0 ? 6 : 4, NgungSuDung = i == 20 });
        await db.SaveChangesAsync();
        foreach (var day in Enumerable.Range(-7, 22))
        foreach (var person in staff.Skip(2))
        {
            var shift = shifts[(person.MaNhanVien + day + 30) % 3];
            db.PhanCongCas.Add(new PhanCongCa { MaNhanVien = person.MaNhanVien, MaCa = shift.MaCa, NgayLam = DateOnly.FromDateTime(now.AddDays(day)), NgayTao = now, TrangThai = "Đã phân công", GhiChu = "Dữ liệu giả lập kiểm thử" });
        }
        await db.SaveChangesAsync();
        var menu = new (string Name, string Group, decimal Price)[] {
            ("Phở bò tái", "Món chính", 55000), ("Bún bò Huế", "Món chính", 60000), ("Cơm gà xối mỡ", "Món chính", 65000),
            ("Cơm tấm sườn", "Món chính", 55000), ("Mì xào bò", "Món chính", 75000), ("Cá kho tộ", "Món chính", 95000),
            ("Canh chua cá", "Canh", 85000), ("Canh rau", "Canh", 35000), ("Lẩu hải sản", "Lẩu", 299000), ("Lẩu bò", "Lẩu", 259000),
            ("Gỏi cuốn", "Khai vị", 45000), ("Chả giò", "Khai vị", 65000), ("Khoai tây chiên", "Khai vị", 40000),
            ("Rau muống xào tỏi", "Rau", 45000), ("Salad dầu giấm", "Rau", 50000), ("Đậu hũ chiên", "Khai vị", 35000),
            ("Nước suối", "Đồ uống", 15000), ("Cà phê sữa", "Đồ uống", 30000), ("Trà tắc", "Đồ uống", 25000),
            ("Nước cam", "Đồ uống", 40000), ("Sinh tố bơ", "Đồ uống", 45000), ("Chè hạt sen", "Tráng miệng", 30000),
            ("Sữa chua", "Tráng miệng", 20000), ("Trái cây", "Tráng miệng", 45000), ("Kem dừa", "Tráng miệng", 35000)
        };
        db.MonAns.AddRange(menu.Select(x => new MonAn { TenMon = x.Name, NhomMon = x.Group, DonGia = x.Price }));
        await db.SaveChangesAsync();
        var tables = await db.BanAns.OrderBy(x => x.MaBan).ToListAsync();
        var dishes = await db.MonAns.OrderBy(x => x.MaMon).ToListAsync();
        var actor = staff[2].MaTaiKhoan!.Value;
        for (var i = 0; i < 12; i++)
        {
            var time = now.AddDays(-i / 3).AddHours(-2);
            var visit = new LuotPhucVu { MaBan = tables[i].MaBan, NguoiMo = actor, GioMo = time, GioDong = i >= 4 ? time.AddHours(1) : null, GioDonXong = i >= 6 ? time.AddMinutes(75) : null };
            var ticket = new PhieuGoiMon { LuotPhucVu = visit, NguoiGui = actor, GioGui = time.AddMinutes(5), MaYeuCauGui = Guid.NewGuid() };
            var state = i >= 4 ? "Đã phục vụ" : new[] { "Mới nhận", "Đang làm", "Sẵn sàng", "Không thể làm" }[i];
            for (var j = 0; j < 3; j++)
            {
                var dish = dishes[(i * 3 + j) % dishes.Count];
                var line = new ChiTietGoiMon { PhieuGoiMon = ticket, MaMon = dish.MaMon, SoLuong = j + 1, DonGiaLucGoi = dish.DonGia, TrangThai = state, CapNhatLuc = time.AddMinutes(15), NguoiCapNhat = actor, GhiChu = "Phiếu giả lập để test", LyDoTuChoi = state == "Không thể làm" ? "Hết nguyên liệu (giả lập)" : null };
                line.LichSuMons.Add(new LichSuMon { TrangThai = "Mới nhận", ThoiDiem = time.AddMinutes(5), NguoiThucHien = actor });
                if (state != "Mới nhận") line.LichSuMons.Add(new LichSuMon { TrangThai = state, ThoiDiem = time.AddMinutes(15), NguoiThucHien = actor });
                db.ChiTietGoiMons.Add(line);
            }
        }
        foreach (var person in staff.Skip(2))
            db.DangKyCas.Add(new DangKyCa { MaNhanVien = person.MaNhanVien, MaCa = shifts[0].MaCa, NgayLam = DateOnly.FromDateTime(now.AddDays(20)), NgayDangKy = now, TrangThai = "Chờ duyệt", GhiChu = "Đăng ký giả lập chờ xử lý" });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
