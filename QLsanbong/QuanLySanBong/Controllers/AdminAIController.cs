using System.Globalization;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Services;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;

[Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
public sealed class AdminAIController(AppDbContext db, BookingAutomationMonitor monitor) : Controller
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");
    private readonly AppDbContext _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(DateTime? fromDate, DateTime? toDate, CancellationToken cancellationToken)
    {
        ViewBag.ActiveModule = "ai";
        var today = DateTime.Today;
        var model = new AdminAiViewModel
        {
            FromDate = fromDate?.Date ?? new DateTime(today.Year, today.Month, 1),
            ToDate = toDate?.Date ?? today
        };

        if (!TryGetRange(model, out var start, out var end, out _))
        {
            model.FromDate = new DateTime(today.Year, today.Month, 1);
            model.ToDate = today;
            TryGetRange(model, out start, out end, out _);
        }

        var endExclusive = end.AddDays(1);
        var bookings = _db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.NgayDat >= start && booking.NgayDat < endExclusive);
        var invoices = _db.HoaDons.AsNoTracking()
            .Where(invoice => invoice.NgayLap >= start && invoice.NgayLap < endExclusive);

        model.PendingBookings = await _db.PhieuDatSans.AsNoTracking()
            .CountAsync(booking => booking.TrangThai == "Chờ xác nhận", cancellationToken);
        model.BookingsInRange = await bookings.CountAsync(cancellationToken);
        model.ConfirmedBookings = await bookings.CountAsync(booking =>
            booking.TrangThai == "Đã xác nhận" || booking.TrangThai == "Đã hoàn thành", cancellationToken);
        model.CancelledBookings = await bookings.CountAsync(booking => booking.TrangThai == "Đã hủy", cancellationToken);
        model.InvoiceCount = await invoices.CountAsync(cancellationToken);
        model.PaidRevenue = await invoices.Where(invoice => invoice.TrangThai)
            .SumAsync(invoice => (decimal?)invoice.TongCong, cancellationToken) ?? 0;
        model.UnpaidAmount = await invoices.Where(invoice => !invoice.TrangThai)
            .SumAsync(invoice => (decimal?)invoice.TongCong, cancellationToken) ?? 0;
        model.Automation = monitor.GetSnapshot();

        return View(model);
    }
    [HttpGet]
    public async Task<IActionResult> ExportInvoices(DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        if (!TryGetRange(new AdminAiViewModel { FromDate = from, ToDate = to }, out var start, out var end, out _))
            return BadRequest("Khoảng ngày xuất báo cáo không hợp lệ.");

        var invoices = await _db.HoaDons.AsNoTracking()
            .Include(invoice => invoice.PhieuDatSan).ThenInclude(booking => booking!.KhachHang)
            .Include(invoice => invoice.PhieuDatSan).ThenInclude(booking => booking!.SanBong)
            .Where(invoice => invoice.NgayLap >= start && invoice.NgayLap < end.AddDays(1))
            .OrderBy(invoice => invoice.NgayLap)
            .ToListAsync(cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Hóa đơn");
        var headers = new[]
        {
            "Mã hóa đơn", "Mã phiếu", "Khách hàng", "Sân", "Ngày đặt", "Giờ",
            "Ngày lập", "Tiền sân", "Tiền dịch vụ", "Tổng cộng", "Phương thức", "Trạng thái"
        };

        for (var column = 0; column < headers.Length; column++)
            sheet.Cell(1, column + 1).Value = headers[column];

        var header = sheet.Range(1, 1, 1, headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#183d2a");
        header.Style.Alignment.WrapText = true;

        var row = 2;
        foreach (var invoice in invoices)
        {
            var booking = invoice.PhieuDatSan;
            sheet.Cell(row, 1).Value = invoice.MaHoaDon;
            sheet.Cell(row, 2).Value = invoice.MaPhieu;
            sheet.Cell(row, 3).Value = booking?.KhachHang?.HoTen ?? "—";
            sheet.Cell(row, 4).Value = booking?.SanBong?.TenSan ?? "—";
            sheet.Cell(row, 5).Value = booking?.NgayDat.ToString("dd/MM/yyyy") ?? "—";
            sheet.Cell(row, 6).Value = booking == null ? "—" : $"{booking.GioBatDau:hh\\:mm}–{booking.GioKetThuc:hh\\:mm}";
            sheet.Cell(row, 7).Value = invoice.NgayLap.ToString("dd/MM/yyyy HH:mm");
            sheet.Cell(row, 8).Value = (double)invoice.TongTienSan;
            sheet.Cell(row, 9).Value = (double)invoice.TongTienDichVu;
            sheet.Cell(row, 10).Value = (double)invoice.TongCong;
            sheet.Cell(row, 11).Value = invoice.PhuongThucThanhToan ?? "Chưa chọn";
            sheet.Cell(row, 12).Value = invoice.TrangThai ? "Đã thanh toán" : "Chưa thanh toán";
            row++;
        }

        if (row > 2)
        {
            sheet.Range(2, 8, row - 1, 10).Style.NumberFormat.Format = "#,##0 [$₫-vi-VN]";
            sheet.Range(1, 1, row - 1, headers.Length).SetAutoFilter();
        }
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(8, 45);
        sheet.Column(3).Width = Math.Min(sheet.Column(3).Width, 30);
        sheet.Column(4).Width = Math.Min(sheet.Column(4).Width, 28);

        await using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var fileName = $"HoaDon_{start:yyyyMMdd}_{end:yyyyMMdd}.xlsx";
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HttpGet]
    public async Task<IActionResult> ExportStatistics(DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        if (!TryGetRange(new AdminAiViewModel { FromDate = from, ToDate = to }, out var start, out var end, out _))
            return BadRequest("Khoảng ngày xuất báo cáo không hợp lệ.");

        var endExclusive = end.AddDays(1);
        var bookings = _db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.NgayDat >= start && booking.NgayDat < endExclusive);
        var invoices = _db.HoaDons.AsNoTracking()
            .Where(invoice => invoice.NgayLap >= start && invoice.NgayLap < endExclusive);

        var bookingCount = await bookings.CountAsync(cancellationToken);
        var pendingCount = await bookings.CountAsync(booking => booking.TrangThai == "Chờ xác nhận", cancellationToken);
        var confirmedCount = await bookings.CountAsync(booking => booking.TrangThai == "Đã xác nhận", cancellationToken);
        var completedCount = await bookings.CountAsync(booking => booking.TrangThai == "Đã hoàn thành", cancellationToken);
        var cancelledCount = await bookings.CountAsync(booking => booking.TrangThai == "Đã hủy", cancellationToken);
        var invoiceCount = await invoices.CountAsync(cancellationToken);
        var paidTotal = await invoices.Where(invoice => invoice.TrangThai)
            .SumAsync(invoice => (decimal?)invoice.TongCong, cancellationToken) ?? 0;
        var unpaidTotal = await invoices.Where(invoice => !invoice.TrangThai)
            .SumAsync(invoice => (decimal?)invoice.TongCong, cancellationToken) ?? 0;
        var monthly = await invoices.Select(invoice => new { invoice.NgayLap, invoice.TongCong, invoice.TrangThai })
            .ToListAsync(cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Thống kê");
        sheet.Cell(1, 1).Value = "BÁO CÁO THỐNG KÊ SÂN PHỦI 90";
        sheet.Range(1, 1, 1, 2).Merge();
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Row(1).Style.Font.FontSize = 16;
        sheet.Row(1).Style.Font.FontColor = XLColor.FromHtml("#183d2a");
        sheet.Cell(2, 1).Value = "Khoảng thời gian";
        sheet.Cell(2, 2).Value = $"{start:dd/MM/yyyy} - {end:dd/MM/yyyy}";

        var metrics = new (string Name, object Value)[]
        {
            ("Tổng phiếu đặt", bookingCount),
            ("Chờ xác nhận", pendingCount),
            ("Đã xác nhận", confirmedCount),
            ("Đã hoàn thành", completedCount),
            ("Đã hủy", cancelledCount),
            ("Tổng hóa đơn", invoiceCount),
            ("Doanh thu đã thanh toán (đ)", (double)paidTotal),
            ("Hóa đơn chưa thanh toán (đ)", (double)unpaidTotal)
        };
        sheet.Cell(4, 1).Value = "Chỉ số";
        sheet.Cell(4, 2).Value = "Giá trị";
        var metricsHeader = sheet.Range(4, 1, 4, 2);
        metricsHeader.Style.Font.Bold = true;
        metricsHeader.Style.Font.FontColor = XLColor.White;
        metricsHeader.Style.Fill.BackgroundColor = XLColor.FromHtml("#183d2a");
        var metricRow = 5;
        foreach (var metric in metrics)
        {
            sheet.Cell(metricRow, 1).Value = metric.Name;
            if (metric.Value is double amount)
            {
                sheet.Cell(metricRow, 2).Value = amount;
                sheet.Cell(metricRow, 2).Style.NumberFormat.Format = "#,##0";
            }
            else
            {
                sheet.Cell(metricRow, 2).Value = Convert.ToInt32(metric.Value, CultureInfo.InvariantCulture);
            }
            metricRow++;
        }

        var monthlySheet = workbook.Worksheets.Add("Theo tháng");
        var monthlyHeaders = new[] { "Tháng", "Số hóa đơn", "Đã thanh toán (đ)", "Chưa thanh toán (đ)" };
        for (var column = 0; column < monthlyHeaders.Length; column++)
            monthlySheet.Cell(1, column + 1).Value = monthlyHeaders[column];
        monthlySheet.Range(1, 1, 1, monthlyHeaders.Length).Style.Font.Bold = true;
        monthlySheet.Range(1, 1, 1, monthlyHeaders.Length).Style.Font.FontColor = XLColor.White;
        monthlySheet.Range(1, 1, 1, monthlyHeaders.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#183d2a");
        var row = 2;
        foreach (var group in monthly.GroupBy(invoice => new DateTime(invoice.NgayLap.Year, invoice.NgayLap.Month, 1)).OrderBy(group => group.Key))
        {
            monthlySheet.Cell(row, 1).Value = group.Key.ToString("MMMM yyyy", VietnameseCulture);
            monthlySheet.Cell(row, 2).Value = group.Count();
            monthlySheet.Cell(row, 3).Value = (double)group.Where(invoice => invoice.TrangThai).Sum(invoice => invoice.TongCong);
            monthlySheet.Cell(row, 4).Value = (double)group.Where(invoice => !invoice.TrangThai).Sum(invoice => invoice.TongCong);
            row++;
        }
        if (row > 2)
        {
            monthlySheet.Range(2, 3, row - 1, 4).Style.NumberFormat.Format = "#,##0";
            monthlySheet.Range(1, 1, row - 1, monthlyHeaders.Length).SetAutoFilter();
        }
        sheet.Columns().AdjustToContents(8, 45);
        monthlySheet.Columns().AdjustToContents(8, 45);

        await using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var fileName = $"ThongKe_{start:yyyyMMdd}_{end:yyyyMMdd}.xlsx";
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    private static bool TryGetRange(AdminAiViewModel model, out DateTime from, out DateTime to, out string? error)
    {
        from = model.FromDate.Date;
        to = model.ToDate.Date;
        error = null;
        if (from > to)
        {
            error = "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.";
            return false;
        }
        if ((to - from).TotalDays > 366)
        {
            error = "Mỗi báo cáo chỉ hỗ trợ khoảng thời gian tối đa 1 năm.";
            return false;
        }
        return true;
    }

}
