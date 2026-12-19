using QuanLySanBong.Services;

namespace QuanLySanBong.ViewModels;

public sealed class AdminAiViewModel
{
    public DateTime FromDate { get; set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public DateTime ToDate { get; set; } = DateTime.Today;
    public int PendingBookings { get; set; }
    public int BookingsInRange { get; set; }
    public int ConfirmedBookings { get; set; }
    public int CancelledBookings { get; set; }
    public int InvoiceCount { get; set; }
    public decimal PaidRevenue { get; set; }
    public decimal UnpaidAmount { get; set; }
    public decimal PreviousPaidRevenue { get; set; }
    public decimal? RevenueChangePercent { get; set; }
    public int PreviousBookingCount { get; set; }
    public decimal? BookingChangePercent { get; set; }
    public IReadOnlyList<AdminAiRevenuePoint> RevenueTrend { get; set; } = Array.Empty<AdminAiRevenuePoint>();
    public decimal ForecastNext7Days { get; set; }
    public decimal ForecastNext30Days { get; set; }
    public bool HasForecastData { get; set; }
    public IReadOnlyList<AdminAiRevenuePoint> ForecastTrend { get; set; } = Array.Empty<AdminAiRevenuePoint>();
    public IReadOnlyList<AdminAiInsight> BusinessInsights { get; set; } = Array.Empty<AdminAiInsight>();
    public IReadOnlyList<AdminAiAlert> Anomalies { get; set; } = Array.Empty<AdminAiAlert>();
    public IReadOnlyList<AdminAiHourDemand> DemandByHour { get; set; } = Array.Empty<AdminAiHourDemand>();
    public IReadOnlyList<AdminAiCustomerInsight> RepeatCustomers { get; set; } = Array.Empty<AdminAiCustomerInsight>();
    public int UniqueCustomers { get; set; }
    public int RepeatCustomerCount { get; set; }
    public decimal RepeatCustomerRate { get; set; }
    public int RecentReviewCount { get; set; }
    public int LowRatingReviewCount { get; set; }
    public double RecentAverageRating { get; set; }
    public BookingAutomationSnapshot Automation { get; set; } = new(
        DateTime.Now, null, false, null, Array.Empty<BookingAutomationActivity>());
}

public sealed record AdminAiRevenuePoint(string Label, decimal Amount, double FillPercent);
public sealed record AdminAiInsight(string Icon, string Title, string Description, string Tone = "info");
public sealed record AdminAiAlert(string Title, string Description, int Count, string Level);
public sealed record AdminAiHourDemand(string Label, int BookingCount, double SharePercent);
public sealed record AdminAiCustomerInsight(string Name, int BookingCount, int CancelledCount, decimal PaidAmount);

public sealed class AdminAiCopilotRequest
{
    public string Question { get; set; } = string.Empty;
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}
