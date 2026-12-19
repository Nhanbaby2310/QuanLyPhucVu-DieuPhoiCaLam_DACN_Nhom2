# ecopettoys.io.vn — triển khai VPS

Ứng dụng đã triển khai tại VPS 180.93.48.106 (Ubuntu x64), service `ecopettoys`, cổng loopback 5095. Nginx chỉ định tên miền riêng; website xaydungbaoloc.click được kiểm tra vẫn trả 200.

## DNS đã cấu hình

| Loại | Tên | Giá trị | TTL |
|---|---|---|---|
| A | @ | 180.93.48.106 | 300 |
| CNAME | www | ecopettoys.io.vn | 300 |

Xóa bản ghi A/AAAA/CNAME cũ xung đột của chính hai hostname này. Nếu dùng Cloudflare, chọn DNS only trong lúc cấp chứng chỉ.

HTTPS đã được cấp bằng Let's Encrypt cho cả hai hostname. HTTP chuyển hướng sang HTTPS. Chứng chỉ hiện tại hết hạn ngày 2027-03-19 và Certbot đã cấu hình tự động gia hạn. Trang đăng nhập HTTPS trả 200 khi kiểm tra từ máy người dùng. Kiểm thử nghiệp vụ chạy local; VPS phục vụ ứng dụng qua tên miền.

Các lệnh quản lý chứng chỉ trên VPS:

```sh
certbot --nginx -d ecopettoys.io.vn -d www.ecopettoys.io.vn --redirect
nginx -t
systemctl reload nginx
certbot renew --dry-run
```

HTTPS đã sẵn sàng cho camera QR trên điện thoại; quyền camera và thiết bị thật vẫn cần kiểm tra trên điện thoại của người dùng.

## Vận hành

```sh
systemctl status ecopettoys
journalctl -u ecopettoys -n 100 --no-pager
systemctl restart ecopettoys
```

Code: `/var/www/ecopettoys/app`. Dữ liệu SQLite và khóa: `/var/www/ecopettoys/data`; `app/App_Data` liên kết tới thư mục này. Sao lưu toàn bộ thư mục data khi service đã dừng để giữ DB và khóa nhất quán. Không ghi đè data khi cập nhật code.

VPS đặt `DiningDemoInitialize=false`: chỉ sử dụng SQLite hiện có, không EnsureCreated, nâng cấp schema hay seed khi khởi động. Khi tạo database demo mới ở local có thể bật lại tùy chọn này. Bản sửa tương thích SQLite nằm trong code; không cần chạy script SQL hoặc đổi database.

Đây là môi trường demo theo yêu cầu; tài khoản và mật khẩu thử nghiệm nằm trong workbook `outputs/test-data/TaiKhoan_Test.xlsx`. Không nhập dữ liệu cá nhân thực. Seed chỉ chạy một lần trong DB demo; các lần restart giữ nguyên thao tác đã test. Tên nhân viên, số điện thoại, món và giá đều giả lập theo xác nhận của người dùng.

## Project skills và MCP

Skill nằm trong `.agents/skills`. Chrome DevTools được sao chép từ repository local do người dùng chỉ định; Playwright là adapter mới vì repository nguồn không có SKILL.md. `.codex/config.toml` khai báo hai MCP. Chúng được nạp vào phiên Codex mới sau khi project được tin cậy; phiên thực hiện này không có hai server đó trong danh sách tool, nên browser checks chạy bằng Playwright trên Chrome. Không tuyên bố đã kiểm thử bằng Chrome DevTools MCP.

## Kết quả kiểm tra

- Build/publish Linux self-contained thành công.
- 90 kiểm tra nghiệp vụ chấm công, QR, batch gọi món đạt.
- 31 kiểm tra JavaScript scanner đạt.
- 36 lượt mở trang trên Chrome qua Admin, Quản lý, Bếp, Nhân viên trả 200, không có pageerror. Kết quả chi tiết ở qa/browser-results.json.
- VPS có 10 nhân viên, 30 món, 20 bàn, 176 phân công, 36 dòng gọi món khi triển khai.
- HTTPS trả 200, HTTP chuyển hướng 301; chưa kiểm tra camera điện thoại thật.
