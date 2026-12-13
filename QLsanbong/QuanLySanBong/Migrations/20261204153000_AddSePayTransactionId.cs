using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using QuanLySanBong.Data;

#nullable disable

namespace QuanLySanBong.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261204153000_AddSePayTransactionId")]
public partial class AddSePayTransactionId : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "SePayTransactionId",
            table: "HoaDons",
            type: "bigint",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_HoaDons_SePayTransactionId",
            table: "HoaDons",
            column: "SePayTransactionId",
            unique: true,
            filter: "[SePayTransactionId] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_HoaDons_SePayTransactionId",
            table: "HoaDons");

        migrationBuilder.DropColumn(name: "SePayTransactionId", table: "HoaDons");
    }
}
