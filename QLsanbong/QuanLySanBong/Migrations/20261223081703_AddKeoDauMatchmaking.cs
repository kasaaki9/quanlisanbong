using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLySanBong.Migrations
{
    /// <inheritdoc />
    public partial class AddKeoDauMatchmaking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KeoDaus",
                columns: table => new
                {
                    MaKeo = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNguoiDang = table.Column<int>(type: "int", nullable: false),
                    MaPhieuDatSan = table.Column<int>(type: "int", nullable: true),
                    MaSan = table.Column<int>(type: "int", nullable: false),
                    NgayThiDau = table.Column<DateTime>(type: "date", nullable: false),
                    GioBatDau = table.Column<TimeSpan>(type: "time", nullable: false),
                    GioKetThuc = table.Column<TimeSpan>(type: "time", nullable: false),
                    TenDoiChu = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SoDienThoaiLienHe = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TrinhDo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TiLeChiaTien = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TrangThai = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    MaNguoiNhan = table.Column<int>(type: "int", nullable: true),
                    TenDoiKhach = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SoDienThoaiKhach = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    GhiChuNhanKeo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NgayChot = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KeoDaus", x => x.MaKeo);
                    table.ForeignKey(
                        name: "FK_KeoDaus_NguoiDungs_MaNguoiDang",
                        column: x => x.MaNguoiDang,
                        principalTable: "NguoiDungs",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KeoDaus_NguoiDungs_MaNguoiNhan",
                        column: x => x.MaNguoiNhan,
                        principalTable: "NguoiDungs",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KeoDaus_PhieuDatSans_MaPhieuDatSan",
                        column: x => x.MaPhieuDatSan,
                        principalTable: "PhieuDatSans",
                        principalColumn: "MaPhieu",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KeoDaus_SanBongs_MaSan",
                        column: x => x.MaSan,
                        principalTable: "SanBongs",
                        principalColumn: "MaSan",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KeoDaus_MaNguoiDang",
                table: "KeoDaus",
                column: "MaNguoiDang");

            migrationBuilder.CreateIndex(
                name: "IX_KeoDaus_MaNguoiNhan",
                table: "KeoDaus",
                column: "MaNguoiNhan");

            migrationBuilder.CreateIndex(
                name: "IX_KeoDaus_MaPhieuDatSan",
                table: "KeoDaus",
                column: "MaPhieuDatSan");

            migrationBuilder.CreateIndex(
                name: "IX_KeoDaus_MaSan",
                table: "KeoDaus",
                column: "MaSan");

            migrationBuilder.CreateIndex(
                name: "IX_KeoDaus_TrangThai_NgayThiDau",
                table: "KeoDaus",
                columns: new[] { "TrangThai", "NgayThiDau" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KeoDaus");
        }
    }
}
