# Đưa Sân Phủi 90 lên web

## Những gì dự án đã chuẩn bị

- Dự án chạy trên .NET 10 và EF Core 10.
- `appsettings.Local.json` chỉ được đọc trong môi trường Development và không được đưa vào gói publish.
- Production cần khai báo connection string; ứng dụng dừng ngay khi thiếu để không vô tình dùng SQL Server trên máy lập trình.
- Ollama tự khởi động trong Development. Ở Production mặc định không tự chạy file Ollama trên ổ D; có thể cấu hình URL của Ollama chạy riêng.
- Production không tự chạy migration. Hãy sao lưu database và cập nhật schema trước khi chuyển traffic.
- Có thể tạo tài khoản Admin lần đầu bằng biến môi trường dùng một lần.

## 1. Chuẩn bị máy chủ

Chọn máy chủ hỗ trợ ASP.NET Core/.NET 10 và một SQL Server mà máy chủ web có thể kết nối. Với Windows IIS, cài .NET 10 Hosting Bundle; với Linux, chạy ứng dụng sau reverse proxy như Nginx. Trỏ tên miền đến máy chủ và bật HTTPS.

Không dùng SQL Server Express trên máy cá nhân làm database production. Tạo database riêng, tài khoản SQL chỉ có quyền cần thiết, giới hạn firewall và sao lưu trước khi migration.

## 2. Cấu hình môi trường trên host

Đặt các giá trị trong phần Environment Variables/Secrets của host, không ghi vào repository:

```text
ASPNETCORE_ENVIRONMENT=Production
AllowedHosts=ten-mien-cua-ban
ConnectionStrings__DefaultConnection=chuoi-ket-noi-SQL-Server-production
SePay__BankName=ma-ngan-hang
SePay__AccountNumber=so-tai-khoan
SePay__AccountHolder=ten-chu-tai-khoan
SePay__WebhookApiKey=khoa-API-Key-cua-webhook-SePay
```

Chỉ cấu hình `SePay__WebhookApiKey` khi đã chọn API Key trong webhook SePay. Giá trị này phải giống API Key SePay gửi trong header `Authorization: Apikey ...`. Giữ cấu hình Ollama mặc định tắt trên web host; nếu dùng Ollama ở máy riêng, đặt `Ollama__BaseUrl` trỏ tới endpoint riêng tư của máy đó. Không mở cổng Ollama công khai ra Internet.

Để tạo Admin lần đầu trên database production mới, đặt tạm hai biến sau sau khi database đã migration:

```text
BootstrapAdmin__Username=ten-dang-nhap-admin
BootstrapAdmin__Password=mat-khau-ngau-nhien-it-nhat-12-ky-tu
```

Khởi động ứng dụng một lần, xác nhận tài khoản Admin được tạo trong log, sau đó xóa hai biến này khỏi cấu hình host. Nếu tên đăng nhập đã thuộc tài khoản không phải Admin, ứng dụng báo lỗi và không tự nâng quyền tài khoản đó. Không đặt `ASPNETCORE_ENVIRONMENT=Development` trên máy chủ thật.

## 3. Migration database production

Chạy từ thư mục `QLsanbong/QuanLySanBong` trên máy quản trị có quyền truy cập database production. Dùng bản EF CLI khớp với dự án:

```powershell
dotnet tool update --global dotnet-ef --version 10.0.16
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:ConnectionStrings__DefaultConnection = "chuoi-ket-noi-SQL-Server-production"
dotnet ef database update
```

Chụp backup trước khi chạy. Lệnh này cập nhật schema; nó không chép dữ liệu từ database máy cá nhân. Nếu cần dữ liệu sân/tài khoản hiện có, lập kế hoạch backup và restore hoặc chuyển dữ liệu riêng trước khi mở web.

## 4. Publish và chạy

Chạy từ thư mục gốc repository (`D:\NET108\GIT\quanlisanbong`):

```powershell
dotnet restore
dotnet publish .\QLsanbong\QuanLySanBong\QuanLySanBong.csproj -c Release -o .\QLsanbong\publish
```

Đưa nội dung thư mục `QLsanbong\publish` lên host. Tạo site IIS trỏ tới thư mục này (Application Pool chọn **No Managed Code**) hoặc cấu hình service trên Linux/Windows để tiến trình tự khởi động lại khi lỗi. Thiết lập biến môi trường ở host trước khi khởi động ứng dụng.

## 5. Kiểm tra trước khi công bố

1. Đăng nhập Admin và nhân viên; kiểm tra phân quyền.
2. Tạo một lượt đặt sân thử, xác nhận trạng thái, hoàn tất thanh toán tiền mặt.
3. Với chuyển khoản, cấu hình webhook SePay tới `https://ten-mien-cua-ban/Account/SePayWebhook`, dùng đúng API Key, rồi gửi thử webhook và xác nhận SePay nhận HTTP 200 với JSON `{"success":true}`.
4. Kiểm tra thông báo, hóa đơn, giờ địa phương, email/điện thoại liên hệ và bản backup có thể khôi phục.
5. Chạy thử trên staging trước khi cho khách thật truy cập.

