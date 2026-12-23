using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Services;

public sealed class TimelineService(AppDbContext db)
{
    private const int StepMinutes = 30;
    private static readonly TimeSpan DefaultOpenTime = TimeSpan.FromHours(6);
    private static readonly TimeSpan DefaultCloseTime = TimeSpan.FromHours(23);

    public async Task<TimelinePageViewModel> BuildAsync(
        DateTime? requestedDate,
        int? soNguoi,
        string? diaDiem,
        bool isAdminView,
        bool isStaff = false,
        bool canStaffOperate = false,
        CancellationToken cancellationToken = default)
    {
        var businessNow = BookingAvailabilityService.BusinessNow;
        var businessToday = businessNow.Date;
        var maxBookingDate = BookingAvailabilityService.BusinessMaxBookingDate;
        var minBookingStart = businessNow.DateTime.AddMinutes(BookingAvailabilityService.MinimumLeadTimeMinutes);

        var selectedDate = requestedDate?.Date ?? businessToday;
        if (!isAdminView)
        {
            if (selectedDate < businessToday) selectedDate = businessToday;
            if (selectedDate > maxBookingDate) selectedDate = maxBookingDate;
        }

        var courtQuery = db.SanBongs.AsNoTracking()
            .Include(s => s.LoaiSan)
            .Include(s => s.BangGias)
            .Where(s => s.TrangThai == "Hoạt động");

        if (soNguoi is 5 or 7 or 11)
            courtQuery = courtQuery.Where(s => s.LoaiSan != null && s.LoaiSan.SoLuongToiDa == soNguoi.Value);

        if (!string.IsNullOrWhiteSpace(diaDiem))
        {
            var pattern = $"%{diaDiem.Trim()}%";
            courtQuery = courtQuery.Where(s => s.DiaChi != null && EF.Functions.Like(s.DiaChi, pattern));
        }

        var courts = await courtQuery
            .OrderBy(s => s.LoaiSan != null ? s.LoaiSan.SoLuongToiDa : 99)
            .ThenBy(s => s.TenSan)
            .ToListAsync(cancellationToken);

        var courtIds = courts.Select(c => c.MaSan).ToList();
        var dayBookings = courtIds.Count == 0
            ? new List<Models.PhieuDatSan>()
            : await db.PhieuDatSans.AsNoTracking()
                .Include(p => p.KhachHang)
                .Include(p => p.HoaDon)
                .Where(p => courtIds.Contains(p.MaSan) && p.NgayDat == selectedDate)
                .ToListAsync(cancellationToken);

        var activeDayBookings = dayBookings
            .Where(p => !string.Equals(p.TrangThai, "Đã hủy", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var dayType = selectedDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "Cuối tuần" : "Ngày thường";

        // Determine timeline start/end window across all matching courts
        var minStart = DefaultOpenTime;
        var maxEnd = DefaultCloseTime;
        var allBandsByCourt = new Dictionary<int, List<BookingPriceBand>>();
        foreach (var court in courts)
        {
            var bands = court.BangGias
                .Where(g => g.GioKetThuc > g.GioBatDau &&
                            (string.IsNullOrWhiteSpace(g.LoaiNgay) ||
                             g.LoaiNgay is "Tất cả" or "Tất cả ngày" ||
                             g.LoaiNgay == dayType))
                .Select(g => new BookingPriceBand(g.MaGia, g.GioBatDau, g.GioKetThuc, g.GiaTien, g.LoaiNgay))
                .ToList();
            allBandsByCourt[court.MaSan] = bands;

            foreach (var band in bands)
            {
                if (band.Start < minStart) minStart = TimeSpan.FromMinutes(Math.Floor(band.Start.TotalMinutes / StepMinutes) * StepMinutes);
                if (band.End > maxEnd) maxEnd = TimeSpan.FromMinutes(Math.Ceiling(band.End.TotalMinutes / StepMinutes) * StepMinutes);
            }
        }
        if (maxEnd > TimeSpan.FromHours(23).Add(TimeSpan.FromMinutes(30)))
            maxEnd = TimeSpan.FromHours(23).Add(TimeSpan.FromMinutes(30));

        var timeSlots = new List<TimeSpan>();
        for (var t = minStart; t < maxEnd; t = t.Add(TimeSpan.FromMinutes(StepMinutes)))
            timeSlots.Add(t);

        var rows = new List<TimelineCourtRowViewModel>();
        var totalOpenCells = 0;
        var totalBookedCells = 0;
        var totalAvailableCells = 0;

        foreach (var court in courts)
        {
            var bands = allBandsByCourt[court.MaSan];
            var courtBookings = activeDayBookings
                .Where(b => b.MaSan == court.MaSan)
                .OrderBy(b => b.GioBatDau)
                .ToList();
            var bookingIntervals = courtBookings
                .Select(b => new BookingInterval(b.MaPhieu, b.GioBatDau, b.GioKetThuc, b.TrangThai))
                .ToList();

            var cells = new List<TimelineCellViewModel>(timeSlots.Count);
            for (var i = 0; i < timeSlots.Count; i++)
            {
                var slotStart = timeSlots[i];
                var slotEnd = slotStart.Add(TimeSpan.FromMinutes(StepMinutes));

                // Check if covered by a booking
                var matchingBooking = courtBookings.FirstOrDefault(b => b.GioBatDau < slotEnd && slotStart < b.GioKetThuc);
                if (matchingBooking != null)
                {
                    totalOpenCells++;
                    totalBookedCells++;

                    var isFirstCoveredSlot = i == 0 || !(matchingBooking.GioBatDau < timeSlots[i - 1].Add(TimeSpan.FromMinutes(StepMinutes)) && timeSlots[i - 1] < matchingBooking.GioKetThuc);
                    if (!isFirstCoveredSlot)
                    {
                        cells.Add(new TimelineCellViewModel
                        {
                            BatDau = slotStart,
                            KetThuc = slotEnd,
                            State = MapBookingState(matchingBooking.TrangThai),
                            HiddenBySpan = true
                        });
                        continue;
                    }

                    // Count consecutive slots covered by this booking
                    var span = 1;
                    while (i + span < timeSlots.Count)
                    {
                        var nextStart = timeSlots[i + span];
                        var nextEnd = nextStart.Add(TimeSpan.FromMinutes(StepMinutes));
                        if (matchingBooking.GioBatDau < nextEnd && nextStart < matchingBooking.GioKetThuc)
                            span++;
                        else
                            break;
                    }

                    cells.Add(new TimelineCellViewModel
                    {
                        BatDau = slotStart,
                        KetThuc = slotEnd,
                        State = MapBookingState(matchingBooking.TrangThai),
                        ColSpan = span,
                        MaPhieu = matchingBooking.MaPhieu,
                        TenKhachHang = isAdminView ? (matchingBooking.KhachHang?.HoTen ?? "Khách vãng lai") : null,
                        SoDienThoaiKhach = isAdminView ? matchingBooking.KhachHang?.SoDienThoai : null,
                        BookingStart = matchingBooking.GioBatDau,
                        BookingEnd = matchingBooking.GioKetThuc,
                        TongTienSan = isAdminView ? matchingBooking.TongTienSan : null,
                        TrangThaiPhieu = matchingBooking.TrangThai,
                        GhiChu = isAdminView ? matchingBooking.GhiChu : null,
                        DaThanhToan = matchingBooking.HoaDon?.TrangThai == true
                    });
                    continue;
                }

                // Empty slot: check if within court's price bands
                var hasAnyPrice = BookingAvailabilityService.TryCalculatePrice(
                    bands, selectedDate, slotStart, slotEnd, out _, out var hourlyPrice, out _);

                if (!hasAnyPrice)
                {
                    cells.Add(new TimelineCellViewModel
                    {
                        BatDau = slotStart,
                        KetThuc = slotEnd,
                        State = "closed"
                    });
                    continue;
                }

                totalOpenCells++;
                var slotStartDateTime = selectedDate.Add(slotStart);
                var isPast = slotStartDateTime <= businessNow.DateTime;
                var isTooSoon = !isPast && slotStartDateTime < minBookingStart;

                if (isPast)
                {
                    cells.Add(new TimelineCellViewModel
                    {
                        BatDau = slotStart,
                        KetThuc = slotEnd,
                        State = "past",
                        GiaGio = hourlyPrice
                    });
                    continue;
                }

                if (isTooSoon)
                {
                    cells.Add(new TimelineCellViewModel
                    {
                        BatDau = slotStart,
                        KetThuc = slotEnd,
                        State = "too-soon",
                        GiaGio = hourlyPrice
                    });
                    continue;
                }

                // Compute available durations (30..90m) starting at this slot
                var durationOptions = new List<TimelineDurationOption>();
                foreach (var mins in BookingAvailabilityService.AllowedDurations)
                {
                    var end = slotStart.Add(TimeSpan.FromMinutes(mins));
                    var okPrice = BookingAvailabilityService.TryCalculatePrice(
                        bands, selectedDate, slotStart, end, out var total, out _, out _);
                    var conflict = BookingAvailabilityService.HasConflict(bookingIntervals, slotStart, end);
                    durationOptions.Add(new TimelineDurationOption
                    {
                        Phut = mins,
                        GioKetThuc = end.ToString(@"hh\:mm"),
                        TongTien = okPrice ? total : 0,
                        KhaDung = okPrice && !conflict
                    });
                }

                var canBookAny = durationOptions.Any(d => d.KhaDung);
                if (canBookAny) totalAvailableCells++;

                cells.Add(new TimelineCellViewModel
                {
                    BatDau = slotStart,
                    KetThuc = slotEnd,
                    State = canBookAny ? "available" : "closed",
                    GiaGio = hourlyPrice,
                    DurationOptions = durationOptions
                });
            }

            rows.Add(new TimelineCourtRowViewModel
            {
                MaSan = court.MaSan,
                TenSan = court.TenSan,
                TenLoaiSan = court.LoaiSan?.TenLoaiSan ?? "Sân bóng",
                SoNguoi = court.LoaiSan?.SoLuongToiDa ?? 0,
                DiaChi = string.IsNullOrWhiteSpace(court.DiaChi) ? "Chưa cập nhật" : court.DiaChi,
                GiaTu = court.BangGias.Select(g => (decimal?)g.GiaTien).Min(),
                Cells = cells
            });
        }

        var occupancy = totalOpenCells == 0
            ? 0
            : (int)Math.Round(totalBookedCells * 100.0 / totalOpenCells);

        return new TimelinePageViewModel
        {
            NgayChon = selectedDate,
            NgayToiThieu = businessToday,
            NgayToiDa = maxBookingDate,
            SoNguoi = soNguoi is 5 or 7 or 11 ? soNguoi : null,
            DiaDiem = diaDiem,
            DiaDiemOptions = TinhThanhVietNam.DanhSach,
            IsAdminView = isAdminView,
            IsStaff = isStaff,
            CanStaffOperate = canStaffOperate,
            TimeSlots = timeSlots,
            Courts = rows,
            TotalActiveCourts = rows.Count,
            TotalBookingsInDay = activeDayBookings.Count,
            PendingBookingsInDay = activeDayBookings.Count(b => b.TrangThai == "Chờ xác nhận"),
            AvailableSlotCount = totalAvailableCells,
            OccupancyPercent = occupancy
        };
    }

    private static string MapBookingState(string status) => status switch
    {
        "Chờ xác nhận" => "pending",
        "Đã hoàn thành" => "completed",
        _ => "confirmed"
    };
}
