-- Chạy một lần trên cơ sở dữ liệu DACN_Nhom2 hiện có.
-- Không chạy lại Nhom19_DACS.sql để tránh ghi đè dữ liệu hiện tại.
-- Required by filtered indexes, including when run through sqlcmd.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.VaiTro WHERE TenVaiTro = N'Bếp')
    INSERT dbo.VaiTro (TenVaiTro, MoTa) VALUES (N'Bếp', N'Nhận và cập nhật trạng thái món ăn');

CREATE TABLE dbo.BanAns (
    MaBan int IDENTITY(1,1) NOT NULL CONSTRAINT PK_BanAns PRIMARY KEY,
    TenBan nvarchar(30) NOT NULL,
    KhuVuc nvarchar(50) NOT NULL,
    SoCho int NOT NULL CONSTRAINT CK_BanAns_SoCho CHECK (SoCho BETWEEN 1 AND 50),
    NgungSuDung bit NOT NULL CONSTRAINT DF_BanAns_NgungSuDung DEFAULT (0)
);
CREATE UNIQUE INDEX IX_BanAns_TenBan ON dbo.BanAns(TenBan);

CREATE TABLE dbo.MonAns (
    MaMon int IDENTITY(1,1) NOT NULL CONSTRAINT PK_MonAns PRIMARY KEY,
    TenMon nvarchar(100) NOT NULL,
    NhomMon nvarchar(50) NOT NULL,
    DonGia decimal(12,2) NOT NULL CONSTRAINT CK_MonAns_DonGia CHECK (DonGia >= 0),
    TrangThai nvarchar(20) NOT NULL CONSTRAINT CK_MonAns_TrangThai CHECK (TrangThai IN (N'Còn bán', N'Tạm hết', N'Ngừng bán'))
);

CREATE TABLE dbo.LuotPhucVus (
    MaLuot int IDENTITY(1,1) NOT NULL CONSTRAINT PK_LuotPhucVus PRIMARY KEY,
    MaBan int NOT NULL CONSTRAINT FK_LuotPhucVus_BanAns REFERENCES dbo.BanAns(MaBan),
    NguoiMo int NOT NULL CONSTRAINT FK_LuotPhucVus_TaiKhoan REFERENCES dbo.TaiKhoan(MaTaiKhoan),
    GioMo datetime2 NOT NULL,
    GioDong datetime2 NULL,
    GioDonXong datetime2 NULL,
    CONSTRAINT CK_LuotPhucVus_ThoiGian CHECK (
        (GioDong IS NULL OR GioDong >= GioMo) AND
        (GioDonXong IS NULL OR (GioDong IS NOT NULL AND GioDonXong >= GioDong)))
);
CREATE UNIQUE INDEX IX_LuotPhucVus_MaBan ON dbo.LuotPhucVus(MaBan) WHERE GioDong IS NULL;
CREATE INDEX IX_LuotPhucVus_MaBan_GioMo ON dbo.LuotPhucVus(MaBan, GioMo DESC, MaLuot DESC) INCLUDE (GioDong, GioDonXong);

CREATE TABLE dbo.PhieuGoiMons (
    MaPhieu int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PhieuGoiMons PRIMARY KEY,
    MaLuot int NOT NULL CONSTRAINT FK_PhieuGoiMons_LuotPhucVus REFERENCES dbo.LuotPhucVus(MaLuot),
    NguoiGui int NOT NULL CONSTRAINT FK_PhieuGoiMons_TaiKhoan REFERENCES dbo.TaiKhoan(MaTaiKhoan),
    GioGui datetime2 NOT NULL
);

CREATE TABLE dbo.ChiTietGoiMons (
    MaChiTiet int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ChiTietGoiMons PRIMARY KEY,
    MaPhieu int NOT NULL CONSTRAINT FK_ChiTietGoiMons_PhieuGoiMons REFERENCES dbo.PhieuGoiMons(MaPhieu),
    MaMon int NOT NULL CONSTRAINT FK_ChiTietGoiMons_MonAns REFERENCES dbo.MonAns(MaMon),
    SoLuong int NOT NULL CONSTRAINT CK_ChiTietGoiMons_SoLuong CHECK (SoLuong BETWEEN 1 AND 99),
    DonGiaLucGoi decimal(12,2) NOT NULL,
    GhiChu nvarchar(255) NULL,
    TrangThai nvarchar(20) NOT NULL CONSTRAINT CK_ChiTietGoiMons_TrangThai CHECK (TrangThai IN (N'Mới nhận', N'Đang làm', N'Sẵn sàng', N'Đã phục vụ', N'Không thể làm')),
    LyDoTuChoi nvarchar(255) NULL,
    CapNhatLuc datetime2 NOT NULL,
    NguoiCapNhat int NULL CONSTRAINT FK_ChiTietGoiMons_TaiKhoan REFERENCES dbo.TaiKhoan(MaTaiKhoan)
);
CREATE INDEX IX_ChiTietGoiMons_TrangThai ON dbo.ChiTietGoiMons(TrangThai);

CREATE TABLE dbo.LichSuMons (
    MaLichSu int IDENTITY(1,1) NOT NULL CONSTRAINT PK_LichSuMons PRIMARY KEY,
    MaChiTiet int NOT NULL CONSTRAINT FK_LichSuMons_ChiTietGoiMons REFERENCES dbo.ChiTietGoiMons(MaChiTiet),
    TrangThai nvarchar(20) NOT NULL,
    GhiChu nvarchar(255) NULL,
    ThoiDiem datetime2 NOT NULL,
    NguoiThucHien int NOT NULL CONSTRAINT FK_LichSuMons_TaiKhoan REFERENCES dbo.TaiKhoan(MaTaiKhoan)
);

COMMIT TRANSACTION;
