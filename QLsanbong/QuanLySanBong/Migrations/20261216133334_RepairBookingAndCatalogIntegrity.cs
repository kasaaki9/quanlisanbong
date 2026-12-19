using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLySanBong.Migrations
{
    /// <inheritdoc />
    public partial class RepairBookingAndCatalogIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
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
");

            migrationBuilder.AlterColumn<string>(
                name: "DonViTinh",
                table: "DichVus",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "lượt",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuDatSans_ValidTimeRange",
                table: "PhieuDatSans",
                sql: "[GioKetThuc] > [GioBatDau]");

            migrationBuilder.CreateIndex(
                name: "IX_LoaiSans_SoLuongToiDa",
                table: "LoaiSans",
                column: "SoLuongToiDa",
                unique: true,
                filter: "[SoLuongToiDa] IN (5, 7, 11)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuDatSans_ValidTimeRange",
                table: "PhieuDatSans");

            migrationBuilder.DropIndex(
                name: "IX_LoaiSans_SoLuongToiDa",
                table: "LoaiSans");

            migrationBuilder.AlterColumn<string>(
                name: "DonViTinh",
                table: "DichVus",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldDefaultValue: "lượt");
        }
    }
}
