# Đồng bộ master và kiểm thử deloy-test — 20/12/2026

## Code đồng bộ

Master mới: `79f20f6` — bổ sung lịch làm cá nhân, hiển thị đầy đủ lịch sắp tới và lọc tuần hiện tại. Merge vào nhánh triển khai không xung đột; giữ các bản sửa SQLite, tài khoản và bảo toàn database trước đó. Không có thay đổi schema/model database.

Nhánh triển khai đổi tên từ `codex/vps-realistic-test-data` sang `deloy-test`. Không sửa hoặc merge ngược vào master.

## Kiểm thử thực hiện

Local: `http://127.0.0.1:5110`; SQLite riêng `master-sync-20261219.db`. Không tạo dữ liệu test trên VPS.

| Công cụ | Thao tác / bằng chứng | Kết quả |
|---|---|---|
| Playwright MCP | Nhập sai mật khẩu rồi đăng nhập nhân viên | Chặn sai, đăng nhập đúng |
| Playwright MCP | Lịch làm của tôi, dashboard | Nguyễn An thấy đủ 15 ca, thứ tự gần nhất trước |
| Chrome DevTools MCP | Đăng nhập nhân viên khác bằng context riêng | Trần Bình thấy 16 ca; không thấy Nguyễn An |
| Playwright MCP | Nhân viên mở quản lý tài khoản | AccessDenied |
| Chrome DevTools MCP | Quản lý mở lịch cá nhân nhân viên | AccessDenied |
| Chrome DevTools MCP | Lịch tuần > tuần kế tiếp > Tuần hiện tại | Trở lại 14–20/12/2026, events API 200 |
| Chrome DevTools MCP | Phân công > Tuần hiện tại | 56 dòng, tất cả trong 14–20/12/2026; danh sách đầy đủ ban đầu 176 dòng |
| Playwright MCP + Chrome DevTools MCP | Nhân viên mở Bàn 11, gửi 2 phần; Bếp Bắt đầu làm > Xong món; nhân viên Đã phục vụ > Đóng bàn > Dọn xong > Mở lại | Đúng trạng thái; chặn đóng trước phục vụ; lượt mới không mang món cũ |
| Playwright MCP | Admin tạo tài khoản rồi sửa tên, bỏ trống mật khẩu | Lưu thành công |
| Playwright MCP | Admin mở QR vào ca tại quầy | QR hiển thị |
| Chrome DevTools MCP | Lịch cá nhân ở viewport điện thoại 390px | Bề rộng trang 390px, không tràn toàn trang; ảnh personal-mobile.jpg |
| Chrome DevTools MCP | Network/console lịch sau sửa | Không còn CSS lỗi; events API 200; không có console error/warn |
| Bộ kiểm tra nghiệp vụ | Chấm công, QR, gọi món, lịch cá nhân và tuần hiện tại | 110 kiểm tra đạt |
| Bộ kiểm tra scanner | Quyền camera, HTTPS, xử lý kết quả/mất mạng | 31 kiểm tra đạt |
| Chrome automation hồi quy | CRUD tài khoản/nhân viên/ca/phân công; đăng ký/chờ/xét lại/từ chối/hủy/tự duyệt; khóa phiên | 17 ca đạt; regression.json |

## Lỗi quan sát và sửa

1. Trang lịch yêu cầu `fullcalendar@6.1.11/index.global.min.css` không tồn tại, bị trình duyệt chặn (ERR_BLOCKED_BY_ORB). Bỏ link CSS sai; bản JS FullCalendar đang dùng tự cấp style. Kiểm tra lại: tài nguyên CSS còn lại và API lịch đều 200, lịch hiển thị bình thường.
2. HTML đăng nhập có `<<div`, tạo ký tự `<` thừa trước nội dung. Sửa thành `<div`; kiểm tra lại DOM không còn ký tự thừa.

Không phát hiện lỗi chức năng mới trong các luồng đã thực hiện. Không thêm chức năng ngoài thay đổi đã có trên master.

## Giới hạn

Chưa quét bằng camera điện thoại vật lý, chưa kiểm tra tải lớn hoặc SQL Server thật. Các thao tác qua QR trong đợt này kiểm tra cấp/hiển thị; nghiệp vụ vào/ra và mã dùng một lần được kiểm tra bằng bộ test cô lập. Lỗi UID hết hạn của bộ điều khiển do bếp tự refresh được xử lý bằng snapshot mới và focus ô nhập; không coi đó là lỗi nghiệp vụ.

## Triển khai

Gói Linux loại hoàn toàn `App_Data`. VPS tiếp tục dùng `/var/www/ecopettoys/data`, `DiningDemoInitialize=false` và content root ổn định. Sao lưu database đang dùng trước khi đổi bản chạy. Không chạy SQL/migration/seed; không ghi đè dữ liệu người dùng.

Đã triển khai tại `/var/www/ecopettoys/releases/deloy-test-20261220`. Backup trước thay code: `/var/www/ecopettoys/backups/pre-master-sync-20261220.db`; bản code trước đó vẫn được giữ để rollback.

Đối chiếu sau triển khai: schema không đổi, số dòng mọi bảng không đổi; giá trị nghiệp vụ giữ nguyên. Chỉ `ChamCongCa.CapNhatLuc` được tác vụ nền hiện có cập nhật. HTTPS tên miền chính và www trả 200; xaydungbaoloc.click trả 200; service active, Nginx hợp lệ và không có error mới khi kiểm tra log khởi động. Chrome DevTools MCP mở trang HTTPS thật để xác nhận bản giao diện mới; không đăng nhập hoặc tạo dữ liệu test trên VPS.

Remote đã đổi tên nhánh thành `deloy-test`, bỏ tên nhánh cũ sau khi push nhánh mới thành công. Master vẫn là `79f20f6`; không merge ngược hoặc push vào master.
