using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;

namespace QuanLySanBong.Services;

public sealed record BookingInterval(int Id, TimeSpan Start, TimeSpan End, string Status);

public sealed record BookingPriceBand(int Id, TimeSpan Start, TimeSpan End, decimal HourlyPrice, string? DayType);

public sealed record BookingAvailabilityResult(
    bool IsAvailable,
    string? Error,
    decimal? HourlyPrice,
    decimal? TotalPrice)
{
    public static BookingAvailabilityResult Rejected(string error) => new(false, error, null, null);
}

/// <summary>Shared server-side rules for public, staff, and admin booking writes.</summary>
public sealed class BookingAvailabilityService(AppDbContext db)
{
    private static readonly TimeZoneInfo VietnamTimeZone = FindVietnamTimeZone();

    public const int MinimumDurationMinutes = 30;
    public const int MaximumDurationMinutes = 90;
    public const int DurationStepMinutes = 15;
    public const int StartStepMinutes = 30;
    public const int MinimumLeadTimeMinutes = 60;
    public const int MaxAdvanceBookingDays = 7;

    public static IReadOnlyList<int> AllowedDurations { get; } =
        Enumerable.Range(0, (MaximumDurationMinutes - MinimumDurationMinutes) / DurationStepMinutes + 1)
            .Select(index => MinimumDurationMinutes + index * DurationStepMinutes)
            .ToArray();

