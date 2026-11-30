using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLySanBong.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeAccountLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaNguoiDung",
                table: "NhanViens",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
;WITH EmployeeAccountCandidates AS
(
    SELECT
        employee.MaNhanVien,
        account.MaNguoiDung,
        ROW_NUMBER() OVER (
            PARTITION BY employee.MaNhanVien
            ORDER BY CASE WHEN employee.Email IS NOT NULL AND employee.Email = account.Email THEN 0 ELSE 1 END, account.MaNguoiDung
        ) AS EmployeeChoice,
        ROW_NUMBER() OVER (
            PARTITION BY account.MaNguoiDung
            ORDER BY CASE WHEN employee.Email IS NOT NULL AND employee.Email = account.Email THEN 0 ELSE 1 END, employee.MaNhanVien
        ) AS AccountChoice
    FROM NhanViens AS employee
    INNER JOIN NguoiDungs AS account
        ON (employee.Email IS NOT NULL AND account.Email = employee.Email)
        OR (employee.SoDienThoai IS NOT NULL AND account.SoDienThoai = employee.SoDienThoai)
    INNER JOIN VaiTros AS role ON role.MaVaiTro = account.MaVaiTro
    WHERE employee.MaNguoiDung IS NULL
      AND role.TenVaiTro IN (N'Nhân viên', N'Nhân viên thu ngân')
)
UPDATE employee
SET employee.MaNguoiDung = candidate.MaNguoiDung
FROM NhanViens AS employee
INNER JOIN EmployeeAccountCandidates AS candidate ON candidate.MaNhanVien = employee.MaNhanVien
WHERE candidate.EmployeeChoice = 1 AND candidate.AccountChoice = 1;");

            migrationBuilder.CreateIndex(
                name: "IX_NhanViens_MaNguoiDung",
                table: "NhanViens",
                column: "MaNguoiDung",
                unique: true,
                filter: "[MaNguoiDung] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_NhanViens_NguoiDungs_MaNguoiDung",
                table: "NhanViens",
                column: "MaNguoiDung",
                principalTable: "NguoiDungs",
                principalColumn: "MaNguoiDung",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_NhanViens_NguoiDungs_MaNguoiDung",
                table: "NhanViens");

            migrationBuilder.DropIndex(
                name: "IX_NhanViens_MaNguoiDung",
                table: "NhanViens");

            migrationBuilder.DropColumn(
                name: "MaNguoiDung",
                table: "NhanViens");
        }
    }
}
