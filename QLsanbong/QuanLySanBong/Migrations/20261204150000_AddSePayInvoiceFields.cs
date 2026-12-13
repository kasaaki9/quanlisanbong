using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using QuanLySanBong.Data;

#nullable disable

namespace QuanLySanBong.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261204150000_AddSePayInvoiceFields")]
public partial class AddSePayInvoiceFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SePayReference",
            table: "HoaDons",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SePayTransferCode",
            table: "HoaDons",
            type: "nvarchar(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_HoaDons_SePayTransferCode",
            table: "HoaDons",
            column: "SePayTransferCode",
            unique: true,
            filter: "[SePayTransferCode] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_HoaDons_SePayTransferCode",
            table: "HoaDons");

        migrationBuilder.DropColumn(name: "SePayReference", table: "HoaDons");
        migrationBuilder.DropColumn(name: "SePayTransferCode", table: "HoaDons");
    }
}
