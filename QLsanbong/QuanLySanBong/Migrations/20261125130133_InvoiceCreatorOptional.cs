using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLySanBong.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceCreatorOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "MaNhanVienLap",
                table: "HoaDons",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM HoaDons WHERE MaNhanVienLap IS NULL)
                BEGIN
                    DECLARE @FallbackNhanVienId int = (SELECT TOP (1) MaNhanVien FROM NhanViens ORDER BY MaNhanVien);
                    IF @FallbackNhanVienId IS NULL
                        THROW 50001, 'Cannot restore required invoice creator while invoices have no linked employee.', 1;
                    UPDATE HoaDons SET MaNhanVienLap = @FallbackNhanVienId WHERE MaNhanVienLap IS NULL;
                END
                """);
            migrationBuilder.AlterColumn<int>(
                name: "MaNhanVienLap",
                table: "HoaDons",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
