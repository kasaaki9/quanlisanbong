IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [DichVus] (
        [MaDichVu] int NOT NULL IDENTITY,
        [TenDichVu] nvarchar(100) NOT NULL,
        [DonGia] decimal(18,2) NOT NULL,
        [DonViTinh] nvarchar(20) NULL,
        [SoLuongTon] int NOT NULL,
        CONSTRAINT [PK_DichVus] PRIMARY KEY ([MaDichVu])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [KhachHangs] (
        [MaKhachHang] int NOT NULL IDENTITY,
        [HoTen] nvarchar(100) NOT NULL,
        [SoDienThoai] nvarchar(15) NULL,
        [Email] nvarchar(100) NULL,
        [DiaChi] nvarchar(255) NULL,
        [NgayTao] datetime2 NOT NULL,
        [TrangThai] bit NOT NULL,
        CONSTRAINT [PK_KhachHangs] PRIMARY KEY ([MaKhachHang])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [LoaiSans] (
        [MaLoaiSan] int NOT NULL IDENTITY,
        [TenLoaiSan] nvarchar(50) NOT NULL,
        [SoLuongToiDa] int NOT NULL,
        CONSTRAINT [PK_LoaiSans] PRIMARY KEY ([MaLoaiSan])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [LoaiThanhToans] (
        [MaLoaiTT] int NOT NULL IDENTITY,
        [TenLoaiTT] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_LoaiThanhToans] PRIMARY KEY ([MaLoaiTT])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [NhanViens] (
        [MaNhanVien] int NOT NULL IDENTITY,
        [HoTen] nvarchar(100) NOT NULL,
        [SoDienThoai] nvarchar(15) NULL,
        [Email] nvarchar(100) NULL,
        [ChucVu] nvarchar(50) NULL,
        [TrangThai] bit NOT NULL,
        CONSTRAINT [PK_NhanViens] PRIMARY KEY ([MaNhanVien])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [VaiTros] (
        [MaVaiTro] int NOT NULL IDENTITY,
        [TenVaiTro] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_VaiTros] PRIMARY KEY ([MaVaiTro])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [SanBongs] (
        [MaSan] int NOT NULL IDENTITY,
        [TenSan] nvarchar(100) NOT NULL,
        [MaLoaiSan] int NOT NULL,
        [MoTa] nvarchar(500) NULL,
        [HinhAnh] nvarchar(255) NULL,
        [TrangThai] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_SanBongs] PRIMARY KEY ([MaSan]),
        CONSTRAINT [FK_SanBongs_LoaiSans_MaLoaiSan] FOREIGN KEY ([MaLoaiSan]) REFERENCES [LoaiSans] ([MaLoaiSan]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [CaLamViecs] (
        [MaCa] int NOT NULL IDENTITY,
        [TenCa] nvarchar(50) NOT NULL,
        [ThoiGianBatDau] time NOT NULL,
        [ThoiGianKetThuc] time NOT NULL,
        [ThuTrongTuan] nvarchar(20) NULL,
        [MaNhanVien] int NOT NULL,
        CONSTRAINT [PK_CaLamViecs] PRIMARY KEY ([MaCa]),
        CONSTRAINT [FK_CaLamViecs_NhanViens_MaNhanVien] FOREIGN KEY ([MaNhanVien]) REFERENCES [NhanViens] ([MaNhanVien]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [NguoiDungs] (
        [MaNguoiDung] int NOT NULL IDENTITY,
        [TenDangNhap] nvarchar(50) NOT NULL,
        [MatKhau] nvarchar(255) NOT NULL,
        [HoTen] nvarchar(100) NOT NULL,
        [SoDienThoai] nvarchar(15) NULL,
        [Email] nvarchar(100) NULL,
        [TrangThai] bit NOT NULL,
        [MaVaiTro] int NOT NULL,
        CONSTRAINT [PK_NguoiDungs] PRIMARY KEY ([MaNguoiDung]),
        CONSTRAINT [FK_NguoiDungs_VaiTros_MaVaiTro] FOREIGN KEY ([MaVaiTro]) REFERENCES [VaiTros] ([MaVaiTro]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [BangGias] (
        [MaGia] int NOT NULL IDENTITY,
        [MaSan] int NOT NULL,
        [GioBatDau] time NOT NULL,
        [GioKetThuc] time NOT NULL,
        [GiaTien] decimal(18,2) NOT NULL,
        [LoaiNgay] nvarchar(20) NULL,
        CONSTRAINT [PK_BangGias] PRIMARY KEY ([MaGia]),
        CONSTRAINT [FK_BangGias_SanBongs_MaSan] FOREIGN KEY ([MaSan]) REFERENCES [SanBongs] ([MaSan]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [PhieuDatSans] (
        [MaPhieu] int NOT NULL IDENTITY,
        [NgayDat] date NOT NULL,
        [GioBatDau] time NOT NULL,
        [GioKetThuc] time NOT NULL,
        [TrangThai] nvarchar(50) NOT NULL,
        [TongTienSan] decimal(18,2) NOT NULL,
        [GhiChu] nvarchar(500) NULL,
        [NgayTao] datetime2 NOT NULL,
        [MaKhachHang] int NOT NULL,
        [MaSan] int NOT NULL,
        CONSTRAINT [PK_PhieuDatSans] PRIMARY KEY ([MaPhieu]),
        CONSTRAINT [FK_PhieuDatSans_KhachHangs_MaKhachHang] FOREIGN KEY ([MaKhachHang]) REFERENCES [KhachHangs] ([MaKhachHang]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PhieuDatSans_SanBongs_MaSan] FOREIGN KEY ([MaSan]) REFERENCES [SanBongs] ([MaSan]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [LichLams] (
        [MaLich] int NOT NULL IDENTITY,
        [MaNhanVien] int NOT NULL,
        [MaCa] int NOT NULL,
        [NgayLam] date NOT NULL,
        [TrangThai] bit NOT NULL,
        CONSTRAINT [PK_LichLams] PRIMARY KEY ([MaLich]),
        CONSTRAINT [FK_LichLams_CaLamViecs_MaCa] FOREIGN KEY ([MaCa]) REFERENCES [CaLamViecs] ([MaCa]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LichLams_NhanViens_MaNhanVien] FOREIGN KEY ([MaNhanVien]) REFERENCES [NhanViens] ([MaNhanVien]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [HoTros] (
        [MaHoTro] int NOT NULL IDENTITY,
        [TieuDe] nvarchar(100) NOT NULL,
        [NoiDung] nvarchar(500) NULL,
        [TrangThai] nvarchar(50) NOT NULL,
        [NgayTao] datetime2 NOT NULL,
        [MaNguoiDung] int NOT NULL,
        CONSTRAINT [PK_HoTros] PRIMARY KEY ([MaHoTro]),
        CONSTRAINT [FK_HoTros_NguoiDungs_MaNguoiDung] FOREIGN KEY ([MaNguoiDung]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [LichSus] (
        [MaLichSu] int NOT NULL IDENTITY,
        [MaNguoiDung] int NOT NULL,
        [MaLoaiTT] int NOT NULL,
        [HanhDong] nvarchar(100) NOT NULL,
        [ThoiGian] datetime2 NOT NULL,
        [MoTa] nvarchar(500) NULL,
        CONSTRAINT [PK_LichSus] PRIMARY KEY ([MaLichSu]),
        CONSTRAINT [FK_LichSus_LoaiThanhToans_MaLoaiTT] FOREIGN KEY ([MaLoaiTT]) REFERENCES [LoaiThanhToans] ([MaLoaiTT]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LichSus_NguoiDungs_MaNguoiDung] FOREIGN KEY ([MaNguoiDung]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [ThongBaos] (
        [MaThongBao] int NOT NULL IDENTITY,
        [MaNguoiDung] int NOT NULL,
        [NoiDung] nvarchar(500) NOT NULL,
        [NgayGui] datetime2 NOT NULL,
        [TrangThai] bit NOT NULL,
        CONSTRAINT [PK_ThongBaos] PRIMARY KEY ([MaThongBao]),
        CONSTRAINT [FK_ThongBaos_NguoiDungs_MaNguoiDung] FOREIGN KEY ([MaNguoiDung]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [DanhGias] (
        [MaDanhGia] int NOT NULL IDENTITY,
        [MaPhieu] int NOT NULL,
        [MaNguoiDung] int NOT NULL,
        [SoSao] int NOT NULL,
        [NoiDung] nvarchar(500) NULL,
        [NgayDanhGia] datetime2 NOT NULL,
        CONSTRAINT [PK_DanhGias] PRIMARY KEY ([MaDanhGia]),
        CONSTRAINT [FK_DanhGias_NguoiDungs_MaNguoiDung] FOREIGN KEY ([MaNguoiDung]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DanhGias_PhieuDatSans_MaPhieu] FOREIGN KEY ([MaPhieu]) REFERENCES [PhieuDatSans] ([MaPhieu]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [HoaDons] (
        [MaHoaDon] int NOT NULL IDENTITY,
        [MaPhieu] int NOT NULL,
        [MaNhanVienLap] int NOT NULL,
        [NgayLap] datetime2 NOT NULL,
        [TongTienSan] decimal(18,2) NOT NULL,
        [TongTienDichVu] decimal(18,2) NOT NULL,
        [TongCong] decimal(18,2) NOT NULL,
        [PhuongThucThanhToan] nvarchar(50) NULL,
        [TrangThai] bit NOT NULL,
        CONSTRAINT [PK_HoaDons] PRIMARY KEY ([MaHoaDon]),
        CONSTRAINT [FK_HoaDons_NhanViens_MaNhanVienLap] FOREIGN KEY ([MaNhanVienLap]) REFERENCES [NhanViens] ([MaNhanVien]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HoaDons_PhieuDatSans_MaPhieu] FOREIGN KEY ([MaPhieu]) REFERENCES [PhieuDatSans] ([MaPhieu]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE TABLE [ChiTietHoaDons] (
        [MaChiTiet] int NOT NULL IDENTITY,
        [SoLuong] int NOT NULL,
        [DonGia] decimal(18,2) NOT NULL,
        [ThanhTien] decimal(18,2) NOT NULL,
        [MaHoaDon] int NOT NULL,
        [MaDichVu] int NOT NULL,
        CONSTRAINT [PK_ChiTietHoaDons] PRIMARY KEY ([MaChiTiet]),
        CONSTRAINT [FK_ChiTietHoaDons_DichVus_MaDichVu] FOREIGN KEY ([MaDichVu]) REFERENCES [DichVus] ([MaDichVu]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ChiTietHoaDons_HoaDons_MaHoaDon] FOREIGN KEY ([MaHoaDon]) REFERENCES [HoaDons] ([MaHoaDon]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BangGias_MaSan] ON [BangGias] ([MaSan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CaLamViecs_MaNhanVien] ON [CaLamViecs] ([MaNhanVien]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ChiTietHoaDons_MaDichVu] ON [ChiTietHoaDons] ([MaDichVu]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ChiTietHoaDons_MaHoaDon] ON [ChiTietHoaDons] ([MaHoaDon]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DanhGias_MaNguoiDung] ON [DanhGias] ([MaNguoiDung]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DanhGias_MaPhieu] ON [DanhGias] ([MaPhieu]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_HoaDons_MaNhanVienLap] ON [HoaDons] ([MaNhanVienLap]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_HoaDons_MaPhieu] ON [HoaDons] ([MaPhieu]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_HoTros_MaNguoiDung] ON [HoTros] ([MaNguoiDung]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LichLams_MaCa] ON [LichLams] ([MaCa]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LichLams_MaNhanVien] ON [LichLams] ([MaNhanVien]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LichSus_MaLoaiTT] ON [LichSus] ([MaLoaiTT]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LichSus_MaNguoiDung] ON [LichSus] ([MaNguoiDung]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_NguoiDungs_MaVaiTro] ON [NguoiDungs] ([MaVaiTro]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NguoiDungs_TenDangNhap] ON [NguoiDungs] ([TenDangNhap]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PhieuDatSans_MaKhachHang] ON [PhieuDatSans] ([MaKhachHang]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_PhieuDatSans_MaSan] ON [PhieuDatSans] ([MaSan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SanBongs_MaLoaiSan] ON [SanBongs] ([MaLoaiSan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ThongBaos_MaNguoiDung] ON [ThongBaos] ([MaNguoiDung]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261111134913_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261111134913_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113135950_AddUniqueAccountFields'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_NguoiDungs_Email] ON [NguoiDungs] ([Email]) WHERE [Email] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113135950_AddUniqueAccountFields'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_NguoiDungs_SoDienThoai] ON [NguoiDungs] ([SoDienThoai]) WHERE [SoDienThoai] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113135950_AddUniqueAccountFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113135950_AddUniqueAccountFields', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    ALTER TABLE [SanBongs] ADD [DiaChi] nvarchar(255) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    ALTER TABLE [SanBongs] ADD [KinhDo] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    ALTER TABLE [SanBongs] ADD [ViDo] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DanhGias]') AND [c].[name] = N'MaPhieu');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [DanhGias] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [DanhGias] ALTER COLUMN [MaPhieu] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    ALTER TABLE [DanhGias] ADD [MaSan] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    UPDATE [DanhGias] SET [MaSan] = [PhieuDatSans].[MaSan] FROM [DanhGias] INNER JOIN [PhieuDatSans] ON [DanhGias].[MaPhieu] = [PhieuDatSans].[MaPhieu]
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DanhGias]') AND [c].[name] = N'MaSan');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [DanhGias] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [DanhGias] ALTER COLUMN [MaSan] int NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    CREATE INDEX [IX_DanhGias_MaSan] ON [DanhGias] ([MaSan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    ALTER TABLE [DanhGias] ADD CONSTRAINT [FK_DanhGias_SanBongs_MaSan] FOREIGN KEY ([MaSan]) REFERENCES [SanBongs] ([MaSan]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117132042_AddCourtLocationAndOpenReviews'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261117132042_AddCourtLocationAndOpenReviews', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123122932_AddLockReasons'
)
BEGIN
    ALTER TABLE [NhanViens] ADD [LyDoKhoa] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123122932_AddLockReasons'
)
BEGIN
    ALTER TABLE [NguoiDungs] ADD [LyDoKhoa] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123122932_AddLockReasons'
)
BEGIN
    ALTER TABLE [KhachHangs] ADD [LyDoKhoa] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123122932_AddLockReasons'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261123122932_AddLockReasons', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125130133_InvoiceCreatorOptional'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[HoaDons]') AND [c].[name] = N'MaNhanVienLap');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [HoaDons] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [HoaDons] ALTER COLUMN [MaNhanVienLap] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125130133_InvoiceCreatorOptional'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261125130133_InvoiceCreatorOptional', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125130653_BookingAccountLink'
)
BEGIN
    ALTER TABLE [PhieuDatSans] ADD [MaNguoiDungDat] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125130653_BookingAccountLink'
)
BEGIN
    CREATE INDEX [IX_PhieuDatSans_MaNguoiDungDat] ON [PhieuDatSans] ([MaNguoiDungDat]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125130653_BookingAccountLink'
)
BEGIN
    ALTER TABLE [PhieuDatSans] ADD CONSTRAINT [FK_PhieuDatSans_NguoiDungs_MaNguoiDungDat] FOREIGN KEY ([MaNguoiDungDat]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125130653_BookingAccountLink'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261125130653_BookingAccountLink', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[LichSus]') AND [c].[name] = N'MaLoaiTT');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [LichSus] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [LichSus] ALTER COLUMN [MaLoaiTT] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    ALTER TABLE [LichSus] ADD [MaSan] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    ALTER TABLE [LichSus] ADD [MaPhieu] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    ALTER TABLE [LichSus] ADD [MaHoaDon] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    CREATE INDEX [IX_LichSus_MaSan] ON [LichSus] ([MaSan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    CREATE INDEX [IX_LichSus_MaPhieu] ON [LichSus] ([MaPhieu]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    CREATE INDEX [IX_LichSus_MaHoaDon] ON [LichSus] ([MaHoaDon]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    ALTER TABLE [LichSus] ADD CONSTRAINT [FK_LichSus_SanBongs_MaSan] FOREIGN KEY ([MaSan]) REFERENCES [SanBongs] ([MaSan]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    ALTER TABLE [LichSus] ADD CONSTRAINT [FK_LichSus_PhieuDatSans_MaPhieu] FOREIGN KEY ([MaPhieu]) REFERENCES [PhieuDatSans] ([MaPhieu]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    ALTER TABLE [LichSus] ADD CONSTRAINT [FK_LichSus_HoaDons_MaHoaDon] FOREIGN KEY ([MaHoaDon]) REFERENCES [HoaDons] ([MaHoaDon]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126170000_AddActivityAudit'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126170000_AddActivityAudit', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127060311_AddBookingServiceSelection'
)
BEGIN
    CREATE TABLE [PhieuDatSanDichVus] (
        [MaChiTietDatDichVu] int NOT NULL IDENTITY,
        [MaPhieu] int NOT NULL,
        [MaDichVu] int NOT NULL,
        [TenDichVu] nvarchar(100) NOT NULL,
        [DonViTinh] nvarchar(20) NULL,
        [SoLuong] int NOT NULL,
        [DonGia] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_PhieuDatSanDichVus] PRIMARY KEY ([MaChiTietDatDichVu]),
        CONSTRAINT [FK_PhieuDatSanDichVus_DichVus_MaDichVu] FOREIGN KEY ([MaDichVu]) REFERENCES [DichVus] ([MaDichVu]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PhieuDatSanDichVus_PhieuDatSans_MaPhieu] FOREIGN KEY ([MaPhieu]) REFERENCES [PhieuDatSans] ([MaPhieu]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127060311_AddBookingServiceSelection'
)
BEGIN
    CREATE INDEX [IX_PhieuDatSanDichVus_MaDichVu] ON [PhieuDatSanDichVus] ([MaDichVu]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127060311_AddBookingServiceSelection'
)
BEGIN
    CREATE INDEX [IX_PhieuDatSanDichVus_MaPhieu] ON [PhieuDatSanDichVus] ([MaPhieu]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127060311_AddBookingServiceSelection'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127060311_AddBookingServiceSelection', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127064445_AddEmployeeAccountLink'
)
BEGIN
    ALTER TABLE [NhanViens] ADD [MaNguoiDung] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127064445_AddEmployeeAccountLink'
)
BEGIN

    ;WITH EmployeeAccountCandidates AS
    (
        SELECT
            employee.MaNhanVien,
            account.MaNguoiDung,
            ROW_NUMBER() OVER (
                PARTITION BY employee.MaNhanVien
                ORDER BY CASE WHEN employee.Email IS NOT NULL AND employee.Email = account.Email THEN 0 ELSE 1 END, account.MaNguoiDung
            ) AS EmployeeChoice,
            ROW_NUMBER() OVER (
                PARTITION BY account.MaNguoiDung
                ORDER BY CASE WHEN employee.Email IS NOT NULL AND employee.Email = account.Email THEN 0 ELSE 1 END, employee.MaNhanVien
            ) AS AccountChoice
        FROM NhanViens AS employee
        INNER JOIN NguoiDungs AS account
            ON (employee.Email IS NOT NULL AND account.Email = employee.Email)
            OR (employee.SoDienThoai IS NOT NULL AND account.SoDienThoai = employee.SoDienThoai)
        INNER JOIN VaiTros AS role ON role.MaVaiTro = account.MaVaiTro
        WHERE employee.MaNguoiDung IS NULL
          AND role.TenVaiTro IN (N'Nhân viên', N'Nhân viên thu ngân')
    )
    UPDATE employee
    SET employee.MaNguoiDung = candidate.MaNguoiDung
    FROM NhanViens AS employee
    INNER JOIN EmployeeAccountCandidates AS candidate ON candidate.MaNhanVien = employee.MaNhanVien
    WHERE candidate.EmployeeChoice = 1 AND candidate.AccountChoice = 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127064445_AddEmployeeAccountLink'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_NhanViens_MaNguoiDung] ON [NhanViens] ([MaNguoiDung]) WHERE [MaNguoiDung] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127064445_AddEmployeeAccountLink'
)
BEGIN
    ALTER TABLE [NhanViens] ADD CONSTRAINT [FK_NhanViens_NguoiDungs_MaNguoiDung] FOREIGN KEY ([MaNguoiDung]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127064445_AddEmployeeAccountLink'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127064445_AddEmployeeAccountLink', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203150000_AddPayOSInvoiceFields'
)
BEGIN
    ALTER TABLE [HoaDons] ADD [PayOSCheckoutUrl] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203150000_AddPayOSInvoiceFields'
)
BEGIN
    ALTER TABLE [HoaDons] ADD [PayOSOrderCode] bigint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203150000_AddPayOSInvoiceFields'
)
BEGIN
    ALTER TABLE [HoaDons] ADD [PayOSPaymentLinkId] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203150000_AddPayOSInvoiceFields'
)
BEGIN
    ALTER TABLE [HoaDons] ADD [PayOSReference] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203150000_AddPayOSInvoiceFields'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_HoaDons_PayOSOrderCode] ON [HoaDons] ([PayOSOrderCode]) WHERE [PayOSOrderCode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203150000_AddPayOSInvoiceFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203150000_AddPayOSInvoiceFields', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204150000_AddSePayInvoiceFields'
)
BEGIN
    ALTER TABLE [HoaDons] ADD [SePayReference] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204150000_AddSePayInvoiceFields'
)
BEGIN
    ALTER TABLE [HoaDons] ADD [SePayTransferCode] nvarchar(30) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204150000_AddSePayInvoiceFields'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_HoaDons_SePayTransferCode] ON [HoaDons] ([SePayTransferCode]) WHERE [SePayTransferCode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204150000_AddSePayInvoiceFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204150000_AddSePayInvoiceFields', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204153000_AddSePayTransactionId'
)
BEGIN
    ALTER TABLE [HoaDons] ADD [SePayTransactionId] bigint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204153000_AddSePayTransactionId'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_HoaDons_SePayTransactionId] ON [HoaDons] ([SePayTransactionId]) WHERE [SePayTransactionId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204153000_AddSePayTransactionId'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204153000_AddSePayTransactionId', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddStaffAttendance'
)
BEGIN
    CREATE TABLE [ChamCongs] (
        [MaChamCong] int NOT NULL IDENTITY,
        [MaLich] int NOT NULL,
        [NgayLamDuKien] date NOT NULL,
        [GioBatDauDuKien] time NOT NULL,
        [GioKetThucDuKien] time NOT NULL,
        [GioVao] datetimeoffset NULL,
        [GioRa] datetimeoffset NULL,
        [PhutTangCaYeuCau] int NOT NULL,
        [PhutTangCaDuyet] int NULL,
        [TrangThaiTangCa] nvarchar(20) NOT NULL,
        [LyDoTangCa] nvarchar(500) NULL,
        [GhiChuQuanLy] nvarchar(500) NULL,
        [MaNguoiDuyetTangCa] int NULL,
        [DuyetTangCaLuc] datetimeoffset NULL,
        [MaNguoiChinhSua] int NULL,
        [GhiChuChinhSua] nvarchar(500) NULL,
        [ChinhSuaLuc] datetimeoffset NULL,
        [NgayTao] datetimeoffset NOT NULL,
        CONSTRAINT [PK_ChamCongs] PRIMARY KEY ([MaChamCong]),
        CONSTRAINT [CK_ChamCongs_ClockOrder] CHECK ([GioVao] IS NULL OR [GioRa] IS NULL OR [GioRa] >= [GioVao]),
        CONSTRAINT [CK_ChamCongs_OvertimeMinutes] CHECK ([PhutTangCaYeuCau] >= 0 AND ([PhutTangCaDuyet] IS NULL OR ([PhutTangCaDuyet] >= 0 AND [PhutTangCaDuyet] <= [PhutTangCaYeuCau]))),
        CONSTRAINT [FK_ChamCongs_LichLams_MaLich] FOREIGN KEY ([MaLich]) REFERENCES [LichLams] ([MaLich]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ChamCongs_NguoiDungs_MaNguoiChinhSua] FOREIGN KEY ([MaNguoiChinhSua]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ChamCongs_NguoiDungs_MaNguoiDuyetTangCa] FOREIGN KEY ([MaNguoiDuyetTangCa]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddStaffAttendance'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ChamCongs_MaLich] ON [ChamCongs] ([MaLich]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddStaffAttendance'
)
BEGIN
    CREATE INDEX [IX_ChamCongs_MaNguoiChinhSua] ON [ChamCongs] ([MaNguoiChinhSua]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddStaffAttendance'
)
BEGIN
    CREATE INDEX [IX_ChamCongs_MaNguoiDuyetTangCa] ON [ChamCongs] ([MaNguoiDuyetTangCa]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddStaffAttendance'
)
BEGIN
    INSERT INTO [ChamCongs]
        ([MaLich], [NgayLamDuKien], [GioBatDauDuKien], [GioKetThucDuKien], [PhutTangCaYeuCau], [TrangThaiTangCa], [NgayTao])
    SELECT schedule.[MaLich], schedule.[NgayLam], shift.[ThoiGianBatDau], shift.[ThoiGianKetThuc], 0, N'None', SYSDATETIMEOFFSET()
    FROM [LichLams] AS schedule
    INNER JOIN [CaLamViecs] AS shift ON shift.[MaCa] = schedule.[MaCa];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddStaffAttendance'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204160000_AddStaffAttendance', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205130515_AddManagerRollCall'
)
BEGIN
    ALTER TABLE [ChamCongs] ADD [DiemDanhLuc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205130515_AddManagerRollCall'
)
BEGIN
    ALTER TABLE [ChamCongs] ADD [DiemDanhVang] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205130515_AddManagerRollCall'
)
BEGIN
    ALTER TABLE [ChamCongs] ADD [GhiChuDiemDanh] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205130515_AddManagerRollCall'
)
BEGIN
    ALTER TABLE [ChamCongs] ADD [MaNguoiDiemDanh] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205130515_AddManagerRollCall'
)
BEGIN
    CREATE INDEX [IX_ChamCongs_MaNguoiDiemDanh] ON [ChamCongs] ([MaNguoiDiemDanh]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205130515_AddManagerRollCall'
)
BEGIN
    EXEC(N'ALTER TABLE [ChamCongs] ADD CONSTRAINT [CK_ChamCongs_RollCallAbsence] CHECK ([DiemDanhVang] = 0 OR ([GioVao] IS NULL AND [DiemDanhLuc] IS NOT NULL AND [MaNguoiDiemDanh] IS NOT NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205130515_AddManagerRollCall'
)
BEGIN
    ALTER TABLE [ChamCongs] ADD CONSTRAINT [FK_ChamCongs_NguoiDungs_MaNguoiDiemDanh] FOREIGN KEY ([MaNguoiDiemDanh]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205130515_AddManagerRollCall'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205130515_AddManagerRollCall', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    DROP INDEX [IX_PhieuDatSans_MaSan] ON [PhieuDatSans];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    ALTER TABLE [DanhGias] ADD [LyDoAn] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    ALTER TABLE [DanhGias] ADD [TrangThai] nvarchar(20) NOT NULL DEFAULT N'Chờ duyệt';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    CREATE TABLE [BaoCaoDanhGias] (
        [MaBaoCao] int NOT NULL IDENTITY,
        [MaDanhGia] int NOT NULL,
        [MaNguoiDung] int NOT NULL,
        [LyDo] nvarchar(300) NOT NULL,
        [NgayBaoCao] datetime2 NOT NULL,
        CONSTRAINT [PK_BaoCaoDanhGias] PRIMARY KEY ([MaBaoCao]),
        CONSTRAINT [FK_BaoCaoDanhGias_DanhGias_MaDanhGia] FOREIGN KEY ([MaDanhGia]) REFERENCES [DanhGias] ([MaDanhGia]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BaoCaoDanhGias_NguoiDungs_MaNguoiDung] FOREIGN KEY ([MaNguoiDung]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    CREATE INDEX [IX_PhieuDatSans_MaSan_NgayDat_GioBatDau_GioKetThuc] ON [PhieuDatSans] ([MaSan], [NgayDat], [GioBatDau], [GioKetThuc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BaoCaoDanhGias_MaDanhGia_MaNguoiDung] ON [BaoCaoDanhGias] ([MaDanhGia], [MaNguoiDung]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    CREATE INDEX [IX_BaoCaoDanhGias_MaNguoiDung] ON [BaoCaoDanhGias] ([MaNguoiDung]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    UPDATE [DanhGias] SET [TrangThai] = N'Chờ duyệt';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN

    UPDATE [DanhGias]
    SET [TrangThai] = N'Ẩn',
        [LyDoAn] = N'Đánh giá cũ không gắn với lượt chơi đã hoàn thành của chính tài khoản.'
    WHERE NOT EXISTS (
        SELECT 1 FROM [PhieuDatSans] p
        WHERE p.[MaPhieu] = [DanhGias].[MaPhieu]
          AND p.[MaSan] = [DanhGias].[MaSan]
          AND p.[MaNguoiDungDat] = [DanhGias].[MaNguoiDung]
          AND p.[TrangThai] = N'Đã hoàn thành'
          AND (p.[NgayDat] < CAST(GETDATE() AS date)
               OR (p.[NgayDat] = CAST(GETDATE() AS date) AND p.[GioKetThuc] <= CAST(GETDATE() AS time))));

END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN

    UPDATE [LoaiSans]
    SET [SoLuongToiDa] = CASE
        WHEN [TenLoaiSan] LIKE N'%11%' THEN 11
        WHEN [TenLoaiSan] LIKE N'%7%' THEN 7
        WHEN [TenLoaiSan] LIKE N'%5%' THEN 5
        ELSE [SoLuongToiDa]
    END
    WHERE [TenLoaiSan] LIKE N'%11%' OR [TenLoaiSan] LIKE N'%7%' OR [TenLoaiSan] LIKE N'%5%';

END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN

    UPDATE s
    SET s.[TenSan] = N'Sân ' + CONVERT(nvarchar(2), l.[SoLuongToiDa]) + N' người (#' + CONVERT(nvarchar(12), s.[MaSan]) + N')'
    FROM [SanBongs] s
    INNER JOIN [LoaiSans] l ON l.[MaLoaiSan] = s.[MaLoaiSan]
    WHERE LTRIM(RTRIM(s.[TenSan])) IN (N'Sân ok', N'Sân mẹo');

END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216115909_EnforceBookingAvailabilityAndReviewModeration'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216115909_EnforceBookingAvailabilityAndReviewModeration', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216133334_RepairBookingAndCatalogIntegrity'
)
BEGIN

    UPDATE p
    SET p.[GhiChu] = LEFT(
            CONCAT(
                N'[Tự sửa lịch cũ: khung giờ ', CONVERT(nvarchar(8), p.[GioBatDau], 108), N'–',
                CONVERT(nvarchar(8), p.[GioKetThuc], 108),
                N' không hợp lệ; phiếu đã hủy. Rà soát hóa đơn nếu đã thanh toán.] ',
                NULLIF(LTRIM(RTRIM(p.[GhiChu])), N'')), 500),
        p.[TrangThai] = N'Đã hủy',
        p.[GioBatDau] = CASE WHEN p.[GioBatDau] >= CONVERT(time, '22:30') THEN CONVERT(time, '22:00') ELSE p.[GioBatDau] END,
        p.[GioKetThuc] = CASE
            WHEN p.[GioBatDau] >= CONVERT(time, '22:30') THEN CONVERT(time, '23:00')
            ELSE CONVERT(time, DATEADD(MINUTE, 60, CONVERT(datetime2, p.[GioBatDau])))
        END
    FROM [PhieuDatSans] p
    WHERE p.[GioKetThuc] <= p.[GioBatDau];

    UPDATE [DichVus]
    SET [DonViTinh] = CASE
        WHEN [TenDichVu] LIKE N'%nước%' THEN N'chai'
        WHEN [TenDichVu] LIKE N'%giày%' THEN N'đôi'
        WHEN [TenDichVu] LIKE N'%áo%' OR [TenDichVu] LIKE N'%bib%' THEN N'bộ'
        WHEN [TenDichVu] LIKE N'%bóng%' OR [TenDichVu] LIKE N'%trọng tài%' THEN N'trận'
        ELSE N'lượt'
    END
    WHERE [DonViTinh] IS NULL OR LTRIM(RTRIM([DonViTinh])) = N'';

    DECLARE @TypeMerge TABLE ([DuplicateId] int NOT NULL, [KeepId] int NOT NULL, [Capacity] int NOT NULL);
    ;WITH RankedTypes AS
    (
        SELECT [MaLoaiSan], [SoLuongToiDa], MIN([MaLoaiSan]) OVER (PARTITION BY [SoLuongToiDa]) AS [KeepId]
        FROM [LoaiSans]
        WHERE [SoLuongToiDa] IN (5, 7, 11)
    )
    INSERT INTO @TypeMerge ([DuplicateId], [KeepId], [Capacity])
    SELECT [MaLoaiSan], [KeepId], [SoLuongToiDa]
    FROM RankedTypes
    WHERE [MaLoaiSan] <> [KeepId];

    UPDATE field
    SET field.[MaLoaiSan] = merged.[KeepId]
    FROM [SanBongs] field
    INNER JOIN @TypeMerge merged ON merged.[DuplicateId] = field.[MaLoaiSan];

    DELETE duplicateType
    FROM [LoaiSans] duplicateType
    INNER JOIN @TypeMerge merged ON merged.[DuplicateId] = duplicateType.[MaLoaiSan];

    UPDATE [LoaiSans]
    SET [TenLoaiSan] = N'Sân ' + CONVERT(nvarchar(2), [SoLuongToiDa]) + N' người'
    WHERE [SoLuongToiDa] IN (5, 7, 11);

    UPDATE [CaLamViecs]
    SET [TenCa] = CASE
        WHEN [ThoiGianBatDau] < CONVERT(time, '12:00') THEN N'Ca sáng'
        WHEN [ThoiGianBatDau] >= CONVERT(time, '16:00') THEN N'Ca tối'
        ELSE N'Ca chiều'
    END
    WHERE ([TenCa] LIKE N'Ca sáng%' OR [TenCa] LIKE N'Ca chiều%' OR [TenCa] LIKE N'Ca tối%')
      AND (([TenCa] LIKE N'Ca sáng%' AND [ThoiGianBatDau] >= CONVERT(time, '12:00'))
        OR ([TenCa] LIKE N'Ca chiều%' AND ([ThoiGianBatDau] < CONVERT(time, '12:00') OR [ThoiGianBatDau] >= CONVERT(time, '16:00')))
        OR ([TenCa] LIKE N'Ca tối%' AND [ThoiGianBatDau] < CONVERT(time, '16:00')));

    UPDATE account
    SET account.[MaVaiTro] = role.[MaVaiTro]
    FROM [NguoiDungs] account
    INNER JOIN [NhanViens] employee ON employee.[MaNguoiDung] = account.[MaNguoiDung]
    INNER JOIN [VaiTros] role ON role.[TenVaiTro] = CASE
        WHEN employee.[ChucVu] LIKE N'%thu ngân%' AND EXISTS (SELECT 1 FROM [VaiTros] cashier WHERE cashier.[TenVaiTro] = N'Nhân viên thu ngân')
            THEN N'Nhân viên thu ngân'
        ELSE N'Nhân viên'
    END
    WHERE account.[MaVaiTro] <> role.[MaVaiTro];

END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216133334_RepairBookingAndCatalogIntegrity'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DichVus]') AND [c].[name] = N'DonViTinh');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [DichVus] DROP CONSTRAINT ' + @var4 + ';');
    EXEC(N'UPDATE [DichVus] SET [DonViTinh] = N''lượt'' WHERE [DonViTinh] IS NULL');
    ALTER TABLE [DichVus] ALTER COLUMN [DonViTinh] nvarchar(20) NOT NULL;
    ALTER TABLE [DichVus] ADD DEFAULT N'lượt' FOR [DonViTinh];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216133334_RepairBookingAndCatalogIntegrity'
)
BEGIN
    EXEC(N'ALTER TABLE [PhieuDatSans] ADD CONSTRAINT [CK_PhieuDatSans_ValidTimeRange] CHECK ([GioKetThuc] > [GioBatDau])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216133334_RepairBookingAndCatalogIntegrity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_LoaiSans_SoLuongToiDa] ON [LoaiSans] ([SoLuongToiDa]) WHERE [SoLuongToiDa] IN (5, 7, 11)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216133334_RepairBookingAndCatalogIntegrity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216133334_RepairBookingAndCatalogIntegrity', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223081703_AddKeoDauMatchmaking'
)
BEGIN
    CREATE TABLE [KeoDaus] (
        [MaKeo] int NOT NULL IDENTITY,
        [MaNguoiDang] int NOT NULL,
        [MaPhieuDatSan] int NULL,
        [MaSan] int NOT NULL,
        [NgayThiDau] date NOT NULL,
        [GioBatDau] time NOT NULL,
        [GioKetThuc] time NOT NULL,
        [TenDoiChu] nvarchar(100) NOT NULL,
        [SoDienThoaiLienHe] nvarchar(20) NOT NULL,
        [TrinhDo] nvarchar(50) NOT NULL,
        [TiLeChiaTien] nvarchar(50) NOT NULL,
        [MoTa] nvarchar(500) NULL,
        [TrangThai] nvarchar(30) NOT NULL,
        [MaNguoiNhan] int NULL,
        [TenDoiKhach] nvarchar(100) NULL,
        [SoDienThoaiKhach] nvarchar(20) NULL,
        [GhiChuNhanKeo] nvarchar(300) NULL,
        [NgayTao] datetime2 NOT NULL,
        [NgayChot] datetime2 NULL,
        CONSTRAINT [PK_KeoDaus] PRIMARY KEY ([MaKeo]),
        CONSTRAINT [FK_KeoDaus_NguoiDungs_MaNguoiDang] FOREIGN KEY ([MaNguoiDang]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION,
        CONSTRAINT [FK_KeoDaus_NguoiDungs_MaNguoiNhan] FOREIGN KEY ([MaNguoiNhan]) REFERENCES [NguoiDungs] ([MaNguoiDung]) ON DELETE NO ACTION,
        CONSTRAINT [FK_KeoDaus_PhieuDatSans_MaPhieuDatSan] FOREIGN KEY ([MaPhieuDatSan]) REFERENCES [PhieuDatSans] ([MaPhieu]) ON DELETE NO ACTION,
        CONSTRAINT [FK_KeoDaus_SanBongs_MaSan] FOREIGN KEY ([MaSan]) REFERENCES [SanBongs] ([MaSan]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223081703_AddKeoDauMatchmaking'
)
BEGIN
    CREATE INDEX [IX_KeoDaus_MaNguoiDang] ON [KeoDaus] ([MaNguoiDang]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223081703_AddKeoDauMatchmaking'
)
BEGIN
    CREATE INDEX [IX_KeoDaus_MaNguoiNhan] ON [KeoDaus] ([MaNguoiNhan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223081703_AddKeoDauMatchmaking'
)
BEGIN
    CREATE INDEX [IX_KeoDaus_MaPhieuDatSan] ON [KeoDaus] ([MaPhieuDatSan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223081703_AddKeoDauMatchmaking'
)
BEGIN
    CREATE INDEX [IX_KeoDaus_MaSan] ON [KeoDaus] ([MaSan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223081703_AddKeoDauMatchmaking'
)
BEGIN
    CREATE INDEX [IX_KeoDaus_TrangThai_NgayThiDau] ON [KeoDaus] ([TrangThai], [NgayThiDau]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223081703_AddKeoDauMatchmaking'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223081703_AddKeoDauMatchmaking', N'10.0.16');
END;

COMMIT;
GO

