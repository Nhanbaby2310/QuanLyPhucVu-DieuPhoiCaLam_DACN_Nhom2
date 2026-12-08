-- SSMS: chon database dang duoc web su dung, sau do chay script.
-- Chi them bang QR dung mot lan; khong thay doi du lieu cham cong hien co.
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

IF OBJECT_ID(N'dbo.TaiKhoan', N'U') IS NULL OR OBJECT_ID(N'dbo.PhanCongCa', N'U') IS NULL
    THROW 51210, N'Can chon database da co bang TaiKhoan va PhanCongCa.', 1;

BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.MaQrChamCong', N'U') IS NULL
        CREATE TABLE dbo.MaQrChamCong
        (
            Nonce varchar(32) NOT NULL CONSTRAINT PK_MaQrChamCong PRIMARY KEY,
            Loai nvarchar(10) NOT NULL,
            TaoLucUtc datetime2 NOT NULL,
            HetHanUtc datetime2 NOT NULL,
            TaoBoi int NOT NULL,
            HuyLucUtc datetime2 NULL,
            DaDungLucUtc datetime2 NULL,
            MaTaiKhoanSuDung int NULL,
            MaPhanCong int NULL,
            CONSTRAINT FK_MaQrChamCong_NguoiTao FOREIGN KEY(TaoBoi) REFERENCES dbo.TaiKhoan(MaTaiKhoan),
            CONSTRAINT FK_MaQrChamCong_NguoiSuDung FOREIGN KEY(MaTaiKhoanSuDung) REFERENCES dbo.TaiKhoan(MaTaiKhoan),
            CONSTRAINT FK_MaQrChamCong_PhanCongCa FOREIGN KEY(MaPhanCong) REFERENCES dbo.PhanCongCa(MaPhanCong),
            CONSTRAINT CK_MaQrChamCong_Han CHECK(HetHanUtc > TaoLucUtc),
            CONSTRAINT CK_MaQrChamCong_SuDung CHECK(
                (DaDungLucUtc IS NULL AND MaTaiKhoanSuDung IS NULL AND MaPhanCong IS NULL)
                OR (DaDungLucUtc IS NOT NULL AND MaTaiKhoanSuDung IS NOT NULL AND MaPhanCong IS NOT NULL))
        );
    -- Khôi phục đúng literal Unicode nếu công cụ cũ đã đọc script bằng ANSI.
    IF OBJECT_ID(N'dbo.CK_MaQrChamCong_Loai', N'C') IS NOT NULL
        ALTER TABLE dbo.MaQrChamCong DROP CONSTRAINT CK_MaQrChamCong_Loai;
    ALTER TABLE dbo.MaQrChamCong WITH CHECK ADD CONSTRAINT CK_MaQrChamCong_Loai
        CHECK(Loai IN (N'Vào', N'Ra'));
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.MaQrChamCong') AND name = N'IX_MaQrChamCong_HetHanUtc')
        CREATE INDEX IX_MaQrChamCong_HetHanUtc ON dbo.MaQrChamCong(HetHanUtc);
    COMMIT;
    SELECT DB_NAME() AS DatabaseDaNangCap, N'Da bo sung QR dung mot lan. Du lieu cham cong duoc giu nguyen.' AS KetQua;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK;
    THROW;
END CATCH;
