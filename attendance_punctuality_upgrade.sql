-- SSMS: chon dung database dang dung (DACN_Nhom2 hoac DACN_Nhom2_Demo7Ngay), roi chay.
-- Bo sung cot va bang nhat ky; giu nguyen gio vao/ra va du lieu hien co.
SET XACT_ABORT ON;
SET NOCOUNT ON;
IF OBJECT_ID(N'dbo.ChamCongCa',N'U') IS NULL OR OBJECT_ID(N'dbo.TaiKhoan',N'U') IS NULL
    THROW 51200,N'Can chon database da co bang ChamCongCa va TaiKhoan.',1;
BEGIN TRY
    BEGIN TRANSACTION;
    IF COL_LENGTH(N'dbo.ChamCongCa',N'SoGiayDiTre') IS NULL
        ALTER TABLE dbo.ChamCongCa ADD SoGiayDiTre int NULL;
    IF COL_LENGTH(N'dbo.ChamCongCa',N'DiTre') IS NULL
        ALTER TABLE dbo.ChamCongCa ADD DiTre bit NOT NULL CONSTRAINT DF_ChamCongCa_DiTre DEFAULT(0);
    IF COL_LENGTH(N'dbo.ChamCongCa',N'MienViPhamChuyenCan') IS NULL
        ALTER TABLE dbo.ChamCongCa ADD MienViPhamChuyenCan bit NOT NULL CONSTRAINT DF_ChamCongCa_MienChuyenCan DEFAULT(0);
    IF COL_LENGTH(N'dbo.ChamCongCa',N'LyDoDieuChinhChuyenCan') IS NULL
        ALTER TABLE dbo.ChamCongCa ADD LyDoDieuChinhChuyenCan nvarchar(255) NULL;
    IF COL_LENGTH(N'dbo.ChamCongCa',N'NguoiDieuChinhChuyenCan') IS NULL
        ALTER TABLE dbo.ChamCongCa ADD NguoiDieuChinhChuyenCan int NULL;
    IF COL_LENGTH(N'dbo.ChamCongCa',N'DieuChinhChuyenCanLuc') IS NULL
        ALTER TABLE dbo.ChamCongCa ADD DieuChinhChuyenCanLuc datetime2 NULL;
    IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_ChamCongCa_NguoiDieuChinhChuyenCan')
        EXEC(N'ALTER TABLE dbo.ChamCongCa ADD CONSTRAINT FK_ChamCongCa_NguoiDieuChinhChuyenCan
            FOREIGN KEY(NguoiDieuChinhChuyenCan) REFERENCES dbo.TaiKhoan(MaTaiKhoan)');
    IF OBJECT_ID(N'dbo.DieuChinhChuyenCan',N'U') IS NULL
        CREATE TABLE dbo.DieuChinhChuyenCan(
            MaDieuChinh int IDENTITY(1,1) NOT NULL CONSTRAINT PK_DieuChinhChuyenCan PRIMARY KEY,
            MaPhanCong int NOT NULL,
            MaTaiKhoan int NOT NULL,
            MienViPham bit NOT NULL,
            LyDo nvarchar(255) NOT NULL,
            ThoiDiem datetime2 NOT NULL,
            CONSTRAINT FK_DieuChinhChuyenCan_ChamCongCa FOREIGN KEY(MaPhanCong) REFERENCES dbo.ChamCongCa(MaPhanCong),
            CONSTRAINT FK_DieuChinhChuyenCan_TaiKhoan FOREIGN KEY(MaTaiKhoan) REFERENCES dbo.TaiKhoan(MaTaiKhoan),
            CONSTRAINT CK_DieuChinhChuyenCan_LyDo CHECK(LEN(LTRIM(RTRIM(LyDo)))>0)
        );
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.DieuChinhChuyenCan') AND name=N'IX_DieuChinhChuyenCan_PhanCong_ThoiDiem')
        CREATE INDEX IX_DieuChinhChuyenCan_PhanCong_ThoiDiem ON dbo.DieuChinhChuyenCan(MaPhanCong,ThoiDiem,MaDieuChinh);
    COMMIT;
    SELECT DB_NAME() AS DatabaseDaNangCap,N'Da bo sung chuyen can va nhat ky dieu chinh.' AS KetQua;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
