using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;

namespace QuanLySanBong.Services;

/// <summary>
/// Automates only deterministic booking rules: valid pending bookings are confirmed through
/// the normal workflow, conflicting/expired requests are cancelled with a customer notice,
/// and confirmed bookings receive one in-app reminder when their time ends.
/// </summary>
public sealed class BookingAutomationService(
    IServiceScopeFactory scopeFactory,
    BookingAutomationMonitor monitor,
    ILogger<BookingAutomationService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ReminderWindow = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunSafelyAsync(stoppingToken);
        using var timer = new PeriodicTimer(PollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await RunSafelyAsync(stoppingToken);
    }

    private async Task RunSafelyAsync(CancellationToken cancellationToken)
    {
        monitor.BeginCycle();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var workflow = new BookingWorkflowService(db);
            await ProcessPendingBookingsAsync(db, workflow, monitor, cancellationToken);
            await SendEndTimeRemindersAsync(db, monitor, cancellationToken);
            monitor.CompleteCycle();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Booking automation cycle failed.");
            monitor.FailCycle("Không kết nối hoặc xử lý được dữ liệu. Kiểm tra lỗi gần nhất trong Terminal.");
        }
    }

    private static async Task ProcessPendingBookingsAsync(
        AppDbContext db,
        BookingWorkflowService workflow,
        BookingAutomationMonitor monitor,
        CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var pending = await db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.TrangThai == "Chờ xác nhận")
            .OrderBy(booking => booking.NgayDat)
            .ThenBy(booking => booking.GioBatDau)
            .Select(booking => new
            {
                booking.MaPhieu,
                booking.NgayDat,
                booking.GioBatDau,
                booking.GioKetThuc
            })
            .Take(100)
            .ToListAsync(cancellationToken);

        foreach (var booking in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var end = booking.NgayDat.Date.Add(booking.GioKetThuc);
            if (end <= now)
            {
                var cancel = await workflow.CancelByManagerAsync(booking.MaPhieu, reason:
                    "Yêu cầu đã hết giờ trước khi được xác nhận.");
                monitor.Record(cancel.Success ? "Tự hủy phiếu" : "Bỏ qua phiếu",
                    $"Phiếu #{booking.MaPhieu}: {cancel.Message}", cancel.Success);
                continue;
            }

            var result = await workflow.ConfirmAsync(booking.MaPhieu, employeeId: null);
            if (result.Success)
                monitor.Record("Tự xác nhận phiếu", $"Phiếu #{booking.MaPhieu}: {result.Message}");
            if (!result.Success && result.Message.Contains("Sân đã có phiếu được xác nhận", StringComparison.Ordinal))
            {
                var cancel = await workflow.CancelByManagerAsync(booking.MaPhieu, reason:
                    "Khung giờ này đã được một phiếu khác xác nhận trước đó.");
                monitor.Record(cancel.Success ? "Hủy phiếu trùng lịch" : "Lỗi xử lý phiếu",
                    $"Phiếu #{booking.MaPhieu}: {cancel.Message}", cancel.Success);
            }
            else if (!result.Success)
                monitor.Record("Bỏ qua phiếu", $"Phiếu #{booking.MaPhieu}: {result.Message}", succeeded: false);
        }
    }

    private static async Task SendEndTimeRemindersAsync(AppDbContext db, BookingAutomationMonitor monitor, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var today = now.Date;
        var bookings = await db.PhieuDatSans.AsNoTracking()
            .Include(booking => booking.SanBong)
            .Where(booking => booking.TrangThai == "Đã xác nhận" &&
                booking.MaNguoiDungDat != null && booking.NgayDat >= today.AddDays(-1) && booking.NgayDat <= today)
            .Select(booking => new
            {
                booking.MaPhieu,
                booking.MaNguoiDungDat,
                booking.NgayDat,
                booking.GioKetThuc,
                FieldName = booking.SanBong == null ? "sân bóng" : booking.SanBong.TenSan
            })
            .ToListAsync(cancellationToken);

        foreach (var booking in bookings)
        {
            var end = booking.NgayDat.Date.Add(booking.GioKetThuc);
            string? message = end <= now
                ? $"AI nhắc: Phiếu #{booking.MaPhieu} tại {booking.FieldName} đã hết giờ đặt sân. Vui lòng kết thúc trận và thanh toán hóa đơn nếu có."
                : end - now <= ReminderWindow
                    ? $"AI nhắc: Phiếu #{booking.MaPhieu} tại {booking.FieldName} còn không quá 10 phút. Vui lòng chuẩn bị kết thúc trận đúng giờ."
                    : null;
            if (message == null) continue;

            var alreadySent = await db.ThongBaos.AsNoTracking()
                .AnyAsync(notification => notification.MaNguoiDung == booking.MaNguoiDungDat &&
                    notification.NoiDung == message, cancellationToken);
            if (!alreadySent)
            {
                db.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = booking.MaNguoiDungDat!.Value,
                    NoiDung = message,
                    NgayGui = now,
                    TrangThai = false
                });
                monitor.Record("Gửi nhắc giờ", $"Đã gửi nhắc cho phiếu #{booking.MaPhieu} tại {booking.FieldName}.");
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
