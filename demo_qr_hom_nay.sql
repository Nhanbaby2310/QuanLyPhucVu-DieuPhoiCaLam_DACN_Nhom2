-- Chi dung cho CSDL mau Demo. Khong tao gio vao/ra gia va khong reset ca da quet.
-- Hai tai khoan demo_nv01/demo_nv02 se tu quet QR de tao du lieu thuc.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
IF DB_NAME() NOT LIKE N'%Demo%'
    THROW 51220, N'Script ca thu chi chay trong CSDL Demo.', 1;
DECLARE @now datetime2 = DATEADD(hour,7,SYSUTCDATETIME());
DECLARE @today date = CAST(@now AS date);
DECLARE @code varchar(20) = 'QR' + CONVERT(char(8),@today,112);
DECLARE @start time(0) = CASE
    WHEN DATEPART(hour,@now) >= 18 THEN CAST('17:59:00' AS time)
    WHEN DATEPART(hour,@now) = 0 THEN CAST('00:00:00' AS time)
    ELSE CAST(DATEADD(hour,DATEPART(hour,@now)-1,CAST(@today AS datetime2)) AS time) END;
DECLARE @end time(0) = DATEADD(hour,6,@start);
BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS(SELECT 1 FROM dbo.CaLam WHERE MaCaCode=@code)
        INSERT INTO dbo.CaLam(MaCaCode,TenCa,LoaiCa,GioBatDau,GioKetThuc,
            SoLuongNhanVienToiThieu,SoLuongNhanVienToiDa,TrangThai,GhiChu)
        VALUES(@code,N'Ca demo QR ' + CONVERT(nvarchar(10),@today,103),N'Chuẩn',
            @start,@end,1,10,N'Hoạt động',N'Dữ liệu demo: tính công theo ca, đi trễ ghi riêng, không yêu cầu làm bù.');
    DECLARE @ca int = (SELECT MaCa FROM dbo.CaLam WHERE MaCaCode=@code);
    DECLARE @creator int = (SELECT TOP(1) MaTaiKhoan FROM dbo.TaiKhoan
        WHERE TenDangNhap='demo_admin' AND TrangThai=N'Hoạt động');
    IF @creator IS NULL OR (SELECT COUNT(*) FROM dbo.NhanVien n JOIN dbo.TaiKhoan t ON t.MaTaiKhoan=n.MaTaiKhoan
        WHERE t.TenDangNhap IN('demo_nv01','demo_nv02') AND t.TrangThai=N'Hoạt động' AND n.TrangThai=N'Đang làm') <> 2
        THROW 51221, N'Can du hai tai khoan nhan vien demo va demo_admin dang hoat dong.', 1;
    INSERT INTO dbo.PhanCongCa(MaNhanVien,MaCa,NgayLam,TrangThai,GhiChu,NgayTao,NguoiTao)
        SELECT n.MaNhanVien,@ca,@today,N'Đã phân công',
            N'DEMO QR: tự quét vào/ra. Hoàn thành đến cuối ca thì tính công theo lịch.',@now,@creator
        FROM dbo.NhanVien n JOIN dbo.TaiKhoan t ON t.MaTaiKhoan=n.MaTaiKhoan
        WHERE t.TenDangNhap IN('demo_nv01','demo_nv02')
            AND NOT EXISTS(SELECT 1 FROM dbo.PhanCongCa p WHERE p.MaNhanVien=n.MaNhanVien AND p.MaCa=@ca AND p.NgayLam=@today);
    COMMIT;
    SELECT DB_NAME() AS CoSoDuLieu,t.TenDangNhap,n.HoTen,p.MaPhanCong,p.NgayLam,c.GioBatDau,c.GioKetThuc,p.TrangThai
    FROM dbo.PhanCongCa p JOIN dbo.CaLam c ON c.MaCa=p.MaCa
        JOIN dbo.NhanVien n ON n.MaNhanVien=p.MaNhanVien JOIN dbo.TaiKhoan t ON t.MaTaiKhoan=n.MaTaiKhoan
    WHERE p.MaCa=@ca AND p.NgayLam=@today;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
