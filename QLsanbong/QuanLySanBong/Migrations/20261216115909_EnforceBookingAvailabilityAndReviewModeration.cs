using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLySanBong.Migrations
{
    /// <inheritdoc />
    public partial class EnforceBookingAvailabilityAndReviewModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PhieuDatSans_MaSan",
                table: "PhieuDatSans");

            migrationBuilder.AddColumn<string>(
                name: "LyDoAn",
                table: "DanhGias",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TrangThai",
                table: "DanhGias",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Chờ duyệt");

            migrationBuilder.CreateTable(
                name: "BaoCaoDanhGias",
                columns: table => new
                {
                    MaBaoCao = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaDanhGia = table.Column<int>(type: "int", nullable: false),
                    MaNguoiDung = table.Column<int>(type: "int", nullable: false),
                    LyDo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    NgayBaoCao = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BaoCaoDanhGias", x => x.MaBaoCao);
                    table.ForeignKey(
                        name: "FK_BaoCaoDanhGias_DanhGias_MaDanhGia",
                        column: x => x.MaDanhGia,
                        principalTable: "DanhGias",
                        principalColumn: "MaDanhGia",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BaoCaoDanhGias_NguoiDungs_MaNguoiDung",
                        column: x => x.MaNguoiDung,
                        principalTable: "NguoiDungs",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuDatSans_MaSan_NgayDat_GioBatDau_GioKetThuc",
                table: "PhieuDatSans",
                columns: new[] { "MaSan", "NgayDat", "GioBatDau", "GioKetThuc" });

            migrationBuilder.CreateIndex(
                name: "IX_BaoCaoDanhGias_MaDanhGia_MaNguoiDung",
                table: "BaoCaoDanhGias",
                columns: new[] { "MaDanhGia", "MaNguoiDung" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BaoCaoDanhGias_MaNguoiDung",
                table: "BaoCaoDanhGias",
                column: "MaNguoiDung");

            migrationBuilder.Sql("UPDATE [DanhGias] SET [TrangThai] = N'Chờ duyệt';");
            migrationBuilder.Sql(@"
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
");
            migrationBuilder.Sql(@"
UPDATE [LoaiSans]
SET [SoLuongToiDa] = CASE
    WHEN [TenLoaiSan] LIKE N'%11%' THEN 11
    WHEN [TenLoaiSan] LIKE N'%7%' THEN 7
    WHEN [TenLoaiSan] LIKE N'%5%' THEN 5
    ELSE [SoLuongToiDa]
END
WHERE [TenLoaiSan] LIKE N'%11%' OR [TenLoaiSan] LIKE N'%7%' OR [TenLoaiSan] LIKE N'%5%';
");
            migrationBuilder.Sql(@"
UPDATE s
SET s.[TenSan] = N'Sân ' + CONVERT(nvarchar(2), l.[SoLuongToiDa]) + N' người (#' + CONVERT(nvarchar(12), s.[MaSan]) + N')'
FROM [SanBongs] s
INNER JOIN [LoaiSans] l ON l.[MaLoaiSan] = s.[MaLoaiSan]
WHERE LTRIM(RTRIM(s.[TenSan])) IN (N'Sân ok', N'Sân mẹo');
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BaoCaoDanhGias");

            migrationBuilder.DropIndex(
                name: "IX_PhieuDatSans_MaSan_NgayDat_GioBatDau_GioKetThuc",
                table: "PhieuDatSans");

            migrationBuilder.DropColumn(
                name: "LyDoAn",
                table: "DanhGias");

            migrationBuilder.DropColumn(
                name: "TrangThai",
                table: "DanhGias");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuDatSans_MaSan",
                table: "PhieuDatSans",
                column: "MaSan");
        }
    }
}
