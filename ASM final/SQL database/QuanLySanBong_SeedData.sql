-- ============================================================================
-- SÂN PHỦI 90 - DỮ LIỆU MẪU KHỞI TẠO (SEED DATA)
-- Nhóm 7 - NET108_SD22302
-- Lưu ý: Chạy sau khi đã chạy QuanLySanBong_FullSchema.sql
-- ============================================================================

USE QuanLySanBong;
GO

-- 1. Vai trò hệ thống
IF NOT EXISTS (SELECT 1 FROM VaiTros WHERE TenVaiTro = N'Admin')
    INSERT INTO VaiTros (TenVaiTro) VALUES (N'Admin');
IF NOT EXISTS (SELECT 1 FROM VaiTros WHERE TenVaiTro = N'Quản lý sân')
    INSERT INTO VaiTros (TenVaiTro) VALUES (N'Quản lý sân');
IF NOT EXISTS (SELECT 1 FROM VaiTros WHERE TenVaiTro = N'Nhân viên')
    INSERT INTO VaiTros (TenVaiTro) VALUES (N'Nhân viên');
IF NOT EXISTS (SELECT 1 FROM VaiTros WHERE TenVaiTro = N'Khách hàng')
    INSERT INTO VaiTros (TenVaiTro) VALUES (N'Khách hàng');
GO

-- 2. Loại sân (5, 7, 11 người)
IF NOT EXISTS (SELECT 1 FROM LoaiSans WHERE SoLuongToiDa = 5)
    INSERT INTO LoaiSans (TenLoaiSan, SoLuongToiDa) VALUES (N'Sân 5 người', 5);
IF NOT EXISTS (SELECT 1 FROM LoaiSans WHERE SoLuongToiDa = 7)
    INSERT INTO LoaiSans (TenLoaiSan, SoLuongToiDa) VALUES (N'Sân 7 người', 7);
IF NOT EXISTS (SELECT 1 FROM LoaiSans WHERE SoLuongToiDa = 11)
    INSERT INTO LoaiSans (TenLoaiSan, SoLuongToiDa) VALUES (N'Sân 11 người', 11);
GO

-- 3. Loại thanh toán
IF NOT EXISTS (SELECT 1 FROM LoaiThanhToans WHERE TenLoaiTT = N'Tiền mặt')
    INSERT INTO LoaiThanhToans (TenLoaiTT) VALUES (N'Tiền mặt');
IF NOT EXISTS (SELECT 1 FROM LoaiThanhToans WHERE TenLoaiTT = N'Chuyển khoản')
    INSERT INTO LoaiThanhToans (TenLoaiTT) VALUES (N'Chuyển khoản');
GO

-- 4. Sân bóng mẫu
DECLARE @Loai5 INT = (SELECT TOP 1 MaLoaiSan FROM LoaiSans WHERE SoLuongToiDa = 5);
DECLARE @Loai7 INT = (SELECT TOP 1 MaLoaiSan FROM LoaiSans WHERE SoLuongToiDa = 7);
DECLARE @Loai11 INT = (SELECT TOP 1 MaLoaiSan FROM LoaiSans WHERE SoLuongToiDa = 11);

IF NOT EXISTS (SELECT 1 FROM SanBongs WHERE TenSan = N'Sân 5A - Cỏ FIFA')
    INSERT INTO SanBongs (TenSan, MaLoaiSan, MoTa, DiaChi, ViDo, KinhDo, TrangThai)
    VALUES (N'Sân 5A - Cỏ FIFA', @Loai5, N'Mặt cỏ nhân tạo thế hệ mới, đèn LED 4 góc.', N'Phường Bến Nghé, Hồ Chí Minh', 10.7769, 106.7009, N'Hoạt động');

