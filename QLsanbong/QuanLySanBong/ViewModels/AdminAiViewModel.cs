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
    public BookingAutomationSnapshot Automation { get; set; } = new(
        DateTime.Now, null, false, null, Array.Empty<BookingAutomationActivity>());
}
