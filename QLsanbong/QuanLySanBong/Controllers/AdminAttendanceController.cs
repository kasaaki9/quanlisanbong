using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Models;

namespace QuanLySanBong.Controllers;

public partial class AdminController
{
    private async Task<string?> ValidateShiftScheduleAsync(LichLam candidate, int? excludeScheduleId = null)
    {
        var shift = await _db.CaLamViecs.AsNoTracking().FirstOrDefaultAsync(x => x.MaCa == candidate.MaCa);
        if (shift == null) return "Hãy chọn một ca làm đang tồn tại.";
        if (shift.MaNhanVien != candidate.MaNhanVien)
            return "Ca làm này thuộc nhân viên khác. Hãy chọn ca được tạo cho đúng nhân viên.";

        var candidateStart = candidate.NgayLam.Date.Add(shift.ThoiGianBatDau);
        var candidateEnd = candidate.NgayLam.Date.Add(shift.ThoiGianKetThuc);
        if (candidateEnd <= candidateStart) candidateEnd = candidateEnd.AddDays(1);

        var nearbySchedules = await _db.LichLams.AsNoTracking()
            .Include(x => x.CaLamViec)
            .Where(x => x.TrangThai && x.MaNhanVien == candidate.MaNhanVien &&
                        x.NgayLam >= candidate.NgayLam.Date.AddDays(-1) &&
                        x.NgayLam < candidate.NgayLam.Date.AddDays(2) &&
                        (!excludeScheduleId.HasValue || x.MaLich != excludeScheduleId.Value))
            .ToListAsync();

        foreach (var existing in nearbySchedules)
        {
            if (existing.CaLamViec == null) continue;
            var existingStart = existing.NgayLam.Date.Add(existing.CaLamViec.ThoiGianBatDau);
            var existingEnd = existing.NgayLam.Date.Add(existing.CaLamViec.ThoiGianKetThuc);
            if (existingEnd <= existingStart) existingEnd = existingEnd.AddDays(1);
            if (candidateStart < existingEnd && candidateEnd > existingStart)
                return $"Nhân viên đã có ca giao với lịch #{existing.MaLich} ({existingStart:dd/MM HH:mm}–{existingEnd:dd/MM HH:mm}).";
        }

        return null;
    }

    private static ChamCong CreateScheduleAttendance(LichLam schedule, CaLamViec shift) => new()
    {
        MaLich = schedule.MaLich,
        NgayLamDuKien = schedule.NgayLam.Date,
        GioBatDauDuKien = shift.ThoiGianBatDau,
        GioKetThucDuKien = shift.ThoiGianKetThuc,
        NgayTao = DateTimeOffset.UtcNow
    };
}
