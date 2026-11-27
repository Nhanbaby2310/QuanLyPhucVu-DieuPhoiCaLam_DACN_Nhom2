-- Chạy một lần trên SQL Server đã có bảng từ dining_setup.sql phiên bản cũ.
-- Sao lưu CSDL trước khi chạy. Script dừng nếu trạng thái cũ và lượt phục vụ lệch nhau.
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.BanAns', N'U') IS NULL OR OBJECT_ID(N'dbo.LuotPhucVus', N'U') IS NULL
    THROW 52000, N'Chưa có bảng bàn ăn để chuyển đổi.', 1;
IF COL_LENGTH(N'dbo.BanAns', N'TrangThai') IS NULL
    THROW 52001, N'Schema bàn ăn đã được chuyển đổi hoặc không đúng phiên bản.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.LuotPhucVus
    WHERE (GioDong IS NULL AND TrangThai <> N'Đang phục vụ')
       OR (GioDong IS NOT NULL AND TrangThai <> N'Đã đóng')
)
    THROW 52002, N'Trạng thái lượt và giờ đóng đang lệch; cần sửa dữ liệu trước.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.BanAns b
    OUTER APPLY (
        SELECT TOP (1) v.MaLuot, v.GioDong
        FROM dbo.LuotPhucVus v WHERE v.MaBan = b.MaBan
        ORDER BY v.GioMo DESC, v.MaLuot DESC
    ) latest
    WHERE (b.TrangThai = N'Đang phục vụ' AND (latest.MaLuot IS NULL OR latest.GioDong IS NOT NULL))
       OR (b.TrangThai = N'Cần dọn' AND (latest.MaLuot IS NULL OR latest.GioDong IS NULL))
       OR (b.TrangThai IN (N'Trống', N'Ngưng sử dụng') AND latest.MaLuot IS NOT NULL AND latest.GioDong IS NULL)
)
    THROW 52003, N'Trạng thái bàn và lượt mới nhất đang lệch; cần sửa dữ liệu trước.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    ALTER TABLE dbo.BanAns ADD NgungSuDung bit NOT NULL
        CONSTRAINT DF_BanAns_NgungSuDung DEFAULT (0);
    UPDATE dbo.BanAns SET NgungSuDung = 1 WHERE TrangThai = N'Ngưng sử dụng';

    ALTER TABLE dbo.LuotPhucVus ADD GioDonXong datetime2 NULL;
    -- Dữ liệu cũ không ghi giờ dọn: dùng giờ đóng làm dấu "đã dọn" cho lượt cũ.
    ;WITH ClosedVisits AS (
        SELECT v.MaLuot, v.GioDong, b.TrangThai,
            ROW_NUMBER() OVER (PARTITION BY v.MaBan ORDER BY v.GioMo DESC, v.MaLuot DESC) AS ThuTu
        FROM dbo.LuotPhucVus v
        JOIN dbo.BanAns b ON b.MaBan = v.MaBan
        WHERE v.GioDong IS NOT NULL
    )
    UPDATE v SET GioDonXong = v.GioDong
    FROM dbo.LuotPhucVus v
    JOIN ClosedVisits x ON x.MaLuot = v.MaLuot
    WHERE NOT (x.TrangThai = N'Cần dọn' AND x.ThuTu = 1);

    ALTER TABLE dbo.BanAns DROP CONSTRAINT CK_BanAns_TrangThai;
    ALTER TABLE dbo.BanAns DROP COLUMN TrangThai;
    ALTER TABLE dbo.LuotPhucVus DROP CONSTRAINT CK_LuotPhucVus_TrangThai;
    ALTER TABLE dbo.LuotPhucVus DROP COLUMN TrangThai;
    ALTER TABLE dbo.LuotPhucVus ADD CONSTRAINT CK_LuotPhucVus_ThoiGian CHECK (
        (GioDong IS NULL OR GioDong >= GioMo) AND
        (GioDonXong IS NULL OR (GioDong IS NOT NULL AND GioDonXong >= GioDong)));
    CREATE INDEX IX_LuotPhucVus_MaBan_GioMo ON dbo.LuotPhucVus
        (MaBan, GioMo DESC, MaLuot DESC) INCLUDE (GioDong, GioDonXong);

    IF OBJECT_ID(N'dbo.vw_LichLamChiTiet', N'V') IS NOT NULL
        EXEC(N'ALTER VIEW dbo.vw_LichLamChiTiet AS
            SELECT pc.MaPhanCong, pc.NgayLam, nv.MaNhanVienCode, nv.HoTen,
                nv.ChucVu, nv.LoaiNhanVien, cl.MaCaCode, cl.TenCa,
                cl.GioBatDau, cl.GioKetThuc,
                CONVERT(decimal(4,2), DATEDIFF(minute, cl.GioBatDau, cl.GioKetThuc) / 60.0) AS SoGio,
                cl.LoaiCa, pc.TrangThai, pc.GhiChu, tk.HoTenHienThi AS NguoiTao
            FROM dbo.PhanCongCa pc
            JOIN dbo.NhanVien nv ON nv.MaNhanVien = pc.MaNhanVien
            JOIN dbo.CaLam cl ON cl.MaCa = pc.MaCa
            LEFT JOIN dbo.TaiKhoan tk ON tk.MaTaiKhoan = pc.NguoiTao');

    IF OBJECT_ID(N'dbo.vw_ThongKeCaVaGioNhanVien', N'V') IS NOT NULL
        EXEC(N'ALTER VIEW dbo.vw_ThongKeCaVaGioNhanVien AS
            SELECT nv.MaNhanVien, nv.MaNhanVienCode, nv.HoTen, nv.ChucVu,
                nv.LoaiNhanVien, nv.SoCaToiThieuTuan, nv.SoGioToiThieuTuan,
                COUNT(pc.MaPhanCong) AS TongSoCa,
                ISNULL(SUM(CASE WHEN pc.TrangThai <> N''Đã hủy''
                    THEN CONVERT(decimal(4,2), DATEDIFF(minute, cl.GioBatDau, cl.GioKetThuc) / 60.0) ELSE 0 END), 0) AS TongSoGio
            FROM dbo.NhanVien nv
            LEFT JOIN dbo.PhanCongCa pc ON pc.MaNhanVien = nv.MaNhanVien
            LEFT JOIN dbo.CaLam cl ON cl.MaCa = pc.MaCa
            GROUP BY nv.MaNhanVien, nv.MaNhanVienCode, nv.HoTen, nv.ChucVu,
                nv.LoaiNhanVien, nv.SoCaToiThieuTuan, nv.SoGioToiThieuTuan');

    IF COL_LENGTH(N'dbo.CaLam', N'SoGio') IS NOT NULL
        ALTER TABLE dbo.CaLam DROP COLUMN SoGio;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
