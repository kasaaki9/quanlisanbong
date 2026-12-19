using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.ViewModels;
using QuanLySanBong.Utilities;

namespace QuanLySanBong.Services;

/// <summary>Builds bounded, read-only operational metrics for the admin AI workspace.</summary>
public sealed class AdminAiAnalyticsService(AppDbContext db)
{
    private const string Pending = "Chờ xác nhận";
    private const string Confirmed = "Đã xác nhận";
    private const string Completed = "Đã hoàn thành";
    private const string Cancelled = "Đã hủy";

    public async Task PopulateAsync(AdminAiViewModel model, CancellationToken cancellationToken)
    {
        var start = model.FromDate.Date;
        var endExclusive = model.ToDate.Date.AddDays(1);
        var periodDays = Math.Max(1, (endExclusive - start).Days);
        var today = DateTime.Today;
        var now = DateTime.Now;
        var bookings = db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.NgayDat >= start && booking.NgayDat < endExclusive);
        var invoices = db.HoaDons.AsNoTracking()
            .Where(invoice => invoice.NgayLap >= start && invoice.NgayLap < endExclusive);

        model.PendingBookings = await db.PhieuDatSans.AsNoTracking()
            .CountAsync(booking => booking.TrangThai == Pending, cancellationToken);
        model.BookingsInRange = await bookings.CountAsync(cancellationToken);
        model.ConfirmedBookings = await bookings.CountAsync(booking =>
            booking.TrangThai == Confirmed || booking.TrangThai == Completed, cancellationToken);
        model.CancelledBookings = await bookings.CountAsync(booking => booking.TrangThai == Cancelled, cancellationToken);

        var invoiceRows = await invoices
            .Select(invoice => new
            {
                invoice.MaHoaDon,
                invoice.NgayLap,
                invoice.TongTienSan,
                invoice.TongTienDichVu,
                invoice.TongCong,
                invoice.TrangThai
            })
            .ToListAsync(cancellationToken);
        model.InvoiceCount = invoiceRows.Count;
        model.PaidRevenue = invoiceRows.Where(invoice => invoice.TrangThai).Sum(invoice => invoice.TongCong);
        model.UnpaidAmount = invoiceRows.Where(invoice => !invoice.TrangThai).Sum(invoice => invoice.TongCong);

        var previousStart = start.AddDays(-periodDays);
        model.PreviousBookingCount = await db.PhieuDatSans.AsNoTracking()
            .CountAsync(booking => booking.NgayDat >= previousStart && booking.NgayDat < start, cancellationToken);
        if (model.PreviousBookingCount > 0)
            model.BookingChangePercent = decimal.Round((model.BookingsInRange - model.PreviousBookingCount) * 100m / model.PreviousBookingCount, 1);

        model.PreviousPaidRevenue = await db.HoaDons.AsNoTracking()
            .Where(invoice => invoice.TrangThai && invoice.NgayLap >= previousStart && invoice.NgayLap < start)
            .SumAsync(invoice => (decimal?)invoice.TongCong, cancellationToken) ?? 0m;
        if (model.PreviousPaidRevenue > 0)
            model.RevenueChangePercent = decimal.Round((model.PaidRevenue - model.PreviousPaidRevenue) * 100m / model.PreviousPaidRevenue, 1);

        var groupByMonth = periodDays > 45;
        var revenueGroups = invoiceRows.Where(invoice => invoice.TrangThai)
            .GroupBy(invoice => groupByMonth
                ? new DateTime(invoice.NgayLap.Year, invoice.NgayLap.Month, 1)
                : invoice.NgayLap.Date)
            .ToDictionary(group => group.Key, group => group.Sum(invoice => invoice.TongCong));
        var groupKeys = groupByMonth
            ? Enumerable.Range(0, 13)
                .Select(offset => new DateTime(start.Year, start.Month, 1).AddMonths(offset))
                .Where(date => date < endExclusive && date.AddMonths(1) > start)
                .ToList()
            : Enumerable.Range(0, periodDays).Select(offset => start.AddDays(offset)).ToList();
        var trendAmounts = groupKeys.Select(date => revenueGroups.GetValueOrDefault(date)).ToList();
        var maxTrend = trendAmounts.DefaultIfEmpty(0m).Max();
        model.RevenueTrend = groupKeys.Select((date, index) => new AdminAiRevenuePoint(
            groupByMonth ? date.ToString("MM/yy") : date.ToString("dd/MM"),
            trendAmounts[index],
            maxTrend <= 0 ? 4 : Math.Max(6, (double)(trendAmounts[index] / maxTrend * 100m))))
            .ToList();

