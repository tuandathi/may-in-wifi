# Máy in WiFi - Canon LBP2900

Cho các máy tính Windows cùng WiFi in ra máy in Canon LBP2900 chỉ có cổng USB, qua một máy tính đang cắm máy in.

**Tải:** [MayInWiFi.exe](https://github.com/tuandathi/may-in-wifi/releases/latest/download/MayInWiFi.exe)

- **Máy chủ** (đang cắm máy in): mở file, chọn **Máy chủ**, bấm **Cài đặt và tạo mã**. Mã được sao chép sẵn.
- **Máy phụ:** mở file, chọn **Máy phụ**, dán mã, bấm **Cài đặt**.
- **Đổi máy chủ:** cài máy chủ mới để lấy mã mới, rồi dán mã đó vào từng máy phụ. Kết nối cũ tự được gỡ.

Mã kết nối chứa mật khẩu ở dạng đọc được, đừng đăng công khai.

Chương trình tự kiểm tra bản mới mỗi lần mở. Mật khẩu không nằm trong mã nguồn và không gửi lên GitHub.

## Ra bản mới
Sửa code, tăng số trong `VERSION` (ví dụ `1.1.0` thành `1.1.1`), đẩy lên nhánh `main`. GitHub Actions tự tạo file exe và phát hành.
