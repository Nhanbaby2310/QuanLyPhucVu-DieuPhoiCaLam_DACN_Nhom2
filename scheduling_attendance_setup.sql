-- SSMS: sao lưu, chọn đúng database đang dùng (DACN_Nhom2 hoặc bản Demo), rồi chạy.
-- Chạy SAU Nhom2_DACN.sql và TRƯỚC attendance_punctuality_upgrade.sql.
-- Chạy lại được nhiều lần. Không xóa hay sửa dữ liệu; lỗi giữa chừng thì hoàn tác toàn bộ.
--
-- Bổ sung phần code đang dùng mà các script khác chưa tạo:
--   1. DangKyCa: cột KetQuaXuLy, TuDongDuyet và trạng thái "Đã hủy".
--   2. Chỉ mục duy nhất có điều kiện: ca đã hủy/nghỉ/từ chối không chặn đăng ký lại.
--   3. Bảng ChamCongCa, NhatKyChamCong.
--   4. Hai trigger trên PhanCongCa (chồng giờ, vượt số lượng tối đa).
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

IF OBJECT_ID(N'dbo.TaiKhoan',N'U') IS NULL OR OBJECT_ID(N'dbo.CaLam',N'U') IS NULL
    OR OBJECT_ID(N'dbo.DangKyCa',N'U') IS NULL OR OBJECT_ID(N'dbo.PhanCongCa',N'U') IS NULL
    THROW 51100,N'Cần chọn database đã chạy Nhom2_DACN.sql.',1;

