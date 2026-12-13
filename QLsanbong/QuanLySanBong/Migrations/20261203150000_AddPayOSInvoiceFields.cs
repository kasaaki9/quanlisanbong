using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using QuanLySanBong.Data;

#nullable disable

namespace QuanLySanBong.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261203150000_AddPayOSInvoiceFields")]
public partial class AddPayOSInvoiceFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PayOSCheckoutUrl",
            table: "HoaDons",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "PayOSOrderCode",
            table: "HoaDons",
            type: "bigint",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayOSPaymentLinkId",
            table: "HoaDons",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayOSReference",
            table: "HoaDons",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_HoaDons_PayOSOrderCode",
            table: "HoaDons",
            column: "PayOSOrderCode",
            unique: true,
            filter: "[PayOSOrderCode] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_HoaDons_PayOSOrderCode",
            table: "HoaDons");

        migrationBuilder.DropColumn(name: "PayOSCheckoutUrl", table: "HoaDons");
        migrationBuilder.DropColumn(name: "PayOSOrderCode", table: "HoaDons");
        migrationBuilder.DropColumn(name: "PayOSPaymentLinkId", table: "HoaDons");
        migrationBuilder.DropColumn(name: "PayOSReference", table: "HoaDons");
    }
}