IF NOT EXISTS (SELECT 1 FROM SanBongs WHERE TenSan = N'Sân 7A - Tiêu Chuẩn')
    INSERT INTO SanBongs (TenSan, MaLoaiSan, MoTa, DiaChi, ViDo, KinhDo, TrangThai)
    VALUES (N'Sân 7A - Tiêu Chuẩn', @Loai7, N'Sân 7 người kích thước chuẩn thi đấu phong trào.', N'Phường Bến Nghé, Hồ Chí Minh', 10.7780, 106.7020, N'Hoạt động');

IF NOT EXISTS (SELECT 1 FROM SanBongs WHERE TenSan = N'Sân 11A - Stadium')
    INSERT INTO SanBongs (TenSan, MaLoaiSan, MoTa, DiaChi, ViDo, KinhDo, TrangThai)
    VALUES (N'Sân 11A - Stadium', @Loai11, N'Sân 11 người chuyên tổ chức giải đấu công ty.', N'Phường Thảo Điền, Hồ Chí Minh', 10.8030, 106.7350, N'Hoạt động');
GO

-- 5. Bảng giá theo khung giờ cho từng sân
DECLARE @San5 INT = (SELECT TOP 1 MaSan FROM SanBongs WHERE TenSan = N'Sân 5A - Cỏ FIFA');
DECLARE @San7 INT = (SELECT TOP 1 MaSan FROM SanBongs WHERE TenSan = N'Sân 7A - Tiêu Chuẩn');
DECLARE @San11 INT = (SELECT TOP 1 MaSan FROM SanBongs WHERE TenSan = N'Sân 11A - Stadium');

IF @San5 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM BangGias WHERE MaSan = @San5)
BEGIN
    INSERT INTO BangGias (MaSan, GioBatDau, GioKetThuc, GiaTien, LoaiNgay) VALUES
    (@San5, '06:00', '16:00', 200000, N'Tất cả ngày'),
    (@San5, '16:00', '23:00', 320000, N'Tất cả ngày');
END

IF @San7 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM BangGias WHERE MaSan = @San7)
BEGIN
    INSERT INTO BangGias (MaSan, GioBatDau, GioKetThuc, GiaTien, LoaiNgay) VALUES
    (@San7, '06:00', '16:00', 350000, N'Tất cả ngày'),
    (@San7, '16:00', '23:00', 500000, N'Tất cả ngày');
END

IF @San11 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM BangGias WHERE MaSan = @San11)
BEGIN
    INSERT INTO BangGias (MaSan, GioBatDau, GioKetThuc, GiaTien, LoaiNgay) VALUES
    (@San11, '06:00', '16:00', 700000, N'Tất cả ngày'),
    (@San11, '16:00', '23:00', 950000, N'Tất cả ngày');
END
GO

-- 6. Dịch vụ đi kèm
IF NOT EXISTS (SELECT 1 FROM DichVus WHERE TenDichVu = N'Nước suối lạnh')
    INSERT INTO DichVus (TenDichVu, DonGia, DonViTinh, SoLuongTon) VALUES (N'Nước suối lạnh', 10000, N'chai', 200);
IF NOT EXISTS (SELECT 1 FROM DichVus WHERE TenDichVu = N'Nước tăng lực Revive')
    INSERT INTO DichVus (TenDichVu, DonGia, DonViTinh, SoLuongTon) VALUES (N'Nước tăng lực Revive', 15000, N'chai', 150);
IF NOT EXISTS (SELECT 1 FROM DichVus WHERE TenDichVu = N'Thuê áo bib (bộ 7 cái)')
    INSERT INTO DichVus (TenDichVu, DonGia, DonViTinh, SoLuongTon) VALUES (N'Thuê áo bib (bộ 7 cái)', 30000, N'bộ', 20);
IF NOT EXISTS (SELECT 1 FROM DichVus WHERE TenDichVu = N'Thuê bóng thi đấu')
    INSERT INTO DichVus (TenDichVu, DonGia, DonViTinh, SoLuongTon) VALUES (N'Thuê bóng thi đấu', 50000, N'lượt', 15);
GO
