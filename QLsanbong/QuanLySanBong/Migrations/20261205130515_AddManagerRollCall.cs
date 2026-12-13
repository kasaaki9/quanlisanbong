using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLySanBong.Migrations
{
    /// <inheritdoc />
    public partial class AddManagerRollCall : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DiemDanhLuc",
                table: "ChamCongs",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DiemDanhVang",
                table: "ChamCongs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "GhiChuDiemDanh",
                table: "ChamCongs",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaNguoiDiemDanh",
                table: "ChamCongs",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChamCongs_MaNguoiDiemDanh",
                table: "ChamCongs",
                column: "MaNguoiDiemDanh");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChamCongs_RollCallAbsence",
                table: "ChamCongs",
                sql: "[DiemDanhVang] = 0 OR ([GioVao] IS NULL AND [DiemDanhLuc] IS NOT NULL AND [MaNguoiDiemDanh] IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_ChamCongs_NguoiDungs_MaNguoiDiemDanh",
                table: "ChamCongs",
                column: "MaNguoiDiemDanh",
                principalTable: "NguoiDungs",
                principalColumn: "MaNguoiDung",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChamCongs_NguoiDungs_MaNguoiDiemDanh",
                table: "ChamCongs");

            migrationBuilder.DropIndex(
                name: "IX_ChamCongs_MaNguoiDiemDanh",
                table: "ChamCongs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChamCongs_RollCallAbsence",
                table: "ChamCongs");

            migrationBuilder.DropColumn(
                name: "DiemDanhLuc",
                table: "ChamCongs");

            migrationBuilder.DropColumn(
                name: "DiemDanhVang",
                table: "ChamCongs");

            migrationBuilder.DropColumn(
                name: "GhiChuDiemDanh",
                table: "ChamCongs");

            migrationBuilder.DropColumn(
                name: "MaNguoiDiemDanh",
                table: "ChamCongs");
        }
    }
}
