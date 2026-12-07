-- Chon database dang dung trong SSMS, roi chay. Co the chay lai.
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
IF OBJECT_ID(N'dbo.PhieuGoiMons',N'U') IS NULL
    THROW 51301,N'Can chon database da co bang PhieuGoiMons.',1;
BEGIN TRY
    BEGIN TRANSACTION;
    IF COL_LENGTH(N'dbo.PhieuGoiMons',N'MaYeuCauGui') IS NULL
        ALTER TABLE dbo.PhieuGoiMons ADD MaYeuCauGui uniqueidentifier NULL;
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.PhieuGoiMons') AND name=N'UX_PhieuGoiMons_MaYeuCauGui')
        EXEC(N'CREATE UNIQUE INDEX UX_PhieuGoiMons_MaYeuCauGui ON dbo.PhieuGoiMons(MaYeuCauGui) WHERE MaYeuCauGui IS NOT NULL');
    COMMIT;
    SELECT DB_NAME() AS DatabaseDaNangCap,N'Da bo sung gui danh sach mon va chong gui lap.' AS KetQua;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
