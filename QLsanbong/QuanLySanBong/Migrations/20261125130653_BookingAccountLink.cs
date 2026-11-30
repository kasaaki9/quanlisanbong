using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLySanBong.Migrations
{
    /// <inheritdoc />
    public partial class BookingAccountLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaNguoiDungDat",
                table: "PhieuDatSans",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhieuDatSans_MaNguoiDungDat",
                table: "PhieuDatSans",
                column: "MaNguoiDungDat");

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuDatSans_NguoiDungs_MaNguoiDungDat",
                table: "PhieuDatSans",
                column: "MaNguoiDungDat",
                principalTable: "NguoiDungs",
                principalColumn: "MaNguoiDung",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PhieuDatSans_NguoiDungs_MaNguoiDungDat",
                table: "PhieuDatSans");

            migrationBuilder.DropIndex(
                name: "IX_PhieuDatSans_MaNguoiDungDat",
                table: "PhieuDatSans");

            migrationBuilder.DropColumn(
                name: "MaNguoiDungDat",
                table: "PhieuDatSans");
        }
    }
}
