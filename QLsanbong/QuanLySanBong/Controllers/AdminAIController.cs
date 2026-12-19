using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.RateLimiting;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Services;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;

[Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
public sealed class AdminAIController(
    AppDbContext db,
    BookingAutomationMonitor monitor,
    AdminAiAnalyticsService analytics,
    IHttpClientFactory clients,
    IConfiguration configuration,
    ILogger<AdminAIController> logger) : Controller
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");
    private readonly AppDbContext _db = db;
    private readonly AdminAiAnalyticsService _analytics = analytics;
    private readonly IHttpClientFactory _clients = clients;
    private readonly IConfiguration _configuration = configuration;
    private readonly ILogger<AdminAIController> _logger = logger;

    [HttpGet]
    public async Task<IActionResult> Index(DateTime? fromDate, DateTime? toDate, CancellationToken cancellationToken)
    {
        ViewBag.ActiveModule = "ai";
        await SetSidebarCountsAsync(cancellationToken);
        var today = DateTime.Today;
        var model = new AdminAiViewModel
        {
            FromDate = fromDate?.Date ?? new DateTime(today.Year, today.Month, 1),
            ToDate = toDate?.Date ?? today
        };

        if (!TryGetRange(model, out _, out _, out _))
        {
            model.FromDate = new DateTime(today.Year, today.Month, 1);
            model.ToDate = today;
        }

        await _analytics.PopulateAsync(model, cancellationToken);
        model.Automation = monitor.GetSnapshot();

        return View(model);
    }

    private async Task SetSidebarCountsAsync(CancellationToken cancellationToken)
    {
        ViewBag.FieldTypeCount = await _db.LoaiSans.CountAsync(cancellationToken);
        ViewBag.FieldCount = await _db.SanBongs.CountAsync(cancellationToken);
        ViewBag.PriceCount = await _db.BangGias.CountAsync(cancellationToken);
        ViewBag.CustomerCount = await _db.KhachHangs.CountAsync(cancellationToken);
        ViewBag.BookingCount = await _db.PhieuDatSans.CountAsync(cancellationToken);
        ViewBag.PendingCount = await _db.PhieuDatSans.CountAsync(x => x.TrangThai == "Chờ xác nhận", cancellationToken);
        ViewBag.ServiceCount = await _db.DichVus.CountAsync(cancellationToken);
        ViewBag.InvoiceCount = await _db.HoaDons.CountAsync(cancellationToken);
        ViewBag.PaymentTypeCount = await _db.LoaiThanhToans.CountAsync(cancellationToken);
        ViewBag.EmployeeCount = await _db.NhanViens.CountAsync(cancellationToken);
        ViewBag.ScheduleCount = await _db.LichLams.CountAsync(cancellationToken);
        ViewBag.ReviewCount = await _db.DanhGias.CountAsync(cancellationToken);
        ViewBag.NotificationCount = await _db.ThongBaos.CountAsync(cancellationToken);
        ViewBag.SupportCount = await _db.HoTros.CountAsync(cancellationToken);
        ViewBag.UserCount = await _db.NguoiDungs.CountAsync(cancellationToken);
        ViewBag.LogCount = await _db.LichSus.CountAsync(cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("admin-ai-copilot")]
    public async Task<IActionResult> AskCopilot([FromBody] AdminAiCopilotRequest? request, CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 500)
            return BadRequest(new { reply = "Nhập câu hỏi ngắn, tối đa 500 ký tự nhé." });

        var today = DateTime.Today;
        var model = new AdminAiViewModel
        {
            FromDate = request.FromDate?.Date ?? new DateTime(today.Year, today.Month, 1),
            ToDate = request.ToDate?.Date ?? today
        };
        if (!TryGetRange(model, out var from, out var to, out var error))
            return BadRequest(new { reply = error });

        model.FromDate = from;
        model.ToDate = to;
        await _analytics.PopulateAsync(model, cancellationToken);
        var context = AdminAiAnalyticsService.BuildCopilotContext(model);
        var modelName = _configuration["Ollama:Model"] ?? "gemma3:4b";
        var fallback = "Ollama hiện chưa kết nối được. Đây là số liệu đã truy vấn trực tiếp:\n" + context;

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(35));
            var payload = JsonSerializer.Serialize(new
            {
                model = modelName,
                stream = false,
                think = false,
                options = new { temperature = 0.2, num_predict = 220 },
                messages = new object[]
                {
                    new
                    {
                        role = "system",
                        content = "Bạn là trợ lý phân tích số liệu nội bộ của Sân Phủi 90. " +
                                  "Chỉ trả lời bằng tiếng Việt có dấu, ngắn gọn và bám sát dữ liệu được cung cấp. " +
                                  "Nếu dữ liệu không đủ để kết luận thì nói rõ. Không bịa số, không tạo hoặc chạy SQL, " +
                                  "không yêu cầu cung cấp mật khẩu hay thông tin thanh toán. Dữ liệu tổng hợp:\n" + context
                    },
                    new { role = "user", content = request.Question.Trim() }
                }
            });
            using var response = await _clients.CreateClient("Ollama").PostAsync(
                "api/chat", new StringContent(payload, Encoding.UTF8, "application/json"), timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
                var reply = json.RootElement.TryGetProperty("message", out var message) &&
                            message.TryGetProperty("content", out var content)
                    ? content.GetString()?.Trim()
                    : null;
                if (!string.IsNullOrWhiteSpace(reply))
                {
                    reply = Regex.Replace(reply,
                        @"(giảm(?:\s+khoảng)?\s*)[-−]\s*(\d+(?:[.,]\d+)?)\s*%",
                        "$1$2%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    reply = Regex.Replace(reply,
                        @"(tăng(?:\s+khoảng)?\s*)\+\s*(\d+(?:[.,]\d+)?)\s*%",
                        "$1$2%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    return Ok(new { reply, mode = "ollama", model = modelName });
                }
            }
            else
            {
                _logger.LogWarning("Admin Ollama copilot returned HTTP {StatusCode}.", (int)response.StatusCode);
            }
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "Admin Ollama copilot could not connect.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Admin Ollama copilot request timed out.");
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Admin Ollama copilot response was invalid JSON.");
        }

        return Ok(new { reply = fallback, mode = "metrics", model = modelName });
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
