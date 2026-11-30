using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using QuanLySanBong.Data;

#nullable disable

namespace QuanLySanBong.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261126170000_AddActivityAudit")]
public partial class AddActivityAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>(
            name: "MaLoaiTT",
            table: "LichSus",
            type: "int",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "int");

        migrationBuilder.AddColumn<int>(name: "MaSan", table: "LichSus", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(name: "MaPhieu", table: "LichSus", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(name: "MaHoaDon", table: "LichSus", type: "int", nullable: true);

        migrationBuilder.CreateIndex(name: "IX_LichSus_MaSan", table: "LichSus", column: "MaSan");
        migrationBuilder.CreateIndex(name: "IX_LichSus_MaPhieu", table: "LichSus", column: "MaPhieu");
        migrationBuilder.CreateIndex(name: "IX_LichSus_MaHoaDon", table: "LichSus", column: "MaHoaDon");

        migrationBuilder.AddForeignKey(
            name: "FK_LichSus_SanBongs_MaSan",
            table: "LichSus",
            column: "MaSan",
            principalTable: "SanBongs",
            principalColumn: "MaSan",
            onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddForeignKey(
            name: "FK_LichSus_PhieuDatSans_MaPhieu",
            table: "LichSus",
            column: "MaPhieu",
            principalTable: "PhieuDatSans",
            principalColumn: "MaPhieu",
            onDelete: ReferentialAction.Restrict);
        migrationBuilder.AddForeignKey(
            name: "FK_LichSus_HoaDons_MaHoaDon",
            table: "LichSus",
            column: "MaHoaDon",
            principalTable: "HoaDons",
            principalColumn: "MaHoaDon",
            onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_LichSus_SanBongs_MaSan", table: "LichSus");
        migrationBuilder.DropForeignKey(name: "FK_LichSus_PhieuDatSans_MaPhieu", table: "LichSus");
        migrationBuilder.DropForeignKey(name: "FK_LichSus_HoaDons_MaHoaDon", table: "LichSus");
        migrationBuilder.DropIndex(name: "IX_LichSus_MaSan", table: "LichSus");
        migrationBuilder.DropIndex(name: "IX_LichSus_MaPhieu", table: "LichSus");
        migrationBuilder.DropIndex(name: "IX_LichSus_MaHoaDon", table: "LichSus");
        migrationBuilder.DropColumn(name: "MaSan", table: "LichSus");
        migrationBuilder.DropColumn(name: "MaPhieu", table: "LichSus");
        migrationBuilder.DropColumn(name: "MaHoaDon", table: "LichSus");

        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM LichSus WHERE MaLoaiTT IS NULL) AND NOT EXISTS (SELECT 1 FROM LoaiThanhToans) INSERT INTO LoaiThanhToans (TenLoaiTT) VALUES (N'Hệ thống'); UPDATE LichSus SET MaLoaiTT = (SELECT MIN(MaLoaiTT) FROM LoaiThanhToans) WHERE MaLoaiTT IS NULL;");
        migrationBuilder.AlterColumn<int>(
            name: "MaLoaiTT",
            table: "LichSus",
            type: "int",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "int",
            oldNullable: true);
    }
}
