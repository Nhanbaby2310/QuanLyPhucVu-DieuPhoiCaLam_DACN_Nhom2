using DACS_Nhom19.Helpers;
using DACS_Nhom19.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;

namespace DACS_Nhom19.Data;

public static class DiningDemoSeeder
{
    // Chỉ gọi khi DiningDemo=true và connection string trỏ tới DB demo riêng.
    public static async Task SeedAsync(ApplicationDbContext db)
    {
        await UpgradeExistingDemoAsync(db);
        await db.Database.EnsureCreatedAsync();
        if (await db.VaiTros.AnyAsync()) return;

        var adminRole = new VaiTro { TenVaiTro = "Admin", MoTa = "Quản trị demo" };
        db.VaiTros.AddRange(adminRole,
            new VaiTro { TenVaiTro = "Quản lý" },
            new VaiTro { TenVaiTro = "Nhân viên" },
            new VaiTro { TenVaiTro = "Bếp" });
        await db.SaveChangesAsync();

        db.TaiKhoans.Add(new TaiKhoan
        {
            TenDangNhap = "demo_admin",
            MatKhau = PasswordHelper.Hash("Demo123!"),
            HoTenHienThi = "Quản trị demo",
            MaVaiTro = adminRole.MaVaiTro,
            TrangThai = "Hoạt động",
            NgayTao = DateTime.Now
        });
        db.BanAns.AddRange(
            new BanAn { TenBan = "Bàn 01", KhuVuc = "Tầng trệt", SoCho = 4 },
            new BanAn { TenBan = "Bàn 02", KhuVuc = "Tầng trệt", SoCho = 2 },
            new BanAn { TenBan = "Bàn 03", KhuVuc = "Tầng trệt", SoCho = 6 },
            new BanAn { TenBan = "Bàn 04", KhuVuc = "Sân vườn", SoCho = 4 });
        db.MonAns.AddRange(
            new MonAn { TenMon = "Cơm chiên hải sản", NhomMon = "Món chính", DonGia = 85000 },
            new MonAn { TenMon = "Bò lúc lắc", NhomMon = "Món chính", DonGia = 120000 },
            new MonAn { TenMon = "Gỏi ngó sen", NhomMon = "Khai vị", DonGia = 75000 },
            new MonAn { TenMon = "Trà đào", NhomMon = "Đồ uống", DonGia = 35000 },
            new MonAn { TenMon = "Bánh flan", NhomMon = "Tráng miệng", DonGia = 30000, TrangThai = "Tạm hết" });
        await db.SaveChangesAsync();
    }

    private static async Task UpgradeExistingDemoAsync(ApplicationDbContext db)
    {
        if (!await HasColumnAsync(db, "BanAns", "TrangThai")) return;

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE BanAns ADD COLUMN NgungSuDung INTEGER NOT NULL DEFAULT 0");
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE BanAns SET NgungSuDung = 1 WHERE TrangThai = 'Ngưng sử dụng'");
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE LuotPhucVus ADD COLUMN GioDonXong TEXT NULL");
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE LuotPhucVus SET GioDonXong = GioDong
            WHERE GioDong IS NOT NULL AND NOT (
                MaLuot = (SELECT v.MaLuot FROM LuotPhucVus v
                    WHERE v.MaBan = LuotPhucVus.MaBan AND v.GioDong IS NOT NULL
                    ORDER BY v.GioMo DESC, v.MaLuot DESC LIMIT 1)
                AND EXISTS (SELECT 1 FROM BanAns b
                    WHERE b.MaBan = LuotPhucVus.MaBan AND b.TrangThai = 'Cần dọn'))
            """);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE BanAns DROP COLUMN TrangThai");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE LuotPhucVus DROP COLUMN TrangThai");
        if (await HasColumnAsync(db, "CaLam", "SoGio"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE CaLam DROP COLUMN SoGio");
        await transaction.CommitAsync();
    }

    private static async Task<bool> HasColumnAsync(ApplicationDbContext db, string table, string column)
    {
        var connection = db.Database.GetDbConnection();
        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere) await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT 1 FROM pragma_table_info('{table}') WHERE name = '{column}' LIMIT 1";
            if (db.Database.CurrentTransaction != null)
                command.Transaction = db.Database.CurrentTransaction.GetDbTransaction();
            return await command.ExecuteScalarAsync() != null;
        }
        finally
        {
            if (openedHere) await db.Database.CloseConnectionAsync();
        }
    }
}
