# Báo Cáo Kiểm Thử Hệ Thống — Sân Phủi 90 (Nhóm 7)

- **Môn học / Lớp**: NET108 — SD22302
- **Nhóm thực hiện**: Nhóm 7
- **Hệ thống kiểm thử**: Website Quản Lý & Đặt Sân Bóng Trực Tuyến **Sân Phủi 90** (`https://sanphui90.duckdns.org/`)
- **Môi trường kiểm thử**: ASP.NET Core MVC (.NET 10), SQL Server, Ubuntu VPS + Nginx SSL

## 1. Phạm vi kiểm thử
1. **Kiểm thử tự động (Unit Tests — NUnit 4)**: Dự án `QuanLySanBong.Tests` kiểm thử quy tắc thời lượng 30–90 phút, tính giá tự động vắt qua nhiều khung giờ, kiểm tra trùng lịch, định dạng tiền tệ, ràng buộc dữ liệu đăng ký, quy tắc loại sân và mô hình Cáp kèo.
2. **Kiểm thử chức năng (Manual / E2E Test Cases)**: 30 test cases chi tiết trong file `TestCases_QuanLySanBong_Nhom7.xlsx` bao phủ 9 phân hệ:
   - Xác thực & Phân quyền (Đăng ký, Đăng nhập, Khóa tài khoản, RBAC)
   - Tìm kiếm sân & Định vị khoảng cách GPS
   - Lịch sân trực quan (Timeline Grid) cho Khách & Admin/Nhân viên
   - Đặt sân trực tuyến, Dịch vụ đi kèm & Trừ/Hoàn tồn kho
   - Thanh toán Tiền mặt & Chuyển khoản SePay Webhook
   - Tìm đối / Cáp kèo giao hữu (Đăng kèo, Nhận kèo chống trùng, Thông báo 2 đội)
   - Quản trị Admin CRUD, Vị trí sân (34 tỉnh/xã-phường), Kiểm duyệt đánh giá
   - Nghiệp vụ Nhân viên, Lịch làm, Chấm công & Duyệt tăng ca
   - Trợ lý AI & Tự động hóa (AdminAI)

## 2. Kết quả tổng hợp
- **Unit Tests**: 100% Pass (xem kết quả chạy `dotnet test` trên `QuanLySanBong.Tests`).
- **Functional Test Cases**: 30/30 Pass sau khi hoàn thiện và khắc phục các lỗi phát hiện trong quá trình kiểm thử (lỗi tải danh sách xã/phường từ API ngoài, lỗi ép cứng 90 phút & thiếu nút hủy ở trang Nhân viên, đồng bộ bộ lọc khách hàng).
