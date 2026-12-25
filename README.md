# Website Quản Lý Phục Vụ và Điều Phối Ca Làm cho Nhà Hàng

Dự án **Đồ án Chuyên ngành Hệ thống Thông tin (Nhóm 2)** xây dựng ứng dụng web quản lý vận hành nhà hàng trên nền tảng **ASP.NET Core MVC (.NET 8.0)**, tích hợp đồng bộ bốn trụ cột nghiệp vụ: quản lý nhân sự & phân quyền, điều phối ca làm tự động, chấm công bằng mã QR động dùng một lần có đối soát tự động, và phục vụ bàn ăn – gọi món – bếp.

> Repository: `https://github.com/Nhanbaby2310/QuanLyPhucVu-DieuPhoiCaLam_DACN_Nhom2.git`

---

## Mục lục

- [Tổng quan & Công nghệ sử dụng](#tổng-quan--công-nghệ-sử-dụng)
- [Vai trò & Phân quyền](#vai-trò--phân-quyền)
- [Các phân hệ chức năng chính](#các-phân-hệ-chức-năng-chính)
- [Cấu trúc thư mục & Kiến trúc mã nguồn](#cấu-trúc-thư-mục--kiến-trúc-mã-nguồn)
- [Cơ sở dữ liệu (16 bảng) & Sơ đồ quan hệ](#cơ-sở-dữ-liệu-16-bảng--sơ-đồ-quan-hệ)
- [Cấu hình hệ thống (`appsettings.json` & `appsettings.Development.json`)](#cấu-hình-hệ-thống-appsettingsjson--appsettingsdevelopmentjson)
- [Hướng dẫn cài đặt và chạy dự án](#hướng-dẫn-cài-đặt-và-chạy-dự-án)
- [Kiểm thử tự động](#kiểm-thử-tự-động)
- [Phạm vi hiện tại](#phạm-vi-hiện-tại)
- [Điều chỉnh hiển thị bếp — ngày 09/12/2026](#điều-chỉnh-hiển-thị-bếp--ngày-09122026)

---

## Tổng quan & Công nghệ sử dụng

| Thành phần | Công nghệ / Thư viện | Mục đích |
|---|---|---|
| Nền tảng & Ngôn ngữ | `.NET 8.0`, `ASP.NET Core MVC`, `C#` | Xây dựng ứng dụng web theo mô hình MVC và kiến trúc tách Service |
| Truy cập dữ liệu | `Entity Framework Core 8.0.13` (`SqlServer`, `Sqlite`) | Ánh xạ 16 thực thể qua `ApplicationDbContext` |
| Cơ sở dữ liệu | Microsoft SQL Server (`DACN_Nhom2` / `DACN_Nhom2_Demo7Ngay`) & SQLite | Lưu trữ chính thức trên SQL Server; hỗ trợ SQLite cho demo và kiểm thử |
| Xác thực & Bảo mật | Cookie Authentication, `PBKDF2` (`PasswordHelper`), `ASP.NET Core DataProtection` | Đăng nhập, phân quyền theo vai trò, băm mật khẩu, ký & giới hạn thời hạn token QR |
| Sinh mã QR | `QRCoder 1.9.0` | Tạo mã QR chấm công PNG Base64 hiển thị trực tiếp tại quầy |
| Quét QR camera | `jsQR` (đóng gói nội bộ tại `wwwroot/lib/jsqr/jsQR.js`) | Đọc mã QR trực tiếp từ luồng camera trên trình duyệt (điện thoại / máy tính) |
| Tác vụ nền | `IHostedService` (`AttendanceWorker`) | Đối soát và chốt kết quả chấm công ca định kỳ |
| Demo HTTPS LAN/Mobile | `Cloudflare Quick Tunnels (cloudflared)` qua `BatDemoHTTPS.cmd` | Mở tunnel HTTPS tạm để điện thoại truy cập camera quét QR mà không cần cấu hình SSL thủ công |
| Giao diện | Razor Views, Bootstrap 5, jQuery, FullCalendar, Chart.js | Giao diện đáp ứng, lịch phân công trực quan, biểu đồ thống kê |

---

## Vai trò & Phân quyền

Hệ thống phân tách 4 vai trò người dùng trong bảng `VaiTro`:

| Vai trò | Phạm vi quyền hạn chính |
|---|---|
| **Admin** | Toàn quyền hệ thống: quản lý tài khoản & vai trò; quản lý nhân viên, ca làm, đăng ký ca, phân công ca; tạo QR, xem toàn bộ chấm công & điều chỉnh chuyên cần; quản lý bàn ăn, thực đơn; hỗ trợ phục vụ bàn & xử lý bếp; xem thống kê tổng hợp. |
| **Quản lý** | Điều phối nhân sự & vận hành: quản lý nhân viên, ca làm, duyệt/từ chối đăng ký ca, xét lại danh sách chờ, phân công ca, xem lịch Calendar; tạo QR, xem toàn bộ chấm công & điều chỉnh chuyên cần; quản lý bàn ăn, thực đơn; hỗ trợ phục vụ bàn & xử lý bếp; xem thống kê tổng hợp *(không có quyền quản lý tài khoản)*. |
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
- **Kiểm soát đồng thời:** `SchedulingWriteFilter` bọc các yêu cầu POST của `DangKyCa`, `PhanCongCa`, `CaLam`, `NhanVien` trong transaction với khóa độc quyền `sys.sp_getapplock ('DACN_Scheduling_Write')` khi chạy SQL Server.
- Hỗ trợ hiển thị lịch làm việc trực quan theo tuần/tháng bằng FullCalendar (`PhanCongCa/Calendar`).

### 3. Chấm công QR động, Quét camera trực tiếp & Đối soát tự động
- **Controller:** `ChamCongController`.
- **Services (`Services/Attendance/`):** `AttendanceQrService`, `AttendanceService`, `AttendanceCalculator`, `AttendancePublicUrl`, `AttendanceWorker`.
- **Phát hành QR tại quầy (`ManHinhQr` + `attendance-kiosk.js`):**
  - Admin/Quản lý sinh mã QR `Vào` hoặc `Ra` chứa token ký số qua `ASP.NET Core DataProtection` (khóa lưu tại `App_Data/keys`), có thời hạn ngắn (`QrLifetimeSeconds = 90` giây).
  - `AttendancePublicUrl` tự động phân giải địa chỉ gốc công khai (`Attendance:PublicBaseUrl` hoặc IP LAN theo `Attendance:UseLanAddressForLocalRequests`).
  - Mỗi QR lưu tại `MaQrChamCong`, chỉ dùng thành công một lần trên toàn hệ thống. Giờ quét, nhật ký gốc (`NhatKyChamCong`) và trạng thái sử dụng QR được ghi trong cùng một transaction; nếu lỗi thì rollback toàn bộ.
  - Màn hình quầy kiểm tra trạng thái qua `TrangThaiQr` mỗi giây để tự đổi mã ngay sau khi có nhân viên dùng. Khi đổi mã hoặc đổi loại `Vào`/`Ra`, hệ thống tự thu hồi mã trước đó của cùng người tạo.
- **Quét camera trực tiếp (`QuetQr` + `attendance-scanner.js` + `jsQR`):**
  - Nhân viên/Bếp mở `QuetQr`, bấm **Bật camera quét QR**. Camera đọc trực tiếp bằng `jsQR`; khi nhận được mã hợp lệ sẽ tự động POST tới `QuetTrucTiep` (không chụp hay chọn ảnh từ thiết bị).
  - Nếu tài khoản có đúng một ca phù hợp, hệ thống ghi nhận ngay; nếu có nhiều ca phù hợp, giao diện yêu cầu chọn đúng ca cần chấm công.
  - Đường dẫn GET `ChamCong/Quet` chỉ hiển thị trang xác nhận (`XacNhan`), không tự ghi dữ liệu khi mở link.
- **Quy tắc cửa sổ quét, tính công & chuyên cần:**
  - Cửa sổ cho phép: vào sớm tối đa `30` phút (`CheckInEarlyMinutes`), ra muộn tối đa `120` phút (`CheckOutLateMinutes`); mỗi ca chỉ có một lượt vào và một lượt ra, không mở lại ca đã đóng và không cộng nối các ca.
  - Tính công: tổng thời gian thiếu (đến trễ + về sớm) không quá `10` phút thì tính đủ ca; vượt quá thì công nhận đúng thời gian có mặt trong khung ca và không tính là ca đủ. Ví dụ ca `07:00–11:00`: vào `07:10` được `4` giờ, vào `07:20` được `3` giờ `40` phút, vào `10:59` được `1` phút. Vào sớm, ra muộn không cộng thêm công.
  - Thiếu lượt quét tạm tính `0` giờ. Sau khi hết hạn quét ra, Admin/Quản lý duyệt giờ công kèm lý do; giờ quét gốc giữ nguyên, giờ trước/sau và lý do lưu trong `DieuChinhChuyenCan.LyDo`. Ca đã chốt không bị tính lại khi quy tắc hoặc cấu hình thay đổi.
  - Dung sai đi trễ `10` phút (`LateGraceMinutes`): trễ không quá `10` phút không ghi vi phạm chuyên cần. Quản lý có thể miễn hoặc thu hồi miễn vi phạm (`DieuChinhChuyenCan`) kèm lý do bắt buộc và lưu vết lịch sử vào bảng `DieuChinhChuyenCan`; giờ quét gốc giữ nguyên và không bù giờ thiếu.
- **Đối soát nền & bảo vệ dữ liệu:**
  - `AttendanceWorker` đối soát mỗi `30` giây (`ReconcileIntervalSeconds`); thiếu lượt quét được giữ ở trạng thái cần kiểm tra (`Thiếu giờ ra`), không tự suy thành đã làm đủ ca.
  - Dashboard và trang chấm công/thống kê tự tải lại mỗi `15` giây khi trang đang rảnh (`_AttendanceAutoRefresh.cshtml`), giữ nguyên bộ lọc hiện tại.
  - Chặn sửa/hủy/xóa phân công đã phát sinh chấm công và vô hiệu hóa endpoint chốt hoàn thành thủ công cũ (`HoanThanh`).

### 4. Quản lý bàn ăn, Thực đơn, Gọi món & Bếp
- **Controllers:** `BanAnController`, `MonAnController`, `GoiMonController`, `BepController`.
- **Service (`Services/Dining/`):** `DiningWriteLock` (dùng `sys.sp_getapplock ('DACN_Dining_Write')` khi chạy SQL Server để đồng bộ các thao tác gửi phiếu và đóng bàn).
- Xem thêm mô tả nghiệp vụ bàn ăn chi tiết tại [DINING_README.md](./DINING_README.md).
- **Vòng đời bàn ăn chuẩn BCNF:** `BanAns` chỉ lưu `NgungSuDung`; trạng thái bàn (`Trống`, `Đang phục vụ`, `Cần dọn`, `Ngưng sử dụng`) được suy diễn từ lượt phục vụ `LuotPhucVus` mới nhất (`GioMo`, `GioDong`, `GioDonXong`).
- **Gọi món theo danh sách (`dining-order.js`):** Nhân viên mở bàn (`MoBan`), thêm/sửa/xóa các món trong danh sách tạm ở trình duyệt rồi gửi bếp một lượt (`GuiMon`). Mỗi lần gửi tạo một phiếu có nhiều dòng món; được gọi thêm nhiều phiếu trong cùng lượt phục vụ. Gửi lại cùng `MaYeuCauGui` (UUID) không tạo trùng phiếu. Transaction kiểm tra lại toàn bộ món, đơn giá hiện tại và đúng lượt khách; nếu có món vừa chuyển `Tạm hết` hoặc `Ngừng bán` thì từ chối toàn bộ lượt gửi để nhân viên điều chỉnh.
- **Điều phối bếp & Lưu vết:** Bếp xem `Món cần làm` theo thứ tự thời gian gọi, chuyển `Mới nhận → Đang làm → Sẵn sàng` hoặc `Không thể làm` (bắt buộc nhập lý do). Toàn bộ các lần chuyển trạng thái đều lưu lịch sử vào `LichSuMons`. Trang bàn và bếp tự làm mới sau 15 giây khi người dùng không nhập liệu.
- Chặn đóng bàn (`DongBan`) nếu vẫn còn món đang ở trạng thái `Mới nhận`, `Đang làm` hoặc `Sẵn sàng`; sau khi đóng bàn chuyển sang `Cần dọn` và quay về `Trống` khi xác nhận `DaDon`.

### 5. Thống kê tổng hợp & Cá nhân
- **Controller:** `ThongKeController` (`TongHop` cho Admin/Quản lý, `CaNhan` cho Nhân viên).
- Tính số ca đạt chuẩn (`AttendanceCalculator.IsFullShift`) và tổng giờ được ghi nhận (`AttendanceCalculator.RecognizedHours`) thống nhất với Dashboard, đồng thời giữ tương thích với dữ liệu `Hoàn thành` lịch sử.

---

## Cấu trúc thư mục & Kiến trúc mã nguồn

```text
QuanLyPhucVu-DieuPhoiCaLam_DACN_Nhom2/
├── DACN_Nhom2.sln                         # Solution chính
├── Nhom2_DACN.sql                         # Script CSDL nền tảng quản lý ca làm (ĐACN)
├── dining_setup.sql                        # Script bổ sung 6 bảng phục vụ bàn/bếp & vai trò Bếp
├── normalize_to_bcnf.sql                   # Script chuyển đổi lược đồ cũ sang chuẩn BCNF
├── scheduling_attendance_setup.sql         # Bổ sung cột DangKyCa, bảng ChamCongCa/NhatKyChamCong & 2 trigger
├── attendance_punctuality_upgrade.sql      # Nâng cấp chuyên cần (6 cột ChamCongCa + bảng DieuChinhChuyenCan)
├── dining_batch_upgrade.sql                # Bổ sung MaYeuCauGui + Filtered Index chống gửi trùng phiếu món
├── attendance_qr_upgrade.sql               # Bổ sung bảng MaQrChamCong (QR động dùng một lần)
├── demo_qr_hom_nay.sql                     # Tạo ca demo QR 6 giờ trong ngày cho demo_nv01 / demo_nv02
├── demo_qr_21h.sql                         # Tạo ca demo QR 21:00–21:15 cho demo_nv01 / demo_nv02
├── BatDemoHTTPS.cmd                        # Khởi chạy nhanh demo HTTPS qua Cloudflare Tunnel
├── DungDemoHTTPS.cmd                       # Dừng phiên demo HTTPS đang chạy
├── DINING_README.md                        # Ghi chú cài đặt & chuẩn hóa module bàn ăn
├── README.md
├── scripts/
│   ├── Start-DemoHttps.ps1                 # Script publish, chạy migration SQL, mở cloudflared & web
│   └── Stop-DemoHttps.ps1                  # Script tắt đúng tiến trình app & tunnel của phiên demo
├── DACN_Nhom2/                            # Dự án web ASP.NET Core MVC (.NET 8.0)
│   ├── Program.cs                          # Cấu hình DI, ForwardedHeaders, DataProtection, Options, DB, HostedService
│   ├── appsettings.json                    # Chuỗi kết nối, cấu hình ShiftApproval & Attendance
│   ├── appsettings.Development.json        # Bật UseLanAddressForLocalRequests & LanHttpPort cho môi trường dev
│   ├── Properties/launchSettings.json      # Profiles: LAN-DienThoai, http, https, IIS Express
│   ├── Controllers/                        # 13 Controllers (Account, Home, TaiKhoan, NhanVien, CaLam, DangKyCa, PhanCongCa, ChamCong, ThongKe, BanAn, MonAn, GoiMon, Bep)
│   ├── Data/
│   │   ├── ApplicationDbContext.cs
│   │   ├── ApplicationDbContext.Attendance.cs
│   │   └── DiningDemoSeeder.cs             # Khởi tạo dữ liệu mẫu khi chạy chế độ DiningDemo=true
│   ├── Helpers/
│   │   └── PasswordHelper.cs               # Băm và xác thực mật khẩu PBKDF2
│   ├── Models/                             # 16 thực thể dữ liệu + DiningClock + DangKyCa.Processing
│   ├── Options/                            # ShiftApprovalOptions, AttendanceOptions
│   ├── Services/
│   │   ├── Scheduling/                     # ShiftApprovalEvaluator, ShiftSchedulingService, ShiftTimeCalculator, SchedulingWriteFilter
│   │   ├── Attendance/                     # AttendanceQrService, AttendanceService, AttendanceCalculator, AttendancePublicUrl, AttendanceWorker
│   │   └── Dining/                         # DiningWriteLock
│   ├── ViewModels/                         # Các lớp ViewModel cho Login, Dashboard, Form, Attendance, Scanner, GoiMon, ThongKe
│   ├── Views/                              # Razor Views theo từng Controller & Shared/_Layout, _AttendanceAutoRefresh
│   └── wwwroot/
│       ├── js/                             # attendance-kiosk.js, attendance-scanner.js, dining-order.js, site.js
│       └── lib/jsqr/                       # Thư viện jsQR đóng gói cục bộ
└── tests/
    ├── AttendanceChecks/                   # Bộ kiểm thử nghiệp vụ tự động (SQLite in-memory)
    │   ├── AttendanceChecks.csproj
    │   ├── Program.cs
    │   ├── AttendanceCountingPolicyChecks.cs
    │   ├── ShiftAttendanceChecks.cs
    │   ├── SingleUseQrChecks.cs
    │   ├── AttendancePublicUrlChecks.cs
    │   └── DiningBatchChecks.cs
    └── AttendanceScannerChecks/
        └── scanner-checks.cjs              # 31 kiểm thử logic giao diện quét QR camera (Node.js)
```

---

## Cơ sở dữ liệu (16 bảng) & Sơ đồ quan hệ

### Danh sách 16 thực thể dữ liệu

#### 1. Nhóm Quản trị & Nhân sự
| Bảng | Khóa chính (PK) | Khóa ngoại / Quan hệ chính | Mô tả |
|---|---|---|---|
| `VaiTro` | `MaVaiTro` | — | 4 vai trò: `Admin`, `Quản lý`, `Nhân viên`, `Bếp` |
| `TaiKhoan` | `MaTaiKhoan` | `MaVaiTro` → `VaiTro(MaVaiTro)` | Tài khoản đăng nhập, mật khẩu PBKDF2, trạng thái |
| `NhanVien` | `MaNhanVien` | `MaTaiKhoan` → `TaiKhoan(MaTaiKhoan)` (`1 - 0..1` unique) | Hồ sơ nhân viên, định mức ca/giờ tuần |

#### 2. Nhóm Điều phối ca & Chấm công
| Bảng | Khóa chính (PK) | Khóa ngoại / Quan hệ chính | Mô tả |
|---|---|---|---|
| `CaLam` | `MaCa` | — | Khung giờ ca mẫu, số lượng nhân viên tối thiểu/tối đa |
| `DangKyCa` | `MaDangKy` | `MaNhanVien` → `NhanVien`, `MaCa` → `CaLam`, `NguoiDuyet` → `TaiKhoan` | Đăng ký ca làm & hàng chờ duyệt |
| `PhanCongCa` | `MaPhanCong` | `MaNhanVien` → `NhanVien`, `MaCa` → `CaLam`, `NguoiTao` → `TaiKhoan` | Phân công ca chính thức cho nhân viên |
| `ChamCongCa` | `MaPhanCong` | `MaPhanCong` → `PhanCongCa(MaPhanCong)` (`1 - 0..1`), `NguoiDieuChinhChuyenCan` → `TaiKhoan` | Kết quả chấm công, giờ công ghi nhận, đi trễ & trạng thái miễn vi phạm |
| `NhatKyChamCong` | `MaNhatKy` | `MaPhanCong` → `ChamCongCa`, `MaTaiKhoan` → `TaiKhoan` | Nhật ký gốc lượt quét `Vào`/`Ra` (unique `(MaPhanCong, Loai)`) |
| `DieuChinhChuyenCan` | `MaDieuChinh` | `MaPhanCong` → `ChamCongCa`, `MaTaiKhoan` → `TaiKhoan` | Nhật ký điều chỉnh chấm công: miễn/thu hồi miễn đi trễ và duyệt giờ công, kèm lý do |
| `MaQrChamCong` | `Nonce` | `TaoBoi` → `TaiKhoan`, `MaTaiKhoanSuDung` → `TaiKhoan`, `MaPhanCong` → `PhanCongCa` | Mã QR động dùng một lần, theo dõi thời hạn, thu hồi và vết sử dụng |

#### 3. Nhóm Phục vụ bàn & Bếp
| Bảng | Khóa chính (PK) | Khóa ngoại / Quan hệ chính | Mô tả |
|---|---|---|---|
| `BanAns` | `MaBan` | — | Danh mục bàn ăn (`TenBan` unique, `KhuVuc`, `SoCho`, `NgungSuDung`) |
| `MonAns` | `MaMon` | — | Thực đơn món ăn (`TenMon`, `NhomMon`, `DonGia`, `TrangThai`) |
| `LuotPhucVus` | `MaLuot` | `MaBan` → `BanAns` (unique đang mở `WHERE GioDong IS NULL`), `NguoiMo` | Lượt phục vụ bàn (`GioMo`, `GioDong`, `GioDonXong`) |
| `PhieuGoiMons` | `MaPhieu` | `MaLuot` → `LuotPhucVus`, `NguoiGui` | Phiếu gửi bếp kèm `MaYeuCauGui` (unique filtered) chống trùng lặp |
| `ChiTietGoiMons` | `MaChiTiet` | `MaPhieu` → `PhieuGoiMons`, `MaMon` → `MonAns`, `NguoiCapNhat` | Từng dòng món trong phiếu, đơn giá lúc gọi & trạng thái chế biến |
| `LichSuMons` | `MaLichSu` | `MaChiTiet` → `ChiTietGoiMons`, `NguoiThucHien` | Lịch sử thay đổi trạng thái món ăn tại bếp và bàn |

### Sơ đồ quan hệ thực thể (ER Diagram)

```mermaid
erDiagram
    VaiTro ||--o{ TaiKhoan : "phan quyen"
    TaiKhoan ||--o| NhanVien : "lien ket"

    NhanVien ||--o{ DangKyCa : "dang ky"
    CaLam ||--o{ DangKyCa : "thuoc ca"
    TaiKhoan o|--o{ DangKyCa : "NguoiDuyet"

    NhanVien ||--o{ PhanCongCa : "duoc phan cong"
    CaLam ||--o{ PhanCongCa : "lich ca"
    TaiKhoan o|--o{ PhanCongCa : "NguoiTao"

    PhanCongCa ||--o| ChamCongCa : "ket qua"
    TaiKhoan o|--o{ ChamCongCa : "NguoiDieuChinh"
    ChamCongCa ||--o{ NhatKyChamCong : "nhat ky goc"
    TaiKhoan ||--o{ NhatKyChamCong : "nguoi quet"
    ChamCongCa ||--o{ DieuChinhChuyenCan : "lich su chuyen can"
    TaiKhoan ||--o{ DieuChinhChuyenCan : "nguoi thuc hien"

    TaiKhoan ||--o{ MaQrChamCong : "TaoBoi"
    TaiKhoan o|--o{ MaQrChamCong : "MaTaiKhoanSuDung"
    PhanCongCa o|--o{ MaQrChamCong : "gan phan cong"

    BanAns ||--o{ LuotPhucVus : "phuc vu"
    LuotPhucVus ||--o{ PhieuGoiMons : "tao phieu"
    PhieuGoiMons ||--o{ ChiTietGoiMons : "chi tiet"
    MonAns ||--o{ ChiTietGoiMons : "chon mon"
    ChiTietGoiMons ||--o{ LichSuMons : "luu vet"
```

> Ghi chú: Trong `Dining.cs`, các cột tham chiếu tài khoản ở module bàn ăn (`LuotPhucVus.NguoiMo`, `PhieuGoiMons.NguoiGui`, `ChiTietGoiMons.NguoiCapNhat`, `LichSuMons.NguoiThucHien`) được khai báo khóa ngoại trỏ về `dbo.TaiKhoan(MaTaiKhoan)` trong `dining_setup.sql` (SQL Server).

### Các điểm chuẩn hóa BCNF & Chỉ mục nổi bật
- Loại bỏ cột suy diễn `SoGio` khỏi bảng `CaLam` (tính động trong model và các SQL View `vw_LichLamChiTiet`, `vw_ThongKeCaVaGioNhanVien`).
- `BanAns` chỉ lưu `NgungSuDung`; `LuotPhucVus` chỉ lưu `GioMo`, `GioDong`, `GioDonXong` (loại bỏ cột `TrangThai` dư thừa ở cả hai bảng).
- Sử dụng Filtered Unique Index cho `NhanVien(Email)`, `NhanVien(MaTaiKhoan)`, `DangKyCa`, `PhanCongCa`, `LuotPhucVus(MaBan) WHERE GioDong IS NULL` và `PhieuGoiMons(MaYeuCauGui) WHERE MaYeuCauGui IS NOT NULL`.

### Tổng hợp các script SQL

| File script | Mục đích | Chạy lại nhiều lần | CSDL áp dụng |
|---|---|---|---|
| `Nhom2_DACN.sql` | Tạo schema nền tảng (nhân sự, tài khoản, ca làm, đăng ký, phân công) & 4 SQL View | Không (tạo mới) | `DACN_Nhom2` |
| `dining_setup.sql` | Thêm 6 bảng bàn ăn – gọi món – bếp & vai trò `Bếp` | Chỉ chạy 1 lần | `DACN_Nhom2` |
| `normalize_to_bcnf.sql` | Chuẩn hóa schema bàn ăn/ca làm cũ sang BCNF (chỉ dùng khi nâng cấp schema cũ) | Không | CSDL cũ |
| `scheduling_attendance_setup.sql` | Thêm cột xử lý & trạng thái `Đã hủy` cho `DangKyCa`, chỉ mục duy nhất có điều kiện, bảng `ChamCongCa`, `NhatKyChamCong` & 2 trigger của `PhanCongCa` | Có (Idempotent) | SQL Server đang dùng |
| `attendance_punctuality_upgrade.sql` | Thêm 6 cột chuyên cần cho `ChamCongCa` & bảng `DieuChinhChuyenCan` | Có (Idempotent) | SQL Server đang dùng |
| `dining_batch_upgrade.sql` | Thêm cột `MaYeuCauGui` & unique index chống gửi trùng cho `PhieuGoiMons` | Có (Idempotent) | SQL Server đang dùng |
| `attendance_qr_upgrade.sql` | Tạo bảng `MaQrChamCong` cho QR động dùng một lần | Có (Idempotent) | SQL Server đang dùng |
| `demo_qr_hom_nay.sql` | Thêm ca thử QR 6 giờ trong ngày cho `demo_nv01` và `demo_nv02` | Có | CSDL Demo (`*Demo*`) |
| `demo_qr_21h.sql` | Chuẩn bị ca thử QR `21:00–21:15` cho `demo_nv01` và `demo_nv02` | Có | CSDL Demo (`*Demo*`) |

---

## Cấu hình hệ thống (`appsettings.json` & `appsettings.Development.json`)

File cấu hình tại `DACN_Nhom2/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=DESKTOP-OQM4Q7D\\SQLEXPRESS;Database=DACN_Nhom2_Demo7Ngay;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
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
    "LateGraceMinutes": 10,
    "CheckOutLateMinutes": 120,
    "ReconcileIntervalSeconds": 30
  },
  "AllowedHosts": "*"
}
```

- `ConnectionStrings:DefaultConnection`: Mặc định đang trỏ tới `DACN_Nhom2_Demo7Ngay` trên instance `DESKTOP-OQM4Q7D\SQLEXPRESS`; cần đổi sang tên server và tên database (`DACN_Nhom2` hoặc DB demo) của máy bạn.
- `ShiftApproval`: Giới hạn giờ làm tối đa mỗi ngày (`8h`), mỗi tuần (`40h`), số giờ nghỉ tối thiểu giữa 2 ca (`0h`) và thời hạn đăng ký trước giờ vào ca (`30` phút).
- `Attendance`:
  - `PublicBaseUrl`: Địa chỉ gốc công khai (ví dụ `https://domain-cua-ban/`) để nhúng vào link QR khi triển khai qua mạng LAN/Internet; để trống sẽ tự lấy theo `Request.Scheme://Request.Host`.
  - `UseLanAddressForLocalRequests` & `LanHttpPort`: Được bật mặc định trong `appsettings.Development.json` (`true`, cổng `5156`) để tự thay `localhost` bằng IP LAN của máy khi mở quét QR trong mạng nội bộ.
  - `QrLifetimeSeconds`: Thời gian hiệu lực của mã QR (`30–300` giây, mặc định `90`).
  - `CheckInEarlyMinutes` / `CheckOutLateMinutes`: Cho phép quét vào sớm (`30` phút) và quét ra muộn (`120` phút).
  - `LateGraceMinutes`: Dung sai (`10` phút): quá ngưỡng đi trễ thì ghi vi phạm; tổng trễ + về sớm quá ngưỡng thì tính công theo giờ có mặt.
  - `ReconcileIntervalSeconds`: Chu kỳ chạy nền của `AttendanceWorker` (`30` giây, tối thiểu `10`).
- **Launch Profiles (`DACN_Nhom2/Properties/launchSettings.json`):** Gồm `LAN-DienThoai` (mở sẵn `/ChamCong/ManHinhQr` trên `0.0.0.0:5156`), `http` (`http://0.0.0.0:5156`), `https` (`https://localhost:7150;http://0.0.0.0:5156`) và `IIS Express`.

---

## Hướng dẫn cài đặt và chạy dự án

### Yêu cầu môi trường
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Microsoft SQL Server (nếu chạy với CSDL thật) hoặc chạy trực tiếp chế độ Demo SQLite tích hợp sẵn.
- [Node.js](https://nodejs.org/) *(tùy chọn, chỉ cần nếu chạy script kiểm thử giao diện scanner `scanner-checks.cjs`)*.

### Cách 1: Chạy nhanh chế độ Demo (không cần SQL Server)

Khi bật biến môi trường `DiningDemo=true`, ứng dụng tự động tạo CSDL SQLite tại `DACN_Nhom2/App_Data/dining-demo.db` và seed sẵn dữ liệu mẫu (4 vai trò, tài khoản `demo_admin`, 4 bàn ăn, 5 món ăn):

```powershell
$env:DiningDemo = 'true'
dotnet run --project DACN_Nhom2/DACN_Nhom2.csproj --launch-profile http
```

- Địa chỉ truy cập: `http://localhost:5156`
- Tài khoản quản trị mẫu: **`demo_admin`** / **`Demo123!`**
- *Lưu ý:* Nếu máy bạn đã từng chạy chế độ `DiningDemo=true` ở phiên bản cũ (trước khi có bảng `DieuChinhChuyenCan` và `MaQrChamCong`), hãy xóa file `DACN_Nhom2/App_Data/dining-demo.db` rồi chạy lại để EF Core tạo lại đủ 16 bảng.

### Cách 2: Chạy chính thức với SQL Server (`DACN_Nhom2`)

1. **Khởi tạo hoặc nâng cấp cơ sở dữ liệu:**
   - **Tạo mới từ đầu:** Tạo CSDL `DACN_Nhom2`, chạy `Nhom2_DACN.sql` (chú ý chỉnh tên database/đường dẫn file dữ liệu trong script nếu cần), rồi chạy `dining_setup.sql` **một lần** để thêm 6 bảng phục vụ bàn – bếp và vai trò `Bếp`.
   - **Nếu nâng cấp từ schema bàn ăn cũ chưa chuẩn hóa BCNF:** Sao lưu CSDL rồi chạy `normalize_to_bcnf.sql`.
   - **Nếu đã có sẵn bộ bảng cũ (hoặc sau khi chạy `Nhom2_DACN.sql` + `dining_setup.sql`):** Chọn đúng database trong SSMS rồi chạy lần lượt 4 script nâng cấp (an toàn khi chạy lại, không xóa dữ liệu):
     1. `scheduling_attendance_setup.sql`
     2. `attendance_punctuality_upgrade.sql`
     3. `dining_batch_upgrade.sql`
     4. `attendance_qr_upgrade.sql`
2. **Cập nhật chuỗi kết nối:**
   - Mở `DACN_Nhom2/appsettings.json` và sửa `ConnectionStrings:DefaultConnection` trỏ tới instance SQL Server và database của bạn.
3. **Khởi chạy ứng dụng:**

```powershell
dotnet restore DACN_Nhom2.sln
dotnet build DACN_Nhom2.sln
dotnet run --project DACN_Nhom2/DACN_Nhom2.csproj --launch-profile http
```

- Địa chỉ truy cập mặc định: `http://localhost:5156` (hoặc `https://localhost:7150` với `--launch-profile https`, hoặc mở sẵn màn hình QR tại quầy với `--launch-profile LAN-DienThoai`).

### Cách 3: Demo camera điện thoại qua HTTPS miễn phí

1. Chạy `BatDemoHTTPS.cmd` tại thư mục solution. Cần `.NET 8`, Internet và SQL Server cấu hình trong `appsettings.json` hoặc biến `ConnectionStrings__DefaultConnection`.
2. Script tự publish bản Release sang `.demo-https/site` riêng để không khóa DLL của Visual Studio, chạy 4 script nâng cấp schema (`scheduling_attendance_setup.sql`, `attendance_punctuality_upgrade.sql`, `dining_batch_upgrade.sql`, `attendance_qr_upgrade.sql`), tải `cloudflared` từ bản phát hành chính thức của Cloudflare và kiểm tra SHA256.
3. Mở địa chỉ HTTPS được in ra trên cả hai thiết bị:
   - Máy tính tại quầy: `/ChamCong/ManHinhQr`
   - Điện thoại (Safari/Chrome): `/ChamCong/QuetQr`
   - *Lưu ý:* Camera trực tiếp trên trình duyệt điện thoại bắt buộc chạy qua HTTPS; HTTP IP LAN chỉ đủ mở trang web thông thường.
4. Quản lý chọn **Vào ca** tại quầy. Nhân viên đăng nhập trên điện thoại, bấm **Bật camera quét QR**, cấp quyền camera rồi đưa mã vào khung (không bấm chụp ảnh); khi nhận mã hợp lệ hệ thống tự ghi công và hiện biên nhận sau khi lưu thành công. Khi kết thúc ca, quản lý chọn **Ra ca** rồi nhân viên quét lại mã mới.
5. Chạy `DungDemoHTTPS.cmd` để dừng đúng tiến trình web và tunnel của phiên demo (không ảnh hưởng tới các tiến trình Visual Studio khác). Dữ liệu vẫn lưu trong SQL Server và xem được bằng SSMS.

URL tạm thay đổi mỗi khi tạo lại tunnel, cần giữ máy tính bật và có Internet. Chạy lại `BatDemoHTTPS.cmd` khi phiên còn sống sẽ hiển thị URL hiện tại. Không commit thư mục `.demo-https` chứa bản publish, công cụ, log và khóa cục bộ. Khi triển khai trên tên miền/server thật, cấu hình `Attendance:PublicBaseUrl` và reverse proxy HTTPS tương ứng; ứng dụng chỉ tin forwarded headers từ proxy loopback theo mặc định.

Trong CSDL mẫu có các tài khoản `demo_admin`, `demo_nv01`, `demo_nv02` với mật khẩu mẫu `Demo123!`. Nếu cần ca thử hôm nay, chạy `demo_qr_hom_nay.sql` trong database Demo (tạo ca 6 giờ cho hai nhân viên mẫu, không tạo giờ vào/ra giả và không mở lại ca đã đóng). `demo_qr_21h.sql` chuẩn bị ca `21:00–21:15`.

Tham khảo [Cloudflare Quick Tunnels](https://developers.cloudflare.com/tunnel/get-started/quick-tunnels/): đường dẫn tạm dành cho thử nghiệm, không có cam kết thời gian hoạt động.

---

## Kiểm thử tự động

Dự án đi kèm bộ kiểm thử tự động `tests/AttendanceChecks` chạy trên SQLite in-memory độc lập, gồm 6 module kiểm tra: tính công theo ca, đi trễ và dung sai 10 phút, không yêu cầu làm bù hay tự cộng tăng ca, chống tính lặp khi đối soát lại, tính nhất quán giữa Dashboard – Thống kê, chặn hủy/xóa ca đã chấm công, chặn giả mạo trạng thái `Hoàn thành`, xác thực chữ ký QR dùng một lần (giữa nhiều tài khoản, rollback khi lưu lỗi, thu hồi mã, hết hạn), phân giải URL công khai và chống gửi trùng phiếu gọi món:

```powershell
dotnet run --project tests/AttendanceChecks/AttendanceChecks.csproj
```

Kiểm tra logic giao diện quét QR camera (`tests/AttendanceScannerChecks/scanner-checks.cjs`, 31 kiểm thử, không cần cài thêm thư viện npm):

```powershell
node tests/AttendanceScannerChecks/scanner-checks.cjs
```

Bộ scanner kiểm tra tự gửi khi đọc mã, không nhận ảnh tĩnh, chọn ca khi có nhiều ca phù hợp, xử lý lỗi/mạng, giải phóng camera và yêu cầu HTTPS; việc thử nghiệm thực tế trên điện thoại vẫn cần thực hiện riêng.

---

## Phạm vi hiện tại

Phiên bản hiện tại tập trung vào điều phối ca làm, chấm công QR và quy trình phục vụ bàn – bếp; **chưa bao gồm** nghiệp vụ thanh toán, xuất hóa đơn tài chính và quản lý tồn kho nguyên liệu.

## Điều chỉnh hiển thị bếp — ngày 09/12/2026

Phạm vi chỉ sửa màn hình Món cần làm thành hai phần, dùng dữ liệu và các thao tác hiện có:

- Món chờ bắt đầu: chỉ hiển thị Mới nhận, sắp theo thời điểm gửi bếp rồi mã phiếu/dòng món để giữ thứ tự ổn định.
- Đang làm – chờ xong món: chỉ hiển thị Đang làm, sắp theo thời điểm bắt đầu (CapNhatLuc đã có sẵn). Bấm Bắt đầu làm chuyển món từ phần thứ nhất sang phần thứ hai.
- Bấm Xong món vẫn chuyển sang Sẵn sàng như trước. Món rời màn hình bếp và tiếp tục hiển thị trạng thái Sẵn sàng cùng nút Đã phục vụ tại trang bàn ăn hiện có.
- Thẻ món hiển thị bàn, số phiếu, số thứ tự trong danh sách và ngày giờ gửi bếp đầy đủ theo định dạng dd/MM/yyyy HH:mm:ss; món Đang làm hiển thị thêm ngày giờ bắt đầu. Hai khung dùng màu vàng/xanh, số lượng chờ và vùng cuộn riêng; chỉ điều chỉnh trình bày.
- Giữ thao tác Không thể làm và cơ chế làm mới 15 giây; tạm dừng làm mới khi đang nhập hoặc còn lý do chưa gửi.

Không triển khai kế hoạch mở rộng thông báo/SignalR trước đây. Không thêm database, bảng, cột, ràng buộc hoặc trạng thái; không thay đổi trang bàn ăn và phần QR.

