using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;

namespace QuanLySanBong.Services;

public static class EmployeeAccountLinkService
{
    public static readonly string[] StaffRoleNames = ["Nhân viên", "Nhân viên thu ngân"];

    public static bool IsStaffRole(string? roleName) => StaffRoleNames.Contains(roleName, StringComparer.OrdinalIgnoreCase);

    public static async Task<NhanVien> EnsureProfileForAccountAsync(AppDbContext db, NguoiDung account, string roleName)
    {
        var employee = await FindForAccountAsync(db, account, tracking: true);
        if (employee == null)
        {
            employee = new NhanVien
            {
                MaNguoiDung = account.MaNguoiDung,
                HoTen = account.HoTen,
                Email = account.Email,
                SoDienThoai = account.SoDienThoai,
                ChucVu = roleName,
                TrangThai = account.TrangThai,
                LyDoKhoa = account.LyDoKhoa
            };
            db.NhanViens.Add(employee);
        }
        else
        {
            employee.MaNguoiDung = account.MaNguoiDung;
            employee.HoTen = account.HoTen;
            employee.Email = account.Email;
            employee.SoDienThoai = account.SoDienThoai;
            employee.ChucVu = roleName;
            employee.TrangThai = account.TrangThai;
            employee.LyDoKhoa = account.LyDoKhoa;
        }

        return employee;
    }

    public static async Task<NhanVien?> FindForAccountAsync(AppDbContext db, NguoiDung account, bool tracking = false)
    {
        IQueryable<NhanVien> employees = db.NhanViens;
        if (!tracking) employees = employees.AsNoTracking();

        var byId = await employees.FirstOrDefaultAsync(x => x.MaNguoiDung == account.MaNguoiDung);
        if (byId != null) return byId;

        NhanVien? match = null;
        if (!string.IsNullOrWhiteSpace(account.Email))
        {
            var byEmail = await employees.Where(x => x.MaNguoiDung == null && x.Email == account.Email).Take(2).ToListAsync();
            if (byEmail.Count == 1) match = byEmail[0];
        }
        if (match == null && !string.IsNullOrWhiteSpace(account.SoDienThoai))
        {
            var byPhone = await employees.Where(x => x.MaNguoiDung == null && x.SoDienThoai == account.SoDienThoai).Take(2).ToListAsync();
            if (byPhone.Count == 1) match = byPhone[0];
        }
        if (match == null && !string.IsNullOrWhiteSpace(account.HoTen))
        {
            var sameName = await employees.Where(x => x.MaNguoiDung == null && x.HoTen == account.HoTen)
                .Take(2).ToListAsync();
            if (sameName.Count == 1) match = sameName[0];
        }

        if (match != null && tracking)
            match.MaNguoiDung = account.MaNguoiDung;
        return match;
    }

    public static async Task LinkEmployeeToExistingAccountAsync(AppDbContext db, NhanVien employee)
    {
        if (employee.MaNguoiDung.HasValue) return;

        var linkedAccountIds = db.NhanViens.Where(x => x.MaNguoiDung.HasValue).Select(x => x.MaNguoiDung!.Value);
        var roleUsers = db.NguoiDungs.Include(x => x.VaiTro)
            .Where(x => StaffRoleNames.Contains(x.VaiTro!.TenVaiTro) && !linkedAccountIds.Contains(x.MaNguoiDung));
        if (!string.IsNullOrWhiteSpace(employee.Email))
        {
            var byEmail = await roleUsers.Where(x => x.Email == employee.Email).Take(2).ToListAsync();
            if (byEmail.Count == 1)
            {
                employee.MaNguoiDung = byEmail[0].MaNguoiDung;
                return;
            }
        }
        if (!string.IsNullOrWhiteSpace(employee.SoDienThoai))
        {
            var byPhone = await roleUsers.Where(x => x.SoDienThoai == employee.SoDienThoai).Take(2).ToListAsync();
            if (byPhone.Count == 1)
                employee.MaNguoiDung = byPhone[0].MaNguoiDung;
        }
    }

    public static async Task SyncAccountFromEmployeeAsync(AppDbContext db, NhanVien employee)
    {
        if (!employee.MaNguoiDung.HasValue) return;

        var account = await db.NguoiDungs.Include(x => x.VaiTro)
            .FirstOrDefaultAsync(x => x.MaNguoiDung == employee.MaNguoiDung.Value);
        if (account == null) return;

        account.HoTen = employee.HoTen;
        account.Email = employee.Email;
        account.SoDienThoai = employee.SoDienThoai;
        account.TrangThai = employee.TrangThai;
        account.LyDoKhoa = employee.LyDoKhoa;

        var desiredRoleName = employee.ChucVu?.Contains("thu ngân", StringComparison.OrdinalIgnoreCase) == true
            ? "Nhân viên thu ngân"
            : "Nhân viên";
        var role = await db.VaiTros.FirstOrDefaultAsync(x => x.TenVaiTro == desiredRoleName);
        if (role != null) account.MaVaiTro = role.MaVaiTro;
    }
}
