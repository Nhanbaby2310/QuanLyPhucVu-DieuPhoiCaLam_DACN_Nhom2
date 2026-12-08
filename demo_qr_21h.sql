-- Ca thu QR 21:00-21:15. Chay trong CSDL Demo ma web dang su dung.
-- Chi tao lich va phan cong cho demo_nv01/demo_nv02; gio vao/ra do tu quet.
-- Neu da qua 21:15 thi chuan bi ca ngay mai.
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
    THROW 51230,N'Chon CSDL Demo dang duoc web su dung.',1;
DECLARE @now datetime2=DATEADD(hour,7,SYSUTCDATETIME());
DECLARE @date date=CAST(@now AS date);
IF CAST(@now AS time)>='21:15' SET @date=DATEADD(day,1,@date);
DECLARE @code varchar(20)='QR21'+CONVERT(char(8),@date,112);
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @lock int;
    EXEC @lock=sys.sp_getapplock @Resource=N'DACN_Scheduling_Write',
        @LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=10000;
    IF @lock<0 THROW 51231,N'Lich dang duoc cap nhat. Thu lai sau.',1;
    DECLARE @creator int=(SELECT TOP(1) MaTaiKhoan FROM dbo.TaiKhoan
        WHERE TenDangNhap='demo_admin' AND TrangThai=N'Hoạt động');
    IF @creator IS NULL OR (SELECT COUNT(*) FROM dbo.NhanVien n
        JOIN dbo.TaiKhoan t ON t.MaTaiKhoan=n.MaTaiKhoan
        WHERE t.TenDangNhap IN('demo_nv01','demo_nv02')
            AND t.TrangThai=N'Hoạt động' AND n.TrangThai=N'Đang làm')<>2
        THROW 51232,N'Can tai khoan demo_admin va hai nhan vien demo dang hoat dong.',1;

    -- Chi huy ca demo cu do script truoc tao va chua phat sinh cham cong.
    UPDATE p SET TrangThai=N'Đã hủy',
        GhiChu=LEFT(COALESCE(p.GhiChu,N'')+N' Chuyển sang ca thử QR 21:00–21:15.',255)
    FROM dbo.PhanCongCa p
    JOIN dbo.CaLam c ON c.MaCa=p.MaCa
    JOIN dbo.NhanVien n ON n.MaNhanVien=p.MaNhanVien
    JOIN dbo.TaiKhoan t ON t.MaTaiKhoan=n.MaTaiKhoan
    WHERE p.NgayLam=@date AND c.MaCaCode='QR'+CONVERT(char(8),@date,112)
        AND t.TenDangNhap IN('demo_nv01','demo_nv02')
        AND p.TrangThai=N'Đã phân công' AND p.GhiChu LIKE N'DEMO QR:%'
        AND NOT EXISTS(SELECT 1 FROM dbo.ChamCongCa cc WHERE cc.MaPhanCong=p.MaPhanCong)
        AND NOT EXISTS(SELECT 1 FROM dbo.NhatKyChamCong k WHERE k.MaPhanCong=p.MaPhanCong);

    IF EXISTS(SELECT 1 FROM dbo.PhanCongCa p
        JOIN dbo.NhanVien n ON n.MaNhanVien=p.MaNhanVien
        JOIN dbo.TaiKhoan t ON t.MaTaiKhoan=n.MaTaiKhoan
        JOIN dbo.CaLam c ON c.MaCa=p.MaCa
        WHERE p.NgayLam=@date AND t.TenDangNhap IN('demo_nv01','demo_nv02')
            AND p.TrangThai NOT IN(N'Đã hủy',N'Nghỉ') AND c.MaCaCode<>@code
            AND c.GioBatDau<'21:15' AND c.GioKetThuc>'21:00')
        THROW 51233,N'Nhan vien demo da co ca chong gio. Khong sua ca co cham cong.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.CaLam WHERE MaCaCode=@code)
        INSERT INTO dbo.CaLam(MaCaCode,TenCa,LoaiCa,GioBatDau,GioKetThuc,
            SoLuongNhanVienToiThieu,SoLuongNhanVienToiDa,TrangThai,GhiChu)
        VALUES(@code,N'Ca thử QR 21h '+CONVERT(nvarchar(10),@date,103),N'Chuẩn',
            '21:00','21:15',1,10,N'Hoạt động',
            N'Ca demo: có vào/ra và làm đến 21:15 thì tính 1 ca, đi trễ ghi riêng; không làm bù.');
    DECLARE @ca int=(SELECT MaCa FROM dbo.CaLam WHERE MaCaCode=@code);
    INSERT INTO dbo.PhanCongCa(MaNhanVien,MaCa,NgayLam,TrangThai,GhiChu,NgayTao,NguoiTao)
        SELECT n.MaNhanVien,@ca,@date,N'Đã phân công',
            N'DEMO QR 21h: tự quét vào/ra, không điền sẵn giờ chấm công.',@now,@creator
        FROM dbo.NhanVien n JOIN dbo.TaiKhoan t ON t.MaTaiKhoan=n.MaTaiKhoan
        WHERE t.TenDangNhap IN('demo_nv01','demo_nv02')
            AND NOT EXISTS(SELECT 1 FROM dbo.PhanCongCa p WHERE p.MaNhanVien=n.MaNhanVien
                AND p.MaCa=@ca AND p.NgayLam=@date);
    COMMIT;
    SELECT DB_NAME() AS DatabaseSuDung,p.MaPhanCong,n.HoTen,t.TenDangNhap,p.NgayLam,
        c.GioBatDau,c.GioKetThuc,p.TrangThai,cc.GioVao,cc.GioRa
    FROM dbo.PhanCongCa p JOIN dbo.CaLam c ON c.MaCa=p.MaCa
        JOIN dbo.NhanVien n ON n.MaNhanVien=p.MaNhanVien JOIN dbo.TaiKhoan t ON t.MaTaiKhoan=n.MaTaiKhoan
        LEFT JOIN dbo.ChamCongCa cc ON cc.MaPhanCong=p.MaPhanCong
    WHERE p.MaCa=@ca AND p.NgayLam=@date;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