        await BuildForecastAsync(model, today, cancellationToken);
        await BuildDemandAndCustomerInsightsAsync(model, today, cancellationToken);
        await BuildAnomaliesAsync(model, invoices, bookings, now, cancellationToken);
        BuildBusinessInsights(model);
    }

    public static string BuildCopilotContext(AdminAiViewModel model)
    {
        var trend = model.RevenueChangePercent switch
        {
            null => "Chưa có doanh thu kỳ trước để so sánh.",
            > 0 => $"Doanh thu đã thanh toán tăng {model.RevenueChangePercent.Value:0.0}% so với kỳ liền trước cùng độ dài.",
            < 0 => $"Doanh thu đã thanh toán giảm {Math.Abs(model.RevenueChangePercent.Value):0.0}% so với kỳ liền trước cùng độ dài.",
            _ => "Doanh thu đã thanh toán không đổi so với kỳ liền trước cùng độ dài."
        };
        var bestHour = model.DemandByHour.OrderByDescending(hour => hour.BookingCount).FirstOrDefault();
        var bestCustomer = model.RepeatCustomers.FirstOrDefault();
        return string.Join("\n", new[]
        {
            $"Kỳ xem: {model.FromDate:dd/MM/yyyy} đến {model.ToDate:dd/MM/yyyy}.",
            $"Doanh thu đã thanh toán: {MoneyFormat.Vnd(model.PaidRevenue)} đồng; kỳ trước: {MoneyFormat.Vnd(model.PreviousPaidRevenue)} đồng. {trend}",
            $"Số phiếu kỳ này: {model.BookingsInRange}; kỳ trước: {model.PreviousBookingCount}; thay đổi: {(model.BookingChangePercent is null ? "chưa đủ dữ liệu so sánh" : $"{model.BookingChangePercent:+0.0;-0.0;0.0}%") }.",
            $"Dự báo theo trung bình 8 tuần gần nhất: 7 ngày {MoneyFormat.Vnd(model.ForecastNext7Days)} đồng; 30 ngày {MoneyFormat.Vnd(model.ForecastNext30Days)} đồng. Có dữ liệu dự báo: {(model.HasForecastData ? "có" : "chưa đủ") }.",
            $"Phiếu đặt trong kỳ: {model.BookingsInRange}; đã xác nhận/hoàn thành: {model.ConfirmedBookings}; đã hủy: {model.CancelledBookings}; đang chờ: {model.PendingBookings}.",
            $"Hóa đơn trong kỳ: {model.InvoiceCount}; chưa thanh toán: {MoneyFormat.Vnd(model.UnpaidAmount)} đồng.",
            $"Khung giờ có nhiều lượt đặt nhất trong 90 ngày: {bestHour?.Label ?? "chưa có dữ liệu"} ({bestHour?.BookingCount ?? 0} lượt).",
            $"Khách có lượt đặt nhiều nhất trong 90 ngày: {(bestCustomer == null ? "chưa có dữ liệu" : $"{bestCustomer.BookingCount} lượt, doanh thu đã trả {MoneyFormat.Vnd(bestCustomer.PaidAmount)} đồng")}.",
            $"Đánh giá 90 ngày: {model.RecentReviewCount} lượt, trung bình {model.RecentAverageRating:0.0}/5, trong đó {model.LowRatingReviewCount} đánh giá 1–2 sao.",
            "Đây là số liệu tổng hợp đã truy vấn sẵn; không có tên, email, số điện thoại hoặc nội dung giao dịch cá nhân."
        });
    }

    private async Task BuildForecastAsync(AdminAiViewModel model, DateTime today, CancellationToken cancellationToken)
    {
        const int historyDays = 56;
        var from = today.AddDays(-historyDays);
        var history = await db.HoaDons.AsNoTracking()
            .Where(invoice => invoice.TrangThai && invoice.NgayLap >= from && invoice.NgayLap < today.AddDays(1))
            .Select(invoice => new { Day = invoice.NgayLap.Date, invoice.TongCong })
            .ToListAsync(cancellationToken);
        model.HasForecastData = history.Count > 0;
        if (!model.HasForecastData)
        {
            model.ForecastTrend = Array.Empty<AdminAiRevenuePoint>();
            return;
        }

        var revenueByDay = history.GroupBy(item => item.Day.Date)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.TongCong));
        var weekdayAverages = Enum.GetValues<DayOfWeek>().ToDictionary(
            day => day,
            day => Enumerable.Range(0, historyDays)
                .Select(offset => from.AddDays(offset))
                .Where(date => date.DayOfWeek == day)
                .Select(date => revenueByDay.GetValueOrDefault(date.Date))
                .DefaultIfEmpty(0m)
                .Average());

        var next7 = Enumerable.Range(1, 7)
            .Select(offset => (Date: today.AddDays(offset), Amount: weekdayAverages[today.AddDays(offset).DayOfWeek]))
            .ToList();
        var next30 = Enumerable.Range(1, 30)
            .Sum(offset => weekdayAverages[today.AddDays(offset).DayOfWeek]);
        model.ForecastNext7Days = next7.Sum(day => day.Amount);
        model.ForecastNext30Days = next30;
        var max = next7.Select(day => day.Amount).DefaultIfEmpty(0m).Max();
        model.ForecastTrend = next7.Select(day => new AdminAiRevenuePoint(
            day.Date.ToString("dd/MM"), day.Amount,
            max <= 0 ? 4 : Math.Max(6, (double)(day.Amount / max * 100m))))
            .ToList();
    }

    private async Task BuildDemandAndCustomerInsightsAsync(AdminAiViewModel model, DateTime today, CancellationToken cancellationToken)
    {
        var lookback = today.AddDays(-90);
        var activeBookings = await db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.NgayDat >= lookback && booking.NgayDat < today.AddDays(1) &&
                              (booking.TrangThai == Confirmed || booking.TrangThai == Completed))
            .Select(booking => booking.GioBatDau)
            .ToListAsync(cancellationToken);
        var hourlyCounts = Enumerable.Range(6, 17)
            .Select(hour => new { Hour = hour, Count = activeBookings.Count(time => (int)time.TotalHours == hour) })
            .ToList();
        var maxHourly = hourlyCounts.Max(item => item.Count);
        model.DemandByHour = hourlyCounts
            .Select(item => new AdminAiHourDemand(
                $"{item.Hour:00}:00–{item.Hour + 1:00}:00",
                item.Count,
                maxHourly == 0 ? 0 : Math.Round(item.Count * 100d / maxHourly, 1)))
            .ToList();

        var customerBookings = await db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.NgayDat >= lookback && booking.NgayDat < today.AddDays(1))
            .Select(booking => new
            {
                booking.MaKhachHang,
                Name = booking.KhachHang == null ? "Khách hàng" : booking.KhachHang.HoTen,
                booking.TrangThai,
                IsCompletedBooking = booking.TrangThai == Confirmed || booking.TrangThai == Completed,
                PaidAmount = booking.HoaDon != null && booking.HoaDon.TrangThai ? booking.HoaDon.TongCong : 0m
            })
            .ToListAsync(cancellationToken);
        var customerGroups = customerBookings.GroupBy(booking => booking.MaKhachHang)
            .Select(group => new AdminAiCustomerInsight(
                group.First().Name,
                group.Count(booking => booking.IsCompletedBooking),
                group.Count(booking => booking.TrangThai == Cancelled),
                group.Sum(booking => booking.PaidAmount)))
            .OrderByDescending(customer => customer.BookingCount)
            .ThenByDescending(customer => customer.PaidAmount)
            .ToList();
        var customersWithCompletedBookings = customerGroups.Where(customer => customer.BookingCount > 0).ToList();
        model.UniqueCustomers = customersWithCompletedBookings.Count;
        model.RepeatCustomerCount = customersWithCompletedBookings.Count(customer => customer.BookingCount >= 2);
        model.RepeatCustomerRate = model.UniqueCustomers == 0
            ? 0
            : decimal.Round(model.RepeatCustomerCount * 100m / model.UniqueCustomers, 1);
        model.RepeatCustomers = customersWithCompletedBookings.Where(customer => customer.BookingCount >= 2).Take(5).ToList();

        var reviews = await db.DanhGias.AsNoTracking()
            .Where(review => review.NgayDanhGia >= lookback && review.NgayDanhGia < today.AddDays(1))
            .Select(review => review.SoSao)
            .ToListAsync(cancellationToken);
        model.RecentReviewCount = reviews.Count;
        model.LowRatingReviewCount = reviews.Count(rating => rating <= 2);
        model.RecentAverageRating = reviews.Count == 0 ? 0 : reviews.Average();
    }

    private async Task BuildAnomaliesAsync(
        AdminAiViewModel model,
        IQueryable<HoaDon> invoices,
        IQueryable<PhieuDatSan> bookings,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var alerts = new List<AdminAiAlert>();
        var totalMismatches = await invoices.CountAsync(invoice =>
            invoice.TongCong < 0 || invoice.TongTienSan < 0 || invoice.TongTienDichVu < 0 ||
            invoice.TongCong != invoice.TongTienSan + invoice.TongTienDichVu, cancellationToken);
        if (totalMismatches > 0)
            alerts.Add(new("Tổng hóa đơn không khớp", "Tổng cộng khác tiền sân cộng tiền dịch vụ hoặc có khoản âm.", totalMismatches, "danger"));

        var detailedInvoices = await invoices
            .Where(invoice => invoice.ChiTietHoaDons.Any())
            .Select(invoice => new
            {
                invoice.MaHoaDon,
                invoice.TongTienDichVu,
                DetailTotal = invoice.ChiTietHoaDons.Sum(detail => detail.ThanhTien)
            })
            .ToListAsync(cancellationToken);
        var detailMismatchCount = detailedInvoices.Count(invoice => invoice.TongTienDichVu != invoice.DetailTotal);
        if (detailMismatchCount > 0)
            alerts.Add(new("Chi tiết dịch vụ lệch hóa đơn", "Tổng dòng chi tiết dịch vụ khác số tiền dịch vụ trên hóa đơn.", detailMismatchCount, "danger"));

        if (model.PreviousBookingCount >= 5 && model.BookingsInRange >= model.PreviousBookingCount * 2)
            alerts.Add(new("Số lượt đặt tăng đột biến", $"Kỳ này có {model.BookingsInRange} phiếu, ít nhất gấp đôi {model.PreviousBookingCount} phiếu của kỳ liền trước cùng độ dài.", model.BookingsInRange, "warning"));

        if (model.RevenueChangePercent is { } revenueChange && Math.Abs(revenueChange) >= 50m)
            alerts.Add(new("Doanh thu biến động mạnh", $"Doanh thu đã thanh toán thay đổi {revenueChange:+0.0;-0.0;0.0}% so với kỳ liền trước cùng độ dài.", model.InvoiceCount, "warning"));

        var bankTransferMismatchCount = await invoices.CountAsync(invoice =>
            invoice.PhuongThucThanhToan == "Chuyển khoản" &&
            ((invoice.TrangThai && invoice.SePayTransactionId == null) ||
             (!invoice.TrangThai && invoice.SePayTransactionId != null)), cancellationToken);
        if (bankTransferMismatchCount > 0)
            alerts.Add(new("Trạng thái chuyển khoản cần đối soát", "Có hóa đơn chuyển khoản đã đánh dấu thanh toán nhưng thiếu mã giao dịch SePay, hoặc lưu mã giao dịch nhưng chưa đánh dấu đã trả.", bankTransferMismatchCount, "warning"));

        var stalePending = await bookings
            .Where(booking => booking.TrangThai == Pending && booking.NgayTao < now.AddMinutes(-5))
            .CountAsync(cancellationToken);
        if (stalePending > 0)
            alerts.Add(new("Phiếu chờ xử lý lâu", "Phiếu vẫn chờ xác nhận quá 5 phút; hãy kiểm tra tác vụ tự động hoặc lỗi cơ sở dữ liệu.", stalePending, "warning"));

        if (model.BookingsInRange >= 5)
        {
            var cancelRate = model.CancelledBookings * 100m / model.BookingsInRange;
            if (cancelRate >= 35m)
                alerts.Add(new("Tỷ lệ hủy cao", $"{cancelRate:0.#}% phiếu trong kỳ đã hủy; nên kiểm tra khung giờ, giá và lý do hủy.", model.CancelledBookings, "warning"));
        }

        var missingInvoices = await db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.NgayDat >= model.FromDate.Date && booking.NgayDat < model.ToDate.Date.AddDays(1) &&
                              (booking.TrangThai == Confirmed || booking.TrangThai == Completed) && booking.HoaDon == null)
            .CountAsync(cancellationToken);
        if (missingInvoices > 0)
            alerts.Add(new("Phiếu đã nhận chưa có hóa đơn", "Phiếu đã xác nhận/hoàn thành nhưng chưa liên kết hóa đơn.", missingInvoices, "danger"));

        var oldUnpaidRows = await db.HoaDons.AsNoTracking()
            .Where(invoice => !invoice.TrangThai && invoice.PhieuDatSan != null)
            .OrderByDescending(invoice => invoice.NgayLap)
            .Take(1000)
            .Select(invoice => new
            {
                invoice.MaHoaDon,
                BookingDate = invoice.PhieuDatSan!.NgayDat,
                EndTime = invoice.PhieuDatSan.GioKetThuc
            })
            .ToListAsync(cancellationToken);
        var overdueCount = oldUnpaidRows.Count(invoice =>
            invoice.BookingDate.Date.Add(invoice.EndTime) < now.AddHours(-24));
        if (overdueCount > 0)
            alerts.Add(new("Hóa đơn quá hạn chưa thanh toán", "Hóa đơn còn mở hơn 24 giờ sau giờ kết thúc sân.", overdueCount, "warning"));

        if (alerts.Count == 0)
            alerts.Add(new("Chưa phát hiện sai lệch từ dữ liệu hiện có", "Đã kiểm tra tổng hóa đơn, phiếu chờ, hóa đơn liên kết và tỷ lệ hủy trong kỳ.", 0, "success"));
        model.Anomalies = alerts;
    }

    private static void BuildBusinessInsights(AdminAiViewModel model)
    {
        var insights = new List<AdminAiInsight>();
        if (model.RevenueChangePercent is { } change)
        {
            var trend = change >= 0 ? "tăng" : "giảm";
            insights.Add(new("bi-graph-up-arrow", $"Doanh thu {trend} {Math.Abs(change):0.#}%",
                $"Kỳ này thu {MoneyFormat.Vnd(model.PaidRevenue)} đ; kỳ liền trước cùng số ngày thu {MoneyFormat.Vnd(model.PreviousPaidRevenue)} đ.",
                change >= 0 ? "success" : "warning"));
        }
        else
        {
            insights.Add(new("bi-info-circle", "Chưa đủ kỳ trước để so sánh",
                "Chọn một khoảng ngày có dữ liệu ở cả kỳ này và kỳ liền trước để xem xu hướng doanh thu."));
        }

        if (model.BookingsInRange > 0)
        {
            var cancellationRate = model.CancelledBookings * 100m / model.BookingsInRange;
            insights.Add(new("bi-calendar-x", $"Tỷ lệ hủy {cancellationRate:0.#}%",
                $"Có {model.CancelledBookings} trên {model.BookingsInRange} phiếu bị hủy trong kỳ.",
                cancellationRate >= 25 ? "warning" : "info"));

            if (model.BookingChangePercent is { } bookingChange)
                insights.Add(new("bi-calendar2-week", $"Lượt đặt {(bookingChange >= 0 ? "tăng" : "giảm")} {Math.Abs(bookingChange):0.#}%",
                    $"Kỳ này có {model.BookingsInRange} phiếu, kỳ liền trước có {model.PreviousBookingCount}.",
                    Math.Abs(bookingChange) >= 50 ? "warning" : "info"));
        }
        else
        {
            insights.Add(new("bi-calendar2-week", "Chưa có phiếu trong kỳ", "Chưa đủ dữ liệu đặt sân để phân tích hành vi theo kỳ."));
        }

        if (model.HasForecastData)
            insights.Add(new("bi-lightbulb", "Ước tính doanh thu sắp tới",
                $"Mô hình trung bình theo thứ trong 8 tuần ước tính {MoneyFormat.Vnd(model.ForecastNext7Days)} đ trong 7 ngày và {MoneyFormat.Vnd(model.ForecastNext30Days)} đ trong 30 ngày."));
        else
            insights.Add(new("bi-lightbulb", "Dự báo đang chờ dữ liệu", "Cần hóa đơn đã thanh toán trong lịch sử để tạo dự báo đáng tin cậy."));

        if (model.UniqueCustomers > 0)
            insights.Add(new("bi-people", $"Khách quay lại {model.RepeatCustomerRate:0.#}%",
                $"{model.RepeatCustomerCount} trên {model.UniqueCustomers} khách đã đặt từ 2 lần trong 90 ngày."));
        if (model.RecentReviewCount > 0)
        {
            insights.Add(new("bi-star", $"Đánh giá trung bình {model.RecentAverageRating:0.0}/5",
                $"Tổng hợp {model.RecentReviewCount} đánh giá trong 90 ngày; có {model.LowRatingReviewCount} đánh giá 1–2 sao.",
                model.RecentAverageRating < 3.5 ? "warning" : "success"));
            if (model.LowRatingReviewCount > 0)
                insights.Add(new("bi-chat-left-text", "Nên rà soát đánh giá thấp",
                    $"Có {model.LowRatingReviewCount} đánh giá 1–2 sao trong 90 ngày; quản lý có thể đọc phản hồi và liên hệ khách để cải thiện dịch vụ.",
                    "warning"));
        }

        model.BusinessInsights = insights;
    }
}
