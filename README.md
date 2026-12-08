# Website Quản Lý Phục Vụ và Điều Phối Ca Làm cho Nhà Hàng

Dự án **Đồ án Chuyên ngành Hệ thống Thông tin (Nhóm 2)** xây dựng ứng dụng web quản lý vận hành nhà hàng trên nền tảng **ASP.NET Core MVC (.NET 8.0)**, tích hợp đồng bộ bốn trụ cột nghiệp vụ: quản lý nhân sự & phân quyền, điều phối ca làm tự động, chấm công bằng mã QR động có đối soát tự động, và phục vụ bàn ăn – gọi món – bếp.

> Repository: `https://github.com/Nhanbaby2310/QuanLyPhucVu-DieuPhoiCaLam_DACN_Nhom2.git`

---

## Mục lục

- [Tổng quan & Công nghệ sử dụng](#tổng-quan--công-nghệ-sử-dụng)
- [Vai trò & Phân quyền](#vai-trò--phân-quyền)
- [Các phân hệ chức năng chính](#các-phân-hệ-chức-năng-chính)
- [Cấu trúc thư mục & Kiến trúc mã nguồn](#cấu-trúc-thư-mục--kiến-trúc-mã-nguồn)
- [Cơ sở dữ liệu (16 bảng)](#cơ-sở-dữ-liệu-16-bảng)
- [Cấu hình hệ thống (`appsettings.json`)](#cấu-hình-hệ-thống-appsettingsjson)
- [Hướng dẫn cài đặt và chạy dự án](#hướng-dẫn-cài-đặt-và-chạy-dự-án)
- [Kiểm thử tự động](#kiểm-thử-tự-động)
- [Phạm vi hiện tại](#phạm-vi-hiện-tại)

---

## Tổng quan & Công nghệ sử dụng

| Thành phần | Công nghệ / Thư viện | Mục đích |
|---|---|---|
| Nền tảng & Ngôn ngữ | `.NET 8.0`, `ASP.NET Core MVC`, `C#` | Xây dựng ứng dụng web theo mô hình MVC và kiến trúc tách Service |
| Truy cập dữ liệu | `Entity Framework Core 8.0.13` (`SqlServer`, `Sqlite`) | Ánh xạ 16 thực thể qua `ApplicationDbContext` |
| Cơ sở dữ liệu | Microsoft SQL Server (`DACN_Nhom2`) & SQLite | Lưu trữ chính thức trên SQL Server; hỗ trợ SQLite cho demo và kiểm thử |
| Xác thực & Bảo mật | Cookie Authentication, `PBKDF2` (`PasswordHelper`), `ASP.NET Core DataProtection` | Đăng nhập, phân quyền theo vai trò, băm mật khẩu, ký & giới hạn thời hạn token QR |
| Sinh mã QR | `QRCoder 1.9.0` | Tạo mã QR chấm công PNG Base64 hiển thị trực tiếp tại quầy |
| Tác vụ nền | `IHostedService` (`AttendanceWorker`) | Đối soát và chốt kết quả chấm công ca định kỳ |
| Giao diện | Razor Views, Bootstrap 5, jQuery, FullCalendar, Chart.js | Giao diện đáp ứng, lịch phân công trực quan, biểu đồ thống kê |

---

## Vai trò & Phân quyền

Hệ thống phân tách 4 vai trò người dùng trong bảng `VaiTro`:

| Vai trò | Phạm vi quyền hạn chính |
|---|---|
| **Admin** | Toàn quyền hệ thống: quản lý tài khoản & vai trò; quản lý nhân viên, ca làm, đăng ký ca, phân công ca; tạo QR & xem toàn bộ chấm công; quản lý bàn ăn, thực đơn; hỗ trợ phục vụ bàn & xử lý bếp; xem thống kê tổng hợp. |
| **Quản lý** | Điều phối nhân sự & vận hành: quản lý nhân viên, ca làm, duyệt/từ chối đăng ký ca, xét lại danh sách chờ, phân công ca, xem lịch Calendar; tạo QR & xem toàn bộ chấm công; quản lý bàn ăn, thực đơn; hỗ trợ phục vụ bàn & xử lý bếp; xem thống kê tổng hợp *(không có quyền quản lý tài khoản)*. |
| **Nhân viên** | Đăng nhập/đăng xuất; xem Dashboard cá nhân; đăng ký, sửa/hủy đăng ký ca hợp lệ; quét QR vào/ra ca & xem chấm công của mình; mở bàn, gọi món, xác nhận đã phục vụ, đóng bàn & đánh dấu đã dọn xong; xem thống kê cá nhân. |
| **Bếp** | Đăng nhập/đăng xuất; xem màn hình `Món cần làm`, chuyển trạng thái chế biến (`Đang làm`, `Sẵn sàng`, `Không thể làm` kèm lý do); cập nhật tình trạng thực đơn (`Còn bán` ↔ `Tạm hết`); quét QR vào/ra ca & xem chấm công của mình *(khi tài khoản gắn hồ sơ nhân viên đang làm việc)*. |

---

## Các phân hệ chức năng chính

### 1. Tài khoản, Phân quyền & Nhân sự
- **Controllers:** `AccountController`, `TaiKhoanController`, `NhanVienController`, `HomeController`.
- Đăng nhập/đăng xuất bằng Cookie Authentication, mật khẩu băm PBKDF2 (`Helpers/PasswordHelper.cs`), ghi nhận `LanDangNhapCuoi`.
- Quản lý hồ sơ nhân viên (định mức số ca/giờ tối thiểu trong tuần, trạng thái làm việc) với liên kết `1 - 0..1` tới tài khoản.
- Dashboard tách biệt theo vai trò (`Index` cho Admin/Quản lý, `IndexNhanVien` cho Nhân viên, xử lý riêng trường hợp tài khoản chưa liên kết nhân viên).

### 2. Điều phối ca làm & Danh sách chờ
- **Controllers:** `CaLamController`, `DangKyCaController`, `PhanCongCaController`.
- **Services (`Services/Scheduling/`):** `ShiftApprovalEvaluator`, `ShiftSchedulingService`, `ShiftTimeCalculator`, `SchedulingWriteFilter`.
- Kiểm tra toàn bộ điều kiện khi đăng ký/phân công ca: trạng thái hoạt động của nhân viên & ca làm, hạn đăng ký trước giờ vào tối thiểu (`RegistrationLeadMinutes = 30`), trùng ca, chồng giờ, khoảng nghỉ tối thiểu (`MinimumRestHours`), tổng giờ tối đa/ngày (`MaxHoursPerDay = 8`) và tối đa/tuần (`MaxHoursPerWeek = 40`).
- **Danh sách chờ tự động:** Đăng ký hợp lệ nhưng ca đã đạt `SoLuongNhanVienToiDa` được giữ ở hàng chờ; khi có phân công bị hủy hoặc thay đổi, hệ thống tự động xét duyệt người kế tiếp theo thứ tự thời gian đăng ký.
- **Kiểm soát đồng thời:** `SchedulingWriteFilter` bọc các yêu cầu POST của `DangKyCa`, `PhanCongCa`, `CaLam`, `NhanVien` trong transaction với khóa độc quyền `sys.sp_getapplock ('DACN_Scheduling_Write')`.
- Hỗ trợ hiển thị lịch làm việc trực quan theo tuần/tháng bằng FullCalendar (`PhanCongCa/Calendar`).

### 3. Chấm công QR động & Đối soát tự động
- **Controller:** `ChamCongController`.
- **Services (`Services/Attendance/`):** `AttendanceQrService`, `AttendanceService`, `AttendanceCalculator`, `AttendanceWorker`.
- Admin/Quản lý mở màn hình QR tại quầy (`ManHinhQr`), sinh mã QR `Vào` hoặc `Ra` chứa token ký số qua `ASP.NET Core DataProtection` (khóa lưu tại `App_Data/keys`), có thời hạn ngắn (`QrLifetimeSeconds = 90` giây).
- Nhân viên/Bếp mở `QuetQr`, bấm **Bật camera quét QR**. Camera đọc trực tiếp bằng jsQR; nhận mã sẽ tự POST tới `QuetTrucTiep`, không chụp/chọn ảnh. Một ca phù hợp được ghi ngay; nhiều ca phù hợp phải chọn đúng ca. GET đường dẫn QR vẫn chỉ hiển thị trang xác nhận, không tự ghi dữ liệu.
- Mỗi QR lưu tại `MaQrChamCong`, chỉ dùng thành công một lần trên toàn hệ thống. Giờ quét, nhật ký và việc sử dụng QR lưu trong cùng transaction; lưu lỗi thì rollback. Màn hình quầy kiểm tra mỗi giây để tự đổi mã sau khi dùng. Thay mã/đổi loại sẽ thu hồi mã trước đó của cùng người tạo.
- Cửa sổ cho phép: vào sớm tối đa `30` phút, ra muộn tối đa `120` phút; một ca có một lượt vào và một lượt ra, không bắt đầu lại ca đã đóng và không cộng nối các ca.
- Tính công theo ca: có lượt vào hợp lệ trước giờ kết thúc và ra đúng/sau giờ kết thúc thì được 1 ca, cộng đủ số giờ theo lịch. Ví dụ 07:20–11:00 cho lịch 07:00–11:00 vẫn tính 1 ca/4 giờ công, ghi đi trễ riêng; không yêu cầu ở lại làm bù. Ra muộn không tự cộng thêm ca hoặc giờ công. Ra sớm được lưu để quản lý kiểm tra, chưa tự tính ca hoàn thành. Giao diện chỉ hiển thị giờ quét, kết quả ca và chuyên cần, không đếm thời gian làm thực tế.
- Trễ không quá `10` phút không ghi vi phạm. Quản lý được miễn/thu hồi miễn vi phạm kèm lý do và lịch sử `DieuChinhChuyenCan`; giữ nguyên giờ quét và không bù giờ thiếu.
- `AttendanceWorker` đối soát mỗi `30` giây; thiếu lượt quét là dữ liệu cần kiểm tra, không tự suy thành đã làm đủ ca. Dashboard và thống kê tải lại mỗi `15` giây khi trang đang rảnh, giữ bộ lọc hiện tại.
- Chặn sửa/hủy/xóa phân công đã phát sinh chấm công và vô hiệu hóa endpoint chốt hoàn thành thủ công cũ.

### 4. Quản lý bàn ăn, Thực đơn, Gọi món & Bếp
- **Controllers:** `BanAnController`, `MonAnController`, `GoiMonController`, `BepController`.
- Xem thêm mô tả nghiệp vụ bàn ăn chi tiết tại [DINING_README.md](./DINING_README.md).
- **Vòng đời bàn ăn chuẩn BCNF:** `BanAns` chỉ lưu `NgungSuDung`; trạng thái bàn (`Trống`, `Đang phục vụ`, `Cần dọn`, `Ngưng sử dụng`) được suy diễn từ lượt phục vụ `LuotPhucVus` mới nhất (`GioMo`, `GioDong`, `GioDonXong`).
- **Gọi món theo danh sách:** Nhân viên mở bàn (`MoBan`), thêm/sửa/xóa các món trong danh sách tạm rồi gửi bếp một lượt (`GuiMon`). Mỗi lần gửi tạo một phiếu có nhiều dòng món; được gọi thêm phiếu trong cùng lượt phục vụ. Gửi lại cùng `MaYeuCauGui` không tạo trùng. Transaction kiểm tra lại toàn bộ món, giá hiện tại và đúng lượt khách; có món vừa hết thì từ chối toàn bộ danh sách để nhân viên sửa.
- **Điều phối bếp & Lưu vết:** Bếp xem `Món cần làm` theo thứ tự thời gian gọi, chuyển `Mới nhận → Đang làm → Sẵn sàng` hoặc `Không thể làm` (bắt buộc nhập lý do). Toàn bộ lần chuyển trạng thái đều lưu lịch sử vào `LichSuMons`. Trang bàn và bếp tự làm mới sau 15 giây khi người dùng không nhập liệu.
- Chặn đóng bàn (`DongBan`) nếu vẫn còn món đang ở trạng thái `Mới nhận`, `Đang làm` hoặc `Sẵn sàng`; sau khi đóng bàn chuyển sang `Cần dọn` và quay về `Trống` khi xác nhận `DaDon`.

### 5. Thống kê tổng hợp & Cá nhân
- **Controller:** `ThongKeController` (`TongHop` cho Admin/Quản lý, `CaNhan` cho Nhân viên).
- Tính số ca đạt chuẩn (`AttendanceCalculator.IsFullShift`) và tổng giờ được ghi nhận (`AttendanceCalculator.RecognizedHours`) thống nhất với Dashboard, đồng thời giữ tương thích với dữ liệu `Hoàn thành` lịch sử.

---

## Cấu trúc thư mục & Kiến trúc mã nguồn

```text
QuanLyPhucVu-DieuPhoiCaLam_DACN_Nhom2/
├── DACS_Nhom19.sln                     # Solution chính
├── Nhom19_DACS.sql                     # Script CSDL nền tảng quản lý ca làm (ĐACS)
├── dining_setup.sql                    # Script bổ sung 6 bảng phục vụ bàn/bếp & vai trò Bếp
├── normalize_to_bcnf.sql               # Script chuyển đổi lược đồ cũ sang chuẩn BCNF
├── DINING_README.md                    # Ghi chú cài đặt & chuẩn hóa module bàn ăn
├── DACS_Nhom19/                        # Dự án web ASP.NET Core MVC (.NET 8.0)
│   ├── Program.cs                      # Cấu hình DI, Options Validation, DB (SQL Server / SQLite Demo), HostedService
│   ├── appsettings.json                # Chuỗi kết nối, cấu hình ShiftApproval & Attendance
│   ├── Controllers/                    # 13 Controllers (Account, Home, TaiKhoan, NhanVien, CaLam, DangKyCa, PhanCongCa, ChamCong, ThongKe, BanAn, MonAn, GoiMon, Bep)
│   ├── Data/
│   │   ├── ApplicationDbContext.cs
│   │   ├── ApplicationDbContext.Attendance.cs
│   │   └── DiningDemoSeeder.cs         # Khởi tạo dữ liệu mẫu khi chạy chế độ DiningDemo=true
│   ├── Helpers/
│   │   └── PasswordHelper.cs           # Băm và xác thực mật khẩu PBKDF2
│   ├── Models/                         # 16 thực thể dữ liệu + DiningClock + DangKyCa.Processing
│   ├── Options/                        # ShiftApprovalOptions, AttendanceOptions
│   ├── Services/
│   │   ├── Scheduling/                 # ShiftApprovalEvaluator, ShiftSchedulingService, ShiftTimeCalculator, SchedulingWriteFilter
│   │   └── Attendance/                 # AttendanceQrService, AttendanceService, AttendanceCalculator, AttendanceWorker
│   ├── ViewModels/                     # Các lớp ViewModel cho Login, Dashboard, Form, Attendance, ThongKe
│   └── Views/                          # Giao diện Razor Views theo từng Controller & Shared/_Layout
└── tests/
    └── AttendanceChecks/               # Dự án kiểm thử tự động các quy tắc chấm công & thống kê
        ├── AttendanceChecks.csproj
        └── Program.cs
```

---

## Cơ sở dữ liệu (16 bảng)

1. **Nhóm Quản trị & Nhân sự:** `VaiTro`, `TaiKhoan`, `NhanVien`
2. **Nhóm Điều phối ca & Chấm công:** `CaLam`, `DangKyCa`, `PhanCongCa`, `ChamCongCa`, `NhatKyChamCong`, `DieuChinhChuyenCan`, `MaQrChamCong`
3. **Nhóm Phục vụ bàn & Bếp:** `BanAns`, `MonAns`, `LuotPhucVus`, `PhieuGoiMons`, `ChiTietGoiMons`, `LichSuMons`

**Các điểm chuẩn hóa BCNF nổi bật:**
- Loại bỏ cột suy diễn `SoGio` khỏi bảng `CaLam` (tính động trong model và các SQL View `vw_LichLamChiTiet`, `vw_ThongKeCaVaGioNhanVien`).
- `BanAns` chỉ lưu `NgungSuDung`; `LuotPhucVus` chỉ lưu `GioMo`, `GioDong`, `GioDonXong` (loại bỏ cột `TrangThai` dư thừa ở cả hai bảng).
- Sử dụng Filtered Unique Index cho `Email`, `MaTaiKhoan` (`NhanVien`), `DangKyCa`, `PhanCongCa` và `LuotPhucVus(MaBan) WHERE GioDong IS NULL`.

---

## Cấu hình hệ thống (`appsettings.json`)

File cấu hình tại `DACS_Nhom19/appsettings.json` gồm các tham số chính:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=DESKTOP-OQM4Q7D\\SQLEXPRESS;Database=DACN_Nhom2;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "ShiftApproval": {
    "MaxHoursPerDay": 8,
    "MaxHoursPerWeek": 40,
    "MinimumRestHours": 0,
    "RegistrationLeadMinutes": 30
  },
  "Attendance": {
    "PublicBaseUrl": "",
    "QrLifetimeSeconds": 90,
    "CheckInEarlyMinutes": 30,
    "CheckOutLateMinutes": 120,
    "LateGraceMinutes": 10,
    "ReconcileIntervalSeconds": 30
  }
}
```

- `ShiftApproval`: Giới hạn giờ làm tối đa mỗi ngày (`8h`), mỗi tuần (`40h`), số giờ nghỉ tối thiểu giữa 2 ca (`0h`) và thời hạn đăng ký trước giờ vào ca (`30` phút).
- `Attendance`:
  - `PublicBaseUrl`: Địa chỉ gốc công khai (ví dụ `https://domain-cua-ban/`) để nhúng vào link QR khi chạy qua mạng LAN/Internet; để trống sẽ tự lấy theo `Request.Scheme://Request.Host`.
  - `QrLifetimeSeconds`: Thời gian hiệu lực của mã QR (`30–300` giây, mặc định `90`).
  - `CheckInEarlyMinutes` / `CheckOutLateMinutes`: Cho phép quét vào sớm (`30` phút) và quét ra muộn (`120` phút).
  - `LateGraceMinutes`: Dung sai đi trễ (`10` phút, quá ngưỡng mới vi phạm).
  - `ReconcileIntervalSeconds`: Chu kỳ chạy nền của `AttendanceWorker` (`30` giây).

---

## Hướng dẫn cài đặt và chạy dự án

### Yêu cầu môi trường
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Microsoft SQL Server (nếu chạy với CSDL thật) hoặc chạy trực tiếp chế độ Demo SQLite tích hợp sẵn.

### Cách 1: Chạy nhanh chế độ Demo (không cần SQL Server)

Khi bật biến môi trường `DiningDemo=true`, ứng dụng tự động tạo CSDL SQLite tại `DACS_Nhom19/App_Data/dining-demo.db` và seed sẵn dữ liệu mẫu (4 vai trò, tài khoản demo, 4 bàn ăn, 5 món ăn):

```powershell
$env:DiningDemo = 'true'
dotnet run --project DACS_Nhom19/DACS_Nhom19.csproj --launch-profile http
```

- Địa chỉ truy cập: `http://localhost:5156`
- Tài khoản quản trị mẫu: **`demo_admin`** / **`Demo123!`**

### Cách 2: Chạy chính thức với SQL Server (`DACN_Nhom2`)

1. **Khởi tạo cơ sở dữ liệu:**
   - Tạo CSDL `DACN_Nhom2` và chạy các bảng nền tảng từ `Nhom19_DACS.sql` (chú ý chỉnh tên database/đường dẫn file dữ liệu trong script cho phù hợp máy của bạn nếu cần).
   - Chạy `dining_setup.sql` **một lần** để tạo 6 bảng phục vụ bàn – bếp và thêm vai trò `Bếp`.
   - *(Chỉ áp dụng nếu nâng cấp từ schema bàn ăn phiên bản cũ chưa chuẩn hóa)*: Sao lưu CSDL rồi chạy `normalize_to_bcnf.sql`.
   - Với CSDL đã có đầy đủ các bảng cũ, chọn đúng database trong SSMS rồi chạy `attendance_punctuality_upgrade.sql`, `dining_batch_upgrade.sql`, `attendance_qr_upgrade.sql`. Các script này có thể chạy lại, không reset dữ liệu.
2. **Cập nhật chuỗi kết nối:**
   - Mở `DACS_Nhom19/appsettings.json` và sửa `ConnectionStrings:DefaultConnection` trỏ tới instance SQL Server của bạn.
3. **Khởi chạy ứng dụng:**

```powershell
dotnet restore DACS_Nhom19.sln
dotnet build DACS_Nhom19.sln
dotnet run --project DACS_Nhom19/DACS_Nhom19.csproj --launch-profile http
```

- Địa chỉ truy cập mặc định: `http://localhost:5156` (hoặc `https://localhost:7150` với `--launch-profile https`).

### Cách 3: Demo camera điện thoại qua HTTPS miễn phí

1. Chạy `BatDemoHTTPS.cmd` tại thư mục solution. Cần .NET 8, Internet và SQL Server cấu hình trong `appsettings.json` hoặc biến `ConnectionStrings__DefaultConnection`.
2. Script publish sang `.demo-https/site` riêng để không khóa DLL của Visual Studio, nâng cấp schema theo ba script trên, tải cloudflared từ bản phát hành chính thức và kiểm tra SHA256.
3. Mở địa chỉ HTTPS được in ra trên cả hai thiết bị. Máy tính: `/ChamCong/ManHinhQr`; điện thoại Safari/Chrome: `/ChamCong/QuetQr`. Dùng địa chỉ HTTPS này để camera được trình duyệt cho phép. HTTP IP LAN chỉ đủ mở trang web, không đủ cho camera trực tiếp trên điện thoại.
4. Quản lý chọn **Vào ca** tại quầy. Nhân viên đăng nhập, bấm **Bật camera quét QR**, cho phép camera rồi đưa mã vào khung. Không bấm chụp ảnh; khi nhận mã hợp lệ hệ thống tự ghi công và hiện biên nhận sau khi lưu thành công. Khi kết thúc, quản lý chọn **Ra ca** rồi nhân viên quét lại mã mới.
5. Chạy `DungDemoHTTPS.cmd` để dừng đúng web và tunnel của phiên demo. Không dừng các tiến trình Visual Studio khác. Dữ liệu vẫn lưu trong SQL Server và xem bằng SSMS.

URL tạm thay đổi khi tạo lại tunnel, cần giữ máy tính bật và có Internet. Chạy lại nút Bật khi phiên còn sống sẽ hiển thị URL hiện tại. Không commit thư mục `.demo-https` chứa bản publish, công cụ, log và khóa cục bộ. Khi có tên miền/server thật, cấu hình `Attendance:PublicBaseUrl` và reverse proxy HTTPS tương ứng; ứng dụng chỉ tin forwarded headers từ proxy loopback theo mặc định.

Trong CSDL mẫu có tài khoản `demo_admin`, `demo_nv01`, `demo_nv02` với mật khẩu mẫu `Demo123!`. Nếu cần ca thử hôm nay, chạy `demo_qr_hom_nay.sql` trong database Demo. Script thêm một ca 6 giờ cho hai nhân viên mẫu; không tạo giờ vào/ra giả và không mở lại ca đã đóng. `demo_qr_21h.sql` chuẩn bị ca 21:00–21:15. Đi trễ vẫn tính 1 ca khi làm đến hết ca; ra sớm lưu lại để quản lý kiểm tra.

Tham khảo [Cloudflare Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/): đường dẫn tạm dành cho thử nghiệm, không có cam kết thời gian hoạt động.

---

## Kiểm thử tự động

Dự án đi kèm bộ kiểm thử tự động `tests/AttendanceChecks` chạy trên SQLite in-memory độc lập, kiểm tra tính công theo ca, đi trễ và dung sai 10 phút, không yêu cầu làm bù hay tự cộng tăng ca, chống tính lặp khi đối soát lại, tính nhất quán giữa Dashboard – Thống kê, chặn hủy/xóa ca đã chấm công, chặn giả mạo trạng thái `Hoàn thành` và xác thực chữ ký QR:

```powershell
dotnet run --project tests/AttendanceChecks/AttendanceChecks.csproj
```

Kiểm tra giao diện scanner không cần cài thư viện Node:

```powershell
node tests/AttendanceScannerChecks/scanner-checks.cjs
```

Bộ kiểm tra QR bao gồm dùng một lần giữa nhiều tài khoản, lưu trạng thái sau khi tạo lại context, rollback khi lưu lỗi, thu hồi mã và hết hạn. Bộ scanner kiểm tra tự gửi khi đọc mã, chọn ca khi cần, xử lý lỗi và giải phóng camera; thử trên điện thoại thật vẫn cần thực hiện riêng.

---

## Phạm vi hiện tại

Phiên bản hiện tại tập trung vào điều phối ca làm, chấm công QR và quy trình phục vụ bàn – bếp; **chưa bao gồm** nghiệp vụ thanh toán, xuất hóa đơn tài chính và quản lý tồn kho nguyên liệu.

## Kế hoạch nâng cấp bếp và bàn giao món — chưa triển khai

Ghi nhận ngày 08/12/2026. Người dùng yêu cầu lưu kế hoạch và chỉ triển khai khi có yêu cầu tiếp tục.

- Màn hình bếp có ba tab: Cần chế biến (Mới nhận và Đang làm), Chờ phục vụ, Lịch sử. Món sẵn sàng rời hàng đợi chế biến sau khi máy chủ lưu thành công.
- Mới nhận/Đang làm ưu tiên theo thời điểm gửi bếp, có thứ tự phụ ổn định; cho phép xử lý nhiều món song song. Chờ phục vụ ưu tiên thời điểm làm xong.
- Thẻ món hiển thị bàn, mã phiếu, món, số lượng, ghi chú, giờ gửi và thời gian chờ.
- Nút Xong món – báo phục vụ chuyển sang Sẵn sàng và thông báo cho nhóm phục vụ/quản lý đang mở web. Có mục Món chờ mang ra, số lượng chờ và tùy chọn bật/tắt âm báo; không phát lại âm báo liên tục khi tải trang.
- Nhân viên mang món đến khách rồi xác nhận Đã phục vụ; đọc thông báo không tự hoàn tất. Trạng thái và lịch sử vẫn lưu trong CSDL, danh sách chờ được khôi phục khi kết nối lại. Không thể làm cũng thông báo kèm lý do.
- Dự kiến dùng SignalR để cập nhật phần thay đổi, giữ danh sách order đang nhập. Trước mắt thông báo theo nhóm phục vụ; chưa có nghiệp vụ phân nhân viên cố định phụ trách từng bàn.

