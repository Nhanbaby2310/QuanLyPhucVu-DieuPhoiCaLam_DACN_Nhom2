# Quản lý bàn ăn và gọi món

## Cài đặt

1. Sao lưu cơ sở dữ liệu `DACN_Nhom2` đang dùng.
2. Nếu CSDL chưa có các bảng `BanAns`/`LuotPhucVus`, chạy `dining_setup.sql` **một lần**. Script thêm 6 bảng mới và vai trò `Bếp`; không thay thế các bảng quản lý ca.
   Nếu đã có module bàn ăn phiên bản cũ, **không chạy lại** `dining_setup.sql`; chạy `normalize_to_bcnf.sql` sau khi kiểm tra và sao lưu dữ liệu.
3. Đăng nhập Admin, tạo tài khoản gắn vai trò `Bếp` tại trang Tài khoản.
4. Đăng nhập Admin/Quản lý, tạo bàn ở `Bàn ăn` và tạo món ở `Thực đơn`.

## Sử dụng

- Nhân viên mở bàn, chọn món rồi bấm **Thêm món** để lập danh sách tạm. Có thể sửa số lượng/ghi chú, bỏ món; khách chốt mới bấm **Gửi bếp**. Mỗi lần gửi tạo một phiếu có nhiều dòng món; có thể gọi thêm nhiều lần trong cùng lượt phục vụ.
- Danh sách tạm lưu riêng theo tài khoản và lượt phục vụ trong trình duyệt. Chưa gửi thì bếp chưa nhận. Gửi lại do mạng gián đoạn giữ cùng mã yêu cầu để tránh tạo trùng phiếu. Giá được lấy lại từ máy chủ, có món vừa hết thì toàn bộ lượt gửi bị từ chối để sửa danh sách.
- Bếp xem `Món cần làm`, chuyển `Mới nhận → Đang làm → Sẵn sàng`, hoặc nhập lý do `Không thể làm`.
- Bếp báo `Tạm hết` ở `Thực đơn`. Hệ thống kiểm tra lại trạng thái món khi nhân viên gửi phiếu, kể cả khi trang gọi món đã mở trước đó.
- Nhân viên đánh dấu `Đã phục vụ`, sau đó đóng bàn. Bàn chuyển sang `Cần dọn`; khi dọn xong đánh dấu `Đã dọn xong` để mở lượt mới.
- Trang bàn và bếp tự làm mới sau 15 giây khi người dùng không nhập liệu. Trạng thái và người thực hiện từng lần đổi món được lưu ở `LichSuMons`.

Phiên bản này chưa xử lý thanh toán, tồn kho nguyên liệu hoặc hóa đơn.

## Chuẩn hóa dữ liệu

- `BanAns` chỉ lưu `NgungSuDung`. Trạng thái hiển thị được suy từ lượt mới nhất: chưa đóng → đang phục vụ; đã đóng nhưng `GioDonXong` còn trống → cần dọn; còn lại → trống.
- `LuotPhucVus` không lưu trạng thái trùng với `GioDong`; khi dọn xong sẽ ghi `GioDonXong`.
- `CaLam.SoGio` được tính từ giờ bắt đầu và kết thúc trong ứng dụng hoặc view báo cáo, không lưu trong bảng gốc.
- Script chuyển đổi dừng nếu trạng thái bàn và lượt cũ mâu thuẫn. Các lượt đã đóng từ trước không có giờ dọn thực tế; script dùng giờ đóng làm dấu đã dọn cho lượt cũ, ngoại trừ lượt mới nhất của bàn còn cần dọn.

## Chạy dữ liệu minh họa trên máy không có SQL Server gốc

Bật chế độ demo bằng biến môi trường:

```powershell
$env:DiningDemo = 'true'
dotnet run --project DACS_Nhom19/DACS_Nhom19.csproj --launch-profile http
```

Ứng dụng tự tạo cơ sở dữ liệu SQLite `DACS_Nhom19/App_Data/dining-demo.db` và một ít dữ liệu mẫu. Đăng nhập `demo_admin` / `Demo123!`. Chỉ dùng cấu hình này để xem thử trên máy cá nhân; khi không bật `DiningDemo`, ứng dụng tiếp tục dùng SQL Server trong `appsettings.json`.
