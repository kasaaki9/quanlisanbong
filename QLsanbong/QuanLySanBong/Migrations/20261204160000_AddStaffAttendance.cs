using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLySanBong.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChamCongs",
                columns: table => new
                {
                    MaChamCong = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaLich = table.Column<int>(type: "int", nullable: false),
                    NgayLamDuKien = table.Column<DateTime>(type: "date", nullable: false),
                    GioBatDauDuKien = table.Column<TimeSpan>(type: "time", nullable: false),
                    GioKetThucDuKien = table.Column<TimeSpan>(type: "time", nullable: false),
                    GioVao = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    GioRa = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PhutTangCaYeuCau = table.Column<int>(type: "int", nullable: false),
                    PhutTangCaDuyet = table.Column<int>(type: "int", nullable: true),
                    TrangThaiTangCa = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LyDoTangCa = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    GhiChuQuanLy = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MaNguoiDuyetTangCa = table.Column<int>(type: "int", nullable: true),
                    DuyetTangCaLuc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MaNguoiChinhSua = table.Column<int>(type: "int", nullable: true),
                    GhiChuChinhSua = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChinhSuaLuc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChamCongs", x => x.MaChamCong);
                    table.CheckConstraint("CK_ChamCongs_ClockOrder", "[GioVao] IS NULL OR [GioRa] IS NULL OR [GioRa] >= [GioVao]");
                    table.CheckConstraint("CK_ChamCongs_OvertimeMinutes", "[PhutTangCaYeuCau] >= 0 AND ([PhutTangCaDuyet] IS NULL OR ([PhutTangCaDuyet] >= 0 AND [PhutTangCaDuyet] <= [PhutTangCaYeuCau]))");
                    table.ForeignKey(
                        name: "FK_ChamCongs_LichLams_MaLich",
                        column: x => x.MaLich,
                        principalTable: "LichLams",
                        principalColumn: "MaLich",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChamCongs_NguoiDungs_MaNguoiChinhSua",
                        column: x => x.MaNguoiChinhSua,
                        principalTable: "NguoiDungs",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChamCongs_NguoiDungs_MaNguoiDuyetTangCa",
                        column: x => x.MaNguoiDuyetTangCa,
                        principalTable: "NguoiDungs",
                        principalColumn: "MaNguoiDung",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChamCongs_MaLich",
                table: "ChamCongs",
                column: "MaLich",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChamCongs_MaNguoiChinhSua",
                table: "ChamCongs",
                column: "MaNguoiChinhSua");

            migrationBuilder.CreateIndex(
                name: "IX_ChamCongs_MaNguoiDuyetTangCa",
                table: "ChamCongs",
                column: "MaNguoiDuyetTangCa");

            migrationBuilder.Sql("""
                INSERT INTO [ChamCongs]
                    ([MaLich], [NgayLamDuKien], [GioBatDauDuKien], [GioKetThucDuKien], [PhutTangCaYeuCau], [TrangThaiTangCa], [NgayTao])
                SELECT schedule.[MaLich], schedule.[NgayLam], shift.[ThoiGianBatDau], shift.[ThoiGianKetThuc], 0, N'None', SYSDATETIMEOFFSET()
                FROM [LichLams] AS schedule
                INNER JOIN [CaLamViecs] AS shift ON shift.[MaCa] = schedule.[MaCa];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChamCongs");
        }
    }
}