    public static DateTimeOffset BusinessNow => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, VietnamTimeZone);
    public static DateTime BusinessToday => BusinessNow.Date;
    public static DateTime BusinessMaxBookingDate => BusinessToday.AddDays(MaxAdvanceBookingDays);

    public async Task<BookingAvailabilityResult> CheckAsync(
        int courtId,
        DateTime date,
        TimeSpan start,
        TimeSpan end,
        int? excludeBookingId = null,
        CancellationToken cancellationToken = default,
        bool enforceLeadTime = true)
    {
        date = date.Date;
        var duration = end - start;
        var minutes = duration.TotalMinutes;
        var now = BusinessNow;
        if (date < now.Date)
            return BookingAvailabilityResult.Rejected("Ngày đặt sân đã qua.");
        if (date > now.Date.AddDays(MaxAdvanceBookingDays))
            return BookingAvailabilityResult.Rejected($"Hệ thống chỉ hỗ trợ đặt sân trước tối đa {MaxAdvanceBookingDays} ngày.");
        if (start < TimeSpan.Zero || end <= start || end >= TimeSpan.FromDays(1))
            return BookingAvailabilityResult.Rejected("Khung giờ không hợp lệ.");
        if (minutes != Math.Truncate(minutes) || !IsDurationAllowed((int)minutes))
            return BookingAvailabilityResult.Rejected("Thời lượng phải từ 30 đến 90 phút, theo bước 15 phút.");
        var slotStart = date.Add(start);
        if (slotStart <= now.DateTime)
            return BookingAvailabilityResult.Rejected("Giờ bắt đầu đã qua. Hãy chọn một giờ trong tương lai.");
        if (enforceLeadTime && slotStart < now.DateTime.AddMinutes(MinimumLeadTimeMinutes))
            return BookingAvailabilityResult.Rejected($"Vui lòng đặt sân trước giờ đá tối thiểu {MinimumLeadTimeMinutes / 60} tiếng.");

        var isActive = await db.SanBongs.AsNoTracking().AnyAsync(
            court => court.MaSan == courtId && court.TrangThai == "Hoạt động", cancellationToken);
        if (!isActive)
            return BookingAvailabilityResult.Rejected("Sân này không còn hoạt động.");

        var rates = await db.BangGias.AsNoTracking()
            .Where(rate => rate.MaSan == courtId)
            .Select(rate => new BookingPriceBand(
                rate.MaGia, rate.GioBatDau, rate.GioKetThuc, rate.GiaTien, rate.LoaiNgay))
            .ToListAsync(cancellationToken);
        if (!TryCalculatePrice(rates, date, start, end, out var totalPrice, out var hourlyPrice, out var priceError))
            return BookingAvailabilityResult.Rejected(priceError ?? "Khung giờ nằm ngoài giờ hoạt động hoặc chưa có bảng giá áp dụng.");

        var reservations = await db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.MaSan == courtId && booking.NgayDat == date &&
                (!excludeBookingId.HasValue || booking.MaPhieu != excludeBookingId.Value))
            .Select(booking => new BookingInterval(booking.MaPhieu, booking.GioBatDau, booking.GioKetThuc, booking.TrangThai))
            .ToListAsync(cancellationToken);
        if (HasConflict(reservations, start, end))
            return BookingAvailabilityResult.Rejected("Sân đã có phiếu chiếm một phần hoặc toàn bộ khoảng giờ này.");

        return new BookingAvailabilityResult(true, null, hourlyPrice, totalPrice);
    }

    /// <summary>
    /// Prices every part of a booking against the rate active during that part. Rate changes
    /// inside a booking are supported; gaps in the opening schedule are rejected.
    /// </summary>
    public static bool TryCalculatePrice(
        IEnumerable<BookingPriceBand> priceBands,
        DateTime date,
        TimeSpan start,
        TimeSpan end,
        out decimal totalPrice,
        out decimal effectiveHourlyPrice,
        out string? error)
    {
        totalPrice = 0;
        effectiveHourlyPrice = 0;
        error = null;

        var duration = end - start;
        var durationMinutes = duration.TotalMinutes;
        if (start < TimeSpan.Zero || end >= TimeSpan.FromDays(1) || end <= start ||
            durationMinutes != Math.Truncate(durationMinutes) || !IsDurationAllowed((int)durationMinutes))
        {
            error = "Khung giờ hoặc thời lượng đặt sân không hợp lệ.";
            return false;
        }

        var dayType = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "Cuối tuần" : "Ngày thường";
        var applicableBands = priceBands
            .Where(band => band.End > band.Start && IsApplicableDay(band.DayType, dayType))
            .ToList();

        var startIsOnGrid = applicableBands.Any(band =>
            start >= band.Start && start < band.End &&
            (start - band.Start).Ticks % TimeSpan.FromMinutes(StartStepMinutes).Ticks == 0);
        if (!startIsOnGrid)
        {
            error = "Giờ bắt đầu cần khớp lịch sân, cách nhau 30 phút.";
            return false;
        }

        var cursor = start;
        while (cursor < end)
        {
            var activeBand = applicableBands
                .Where(band => band.Start <= cursor && band.End > cursor)
                .OrderByDescending(band => band.DayType == dayType)
                .ThenByDescending(band => band.Start)
                .ThenByDescending(band => band.Id)
                .FirstOrDefault();

            if (activeBand == null)
            {
                error = "Khoảng giờ đặt có phần nằm ngoài giờ hoạt động hoặc thiếu bảng giá.";
                totalPrice = 0;
                effectiveHourlyPrice = 0;
                return false;
            }
            if (activeBand.HourlyPrice < 0)
            {
                error = "Bảng giá của sân không hợp lệ. Vui lòng liên hệ quản lý sân.";
                totalPrice = 0;
                effectiveHourlyPrice = 0;
                return false;
            }

            var nextBoundary = applicableBands
                .SelectMany(band => new[] { band.Start, band.End })
                .Where(boundary => boundary > cursor)
                .Append(end)
                .Min();
            var segmentEnd = new[] { end, activeBand.End, nextBoundary }.Min();
            if (segmentEnd <= cursor)
            {
                error = "Không thể xác định liên tục khung giá cho khoảng giờ đã chọn.";
                totalPrice = 0;
                effectiveHourlyPrice = 0;
                return false;
            }

            totalPrice += activeBand.HourlyPrice * (decimal)(segmentEnd - cursor).TotalHours;
            cursor = segmentEnd;
        }

        totalPrice = decimal.Round(totalPrice, 0, MidpointRounding.AwayFromZero);
        effectiveHourlyPrice = totalPrice / (decimal)duration.TotalHours;
        return true;
    }

    public static bool IsDurationAllowed(int minutes) =>
        minutes >= MinimumDurationMinutes && minutes <= MaximumDurationMinutes &&
        (minutes - MinimumDurationMinutes) % DurationStepMinutes == 0;

    public static bool HasConflict(IEnumerable<BookingInterval> bookings, TimeSpan start, TimeSpan end) =>
        bookings.Any(booking => !IsCancelled(booking.Status) &&
            (booking.End <= booking.Start || (start < booking.End && end > booking.Start)));

    public static bool IsCancelled(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return false;
        var normalized = status.Normalize(NormalizationForm.FormD);
        var plainText = new string(normalized
            .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            .ToArray())
            .Replace('đ', 'd')
            .Replace('Đ', 'D');
        return plainText.Contains("huy", StringComparison.OrdinalIgnoreCase) ||
               plainText.Contains("cancel", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsApplicableDay(string? configuredDayType, string requestedDayType) =>
        string.IsNullOrWhiteSpace(configuredDayType) || configuredDayType is "Tất cả" or "Tất cả ngày" || configuredDayType == requestedDayType;

    private static TimeZoneInfo FindVietnamTimeZone()
    {
        foreach (var id in new[] { "SE Asia Standard Time", "Asia/Ho_Chi_Minh" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        return TimeZoneInfo.Local;
    }
}
