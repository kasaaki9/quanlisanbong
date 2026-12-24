using NUnit.Framework;
using QuanLySanBong.Services;
using QuanLySanBong.Utilities;

namespace QuanLySanBong.Tests;

[TestFixture]
public class BookingAvailabilityServiceTests
{
    [TestCase(30, true)]
    [TestCase(45, true)]
    [TestCase(60, true)]
    [TestCase(75, true)]
    [TestCase(90, true)]
    [TestCase(15, false)]
    [TestCase(50, false)]
    [TestCase(120, false)]
    [TestCase(0, false)]
    public void IsDurationAllowed_ValidatesStepAndRange(int minutes, bool expected)
    {
        Assert.That(BookingAvailabilityService.IsDurationAllowed(minutes), Is.EqualTo(expected));
    }

    [Test]
    public void TryCalculatePrice_SingleBand_CalculatesExactHourlyProportion()
    {
        var bands = new[]
        {
            new BookingPriceBand(1, new TimeSpan(6, 0, 0), new TimeSpan(16, 0, 0), 200_000m, "Tất cả ngày"),
            new BookingPriceBand(2, new TimeSpan(16, 0, 0), new TimeSpan(23, 0, 0), 320_000m, "Tất cả ngày")
        };

        var ok = BookingAvailabilityService.TryCalculatePrice(
            bands,
            new DateTime(2026, 12, 25),
            new TimeSpan(18, 0, 0),
            new TimeSpan(19, 30, 0),
            out var total,
            out var hourly,
            out var error);

        Assert.That(ok, Is.True);
        Assert.That(error, Is.Null);
        Assert.That(hourly, Is.EqualTo(320_000m));
        Assert.That(total, Is.EqualTo(480_000m));
    }

    [Test]
    public void TryCalculatePrice_CrossesTwoPriceBands_SplitsProRata()
    {
        var bands = new[]
        {
            new BookingPriceBand(1, new TimeSpan(6, 0, 0), new TimeSpan(16, 0, 0), 200_000m, "Tất cả ngày"),
            new BookingPriceBand(2, new TimeSpan(16, 0, 0), new TimeSpan(23, 0, 0), 320_000m, "Tất cả ngày")
        };

        // 15:30 - 16:30 => 30p @ 200k (100k) + 30p @ 320k (160k) = 260k
        var ok = BookingAvailabilityService.TryCalculatePrice(
            bands,
            new DateTime(2026, 12, 25),
            new TimeSpan(15, 30, 0),
            new TimeSpan(16, 30, 0),
            out var total,
            out _,
            out var error);

        Assert.That(ok, Is.True);
        Assert.That(error, Is.Null);
        Assert.That(total, Is.EqualTo(260_000m));
    }

    [Test]
    public void TryCalculatePrice_OutsideOperatingHours_ReturnsFalse()
    {
        var bands = new[]
        {
            new BookingPriceBand(1, new TimeSpan(6, 0, 0), new TimeSpan(22, 0, 0), 250_000m, "Tất cả ngày")
        };

        var ok = BookingAvailabilityService.TryCalculatePrice(
            bands,
            new DateTime(2026, 12, 25),
            new TimeSpan(21, 30, 0),
            new TimeSpan(22, 30, 0),
            out _,
            out _,
            out var error);

        Assert.That(ok, Is.False);
        Assert.That(error, Is.Not.Null.And.Not.Empty);
    }

    [Test]
    public void HasConflict_IgnoresCancelledBookings_DetectsOverlap()
    {
        var existing = new[]
        {
            new BookingInterval(1, new TimeSpan(18, 0, 0), new TimeSpan(19, 0, 0), "Đã hủy"),
            new BookingInterval(2, new TimeSpan(19, 0, 0), new TimeSpan(20, 30, 0), "Đã xác nhận")
        };

        // 18:00 - 19:00 only overlaps cancelled booking -> no conflict
        Assert.That(BookingAvailabilityService.HasConflict(existing, new TimeSpan(18, 0, 0), new TimeSpan(19, 0, 0)), Is.False);

        // 20:00 - 21:00 overlaps confirmed booking 19:00-20:30 -> conflict
        Assert.That(BookingAvailabilityService.HasConflict(existing, new TimeSpan(20, 0, 0), new TimeSpan(21, 0, 0)), Is.True);

        // 20:30 - 21:30 adjacent to 19:00-20:30 -> no conflict
        Assert.That(BookingAvailabilityService.HasConflict(existing, new TimeSpan(20, 30, 0), new TimeSpan(21, 30, 0)), Is.False);
    }

    [Test]
    public void MoneyFormat_FormatsVndCorrectly()
    {
        Assert.That(MoneyFormat.Vnd(350_000m), Is.EqualTo("350.000"));
        Assert.That(MoneyFormat.Vnd(1_250_000m), Is.EqualTo("1.250.000"));
    }
}