BEGIN TRY
    BEGIN TRANSACTION;

    ---------------------------------------------------------------- 1. DangKyCa
    IF COL_LENGTH(N'dbo.DangKyCa',N'KetQuaXuLy') IS NULL
        ALTER TABLE dbo.DangKyCa ADD KetQuaXuLy nvarchar(255) NULL;
    IF COL_LENGTH(N'dbo.DangKyCa',N'TuDongDuyet') IS NULL
        ALTER TABLE dbo.DangKyCa ADD TuDongDuyet bit NOT NULL
            CONSTRAINT DF_DangKyCa_TuDongDuyet DEFAULT(0);

    -- Ràng buộc cũ thiếu "Đã hủy" nên hủy phân công của đăng ký đã duyệt sẽ lỗi.
    IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE name=N'CK_DangKyCa_TrangThai'
        AND parent_object_id=OBJECT_ID(N'dbo.DangKyCa') AND definition NOT LIKE N'%Đã hủy%')
        ALTER TABLE dbo.DangKyCa DROP CONSTRAINT CK_DangKyCa_TrangThai;
    IF OBJECT_ID(N'dbo.CK_DangKyCa_TrangThai',N'C') IS NULL
        ALTER TABLE dbo.DangKyCa WITH CHECK ADD CONSTRAINT CK_DangKyCa_TrangThai
            CHECK(TrangThai IN (N'Chờ duyệt',N'Đã duyệt',N'Từ chối',N'Đã hủy'));

    ---------------------------------------------------------------- 2. Chỉ mục có điều kiện
    IF EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.DangKyCa')
        AND name=N'UX_DangKyCa_NhanVien_Ca_Ngay' AND has_filter=0)
        DROP INDEX UX_DangKyCa_NhanVien_Ca_Ngay ON dbo.DangKyCa;
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.DangKyCa')
        AND name=N'UX_DangKyCa_NhanVien_Ca_Ngay')
        CREATE UNIQUE INDEX UX_DangKyCa_NhanVien_Ca_Ngay ON dbo.DangKyCa(MaNhanVien,MaCa,NgayLam)
            WHERE TrangThai<>N'Từ chối' AND TrangThai<>N'Đã hủy';

    IF EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.PhanCongCa')
        AND name=N'UX_PhanCongCa_NhanVien_Ca_Ngay' AND has_filter=0)
        DROP INDEX UX_PhanCongCa_NhanVien_Ca_Ngay ON dbo.PhanCongCa;
    IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.PhanCongCa')
        AND name=N'UX_PhanCongCa_NhanVien_Ca_Ngay')
        CREATE UNIQUE INDEX UX_PhanCongCa_NhanVien_Ca_Ngay ON dbo.PhanCongCa(MaNhanVien,MaCa,NgayLam)
            WHERE TrangThai<>N'Đã hủy' AND TrangThai<>N'Nghỉ';

    ---------------------------------------------------------------- 3. Chấm công
    -- Các cột chuyên cần (đi trễ, miễn vi phạm) do attendance_punctuality_upgrade.sql thêm.
    IF OBJECT_ID(N'dbo.ChamCongCa',N'U') IS NULL
        CREATE TABLE dbo.ChamCongCa(
            MaPhanCong int NOT NULL CONSTRAINT PK_ChamCongCa PRIMARY KEY,
            GioVao datetime2 NULL,
            GioRa datetime2 NULL,
            GiayDuocGhiNhan int NOT NULL CONSTRAINT DF_ChamCongCa_Giay DEFAULT(0),
            DaChot bit NOT NULL CONSTRAINT DF_ChamCongCa_DaChot DEFAULT(0),
            DuCa bit NOT NULL CONSTRAINT DF_ChamCongCa_DuCa DEFAULT(0),
            KetQua nvarchar(60) NOT NULL CONSTRAINT DF_ChamCongCa_KetQua DEFAULT(N'Chưa vào ca'),
            CapNhatLuc datetime2 NOT NULL,
            CONSTRAINT FK_ChamCongCa_PhanCongCa FOREIGN KEY(MaPhanCong) REFERENCES dbo.PhanCongCa(MaPhanCong),
            CONSTRAINT CK_ChamCongCa_VaoRa CHECK(GioRa IS NULL OR (GioVao IS NOT NULL AND GioRa>GioVao)),
            CONSTRAINT CK_ChamCongCa_Giay CHECK(GiayDuocGhiNhan>=0),
            CONSTRAINT CK_ChamCongCa_DuCa CHECK(DuCa=0 OR DaChot=1)
        );

    IF OBJECT_ID(N'dbo.NhatKyChamCong',N'U') IS NULL
        CREATE TABLE dbo.NhatKyChamCong(
            MaNhatKy int IDENTITY(1,1) NOT NULL CONSTRAINT PK_NhatKyChamCong PRIMARY KEY,
            MaPhanCong int NOT NULL,
            MaTaiKhoan int NOT NULL,
            Loai nvarchar(10) NOT NULL,
            ThoiDiem datetime2 NOT NULL,
            CONSTRAINT FK_NhatKyChamCong_ChamCongCa FOREIGN KEY(MaPhanCong) REFERENCES dbo.ChamCongCa(MaPhanCong),
            CONSTRAINT FK_NhatKyChamCong_TaiKhoan FOREIGN KEY(MaTaiKhoan) REFERENCES dbo.TaiKhoan(MaTaiKhoan),
            CONSTRAINT CK_NhatKyChamCong_Loai CHECK(Loai IN (N'Vào',N'Ra')),
            -- Mỗi phân công có tối đa một lượt Vào và một lượt Ra.
            CONSTRAINT UX_NhatKyChamCong_PhanCong_Loai UNIQUE(MaPhanCong,Loai)
        );

    -- Bảng đã có sẵn từ trước: không tự sửa, chỉ dừng nếu lệch với code.
    IF EXISTS(SELECT 1 FROM (VALUES
            (N'dbo.ChamCongCa',N'MaPhanCong'),(N'dbo.ChamCongCa',N'GioVao'),(N'dbo.ChamCongCa',N'GioRa'),
            (N'dbo.ChamCongCa',N'GiayDuocGhiNhan'),(N'dbo.ChamCongCa',N'DaChot'),(N'dbo.ChamCongCa',N'DuCa'),
            (N'dbo.ChamCongCa',N'KetQua'),(N'dbo.ChamCongCa',N'CapNhatLuc'),
            (N'dbo.NhatKyChamCong',N'MaNhatKy'),(N'dbo.NhatKyChamCong',N'MaPhanCong'),
            (N'dbo.NhatKyChamCong',N'MaTaiKhoan'),(N'dbo.NhatKyChamCong',N'Loai'),
            (N'dbo.NhatKyChamCong',N'ThoiDiem')) x(Bang,Cot) WHERE COL_LENGTH(x.Bang,x.Cot) IS NULL)
        THROW 51101,N'Bảng ChamCongCa hoặc NhatKyChamCong có sẵn đang thiếu cột so với code.',1;

    ---------------------------------------------------------------- 4. Trigger
    -- Hàng rào cuối ở CSDL; ứng dụng đã kiểm tra trước trong giao dịch có khóa.
    -- Chỉ xét dòng mới có hiệu lực hoặc đổi nhân viên/ca/ngày, nên chốt công
    -- (đổi sang "Hoàn thành") không bị dữ liệu lịch sử cũ chặn.
    -- READCOMMITTEDLOCK: hai phiên ghi cùng lúc không bỏ sót dòng chưa commit của nhau.
    -- Trigger đã có thì giữ nguyên, không ghi đè.
    IF OBJECT_ID(N'dbo.TRG_PhanCongCa_KiemTraChongGio',N'TR') IS NULL
        EXEC(N'CREATE TRIGGER dbo.TRG_PhanCongCa_KiemTraChongGio ON dbo.PhanCongCa
AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    -- Ca chỉ nằm trong một ngày (CK_CaLam_Gio). Khoảng nửa mở: 08-12 và 12-16 không chồng.
    IF EXISTS(
        SELECT 1 FROM inserted i
        JOIN dbo.CaLam a ON a.MaCa=i.MaCa
        JOIN dbo.PhanCongCa p WITH(READCOMMITTEDLOCK)
            ON p.MaNhanVien=i.MaNhanVien AND p.NgayLam=i.NgayLam AND p.MaPhanCong<>i.MaPhanCong
        JOIN dbo.CaLam b ON b.MaCa=p.MaCa
        WHERE i.TrangThai NOT IN (N''Đã hủy'',N''Nghỉ'') AND p.TrangThai NOT IN (N''Đã hủy'',N''Nghỉ'')
            AND a.GioBatDau<b.GioKetThuc AND b.GioBatDau<a.GioKetThuc
            AND NOT EXISTS(SELECT 1 FROM deleted d WHERE d.MaPhanCong=i.MaPhanCong
                AND d.MaNhanVien=i.MaNhanVien AND d.MaCa=i.MaCa AND d.NgayLam=i.NgayLam
                AND d.TrangThai NOT IN (N''Đã hủy'',N''Nghỉ'')))
        THROW 51110,N''Nhân viên đã có ca khác chồng giờ trong ngày này.'',1;
END');

    IF OBJECT_ID(N'dbo.TRG_PhanCongCa_KiemTraSoLuongToiDa',N'TR') IS NULL
        EXEC(N'CREATE TRIGGER dbo.TRG_PhanCongCa_KiemTraSoLuongToiDa ON dbo.PhanCongCa
AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS(
        SELECT 1 FROM (
            SELECT DISTINCT i.MaCa,i.NgayLam FROM inserted i
            WHERE i.TrangThai NOT IN (N''Đã hủy'',N''Nghỉ'')
                AND NOT EXISTS(SELECT 1 FROM deleted d WHERE d.MaPhanCong=i.MaPhanCong
                    AND d.MaCa=i.MaCa AND d.NgayLam=i.NgayLam
                    AND d.TrangThai NOT IN (N''Đã hủy'',N''Nghỉ''))
        ) x
        JOIN dbo.CaLam c ON c.MaCa=x.MaCa
        WHERE (SELECT COUNT(*) FROM dbo.PhanCongCa p WITH(READCOMMITTEDLOCK)
            WHERE p.MaCa=x.MaCa AND p.NgayLam=x.NgayLam
                AND p.TrangThai NOT IN (N''Đã hủy'',N''Nghỉ''))>c.SoLuongNhanVienToiDa)
        THROW 51111,N''Ca làm đã đủ số lượng nhân viên tối đa.'',1;
END');

    COMMIT;
    SELECT DB_NAME() AS DatabaseDaNangCap,
        N'Đã bổ sung đăng ký ca, chấm công và trigger. Dữ liệu được giữ nguyên.' AS KetQua;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
