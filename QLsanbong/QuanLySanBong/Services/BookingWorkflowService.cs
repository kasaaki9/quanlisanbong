using System.Data;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.Utilities;

namespace QuanLySanBong.Services;

public sealed record BookingWorkflowResult(bool Success, string Message, bool CustomerNotified = false);

public sealed class BookingWorkflowService
{
    private readonly AppDbContext _db;

    public BookingWorkflowService(AppDbContext db) => _db = db;

    public async Task<BookingWorkflowResult> ConfirmAsync(int bookingId, int? employeeId, int? actorUserId = null)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var booking = await _db.PhieuDatSans.Include(x => x.KhachHang).Include(x => x.DichVuDatSans)
            .Include(x => x.NguoiDungDat).ThenInclude(x => x!.VaiTro)
            .FirstOrDefaultAsync(x => x.MaPhieu == bookingId);
        if (booking == null)
            return new(false, "Không tìm thấy phiếu đặt sân.");
        if (booking.TrangThai != "Chờ xác nhận")
            return new(false, "Phiếu này không còn ở trạng thái chờ xác nhận.");
        var durationMinutes = (booking.GioKetThuc - booking.GioBatDau).TotalMinutes;
        if (booking.GioBatDau < TimeSpan.Zero || booking.GioKetThuc >= TimeSpan.FromDays(1) ||
            booking.GioKetThuc <= booking.GioBatDau || durationMinutes != Math.Truncate(durationMinutes) ||
            !BookingAvailabilityService.IsDurationAllowed((int)durationMinutes))
            return new(false, "Không thể xác nhận vì giờ bắt đầu, giờ kết thúc hoặc thời lượng của phiếu không hợp lệ.");
        if (booking.NgayDat.Date.Add(booking.GioKetThuc) <= BookingAvailabilityService.BusinessNow.DateTime)
            return new(false, "Khung giờ của phiếu này đã kết thúc nên không thể xác nhận.");

        var otherBookings = await _db.PhieuDatSans.AsNoTracking()
            .Where(existing =>
            existing.MaPhieu != booking.MaPhieu &&
            existing.MaSan == booking.MaSan &&
            existing.NgayDat == booking.NgayDat)
            .Select(existing => new BookingInterval(existing.MaPhieu, existing.GioBatDau,
                existing.GioKetThuc, existing.TrangThai))
            .ToListAsync();
        if (BookingAvailabilityService.HasConflict(otherBookings, booking.GioBatDau, booking.GioKetThuc))
            return new(false, "Sân đã có phiếu đang giữ một phần hoặc toàn bộ khung giờ này. Hãy kiểm tra lịch trước khi xác nhận.");

        booking.TrangThai = "Đã xác nhận";
        await _db.SaveChangesAsync();

        if (actorUserId.HasValue)
            _db.LichSus.Add(ActivityLogService.Create(actorUserId.Value, "Xác nhận đặt sân",
                $"Đã xác nhận phiếu #{booking.MaPhieu}, sân #{booking.MaSan}.",
                fieldId: booking.MaSan, bookingId: booking.MaPhieu));

        var customerAccount = await FindCustomerAccountAsync(booking);
        if (customerAccount != null)
        {
            var estimatedTotal = booking.TongTienSan + booking.DichVuDatSans.Sum(x => x.SoLuong * x.DonGia);
            _db.ThongBaos.Add(new ThongBao
            {
                MaNguoiDung = customerAccount.MaNguoiDung,
                NgayGui = DateTime.Now,
                TrangThai = false,
                NoiDung = $"Phiếu đặt sân #{booking.MaPhieu} đã được xác nhận. Tạm tính {MoneyFormat.Vnd(estimatedTotal)} đ; hóa đơn sẽ được lập sau khi trận đấu hoàn tất."
            });
        }

        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
        var message = customerAccount == null
            ? $"Đã xác nhận phiếu #{booking.MaPhieu}; chưa tìm thấy tài khoản để gửi thông báo."
            : $"Đã xác nhận phiếu #{booking.MaPhieu} và gửi thông báo cho khách.";
        return new(true, message, customerAccount != null);
    }

    public async Task<BookingWorkflowResult> CancelByManagerAsync(int bookingId, int? actorUserId = null, string? reason = null)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var booking = await _db.PhieuDatSans.Include(x => x.KhachHang).Include(x => x.DichVuDatSans)
            .Include(x => x.HoaDon).ThenInclude(x => x!.ChiTietHoaDons)
            .Include(x => x.NguoiDungDat).ThenInclude(x => x!.VaiTro)
            .FirstOrDefaultAsync(x => x.MaPhieu == bookingId);
        if (booking == null)
            return new(false, "Không tìm thấy phiếu đặt sân.");
        if (booking.TrangThai is not ("Chờ xác nhận" or "Đã xác nhận"))
            return new(false, "Chỉ có thể hủy phiếu đang chờ xác nhận hoặc đã xác nhận.");
        if (booking.HoaDon is { TrangThai: true })
            return new(false, "Không thể hủy phiếu đã có hóa đơn thanh toán.");

        if (booking.HoaDon != null)
        {
            var invoiceLogs = await _db.LichSus.Where(x => x.MaHoaDon == booking.HoaDon.MaHoaDon).ToListAsync();
            foreach (var log in invoiceLogs) log.MaHoaDon = null;
            _db.ChiTietHoaDons.RemoveRange(booking.HoaDon.ChiTietHoaDons);
            _db.HoaDons.Remove(booking.HoaDon);
        }

        booking.TrangThai = "Đã hủy";
        if (!string.IsNullOrWhiteSpace(reason))
        {
            var reasonNote = $"AI quản lý: {reason.Trim()}";
            booking.GhiChu = string.IsNullOrWhiteSpace(booking.GhiChu)
                ? reasonNote
                : $"{booking.GhiChu.Trim()} · {reasonNote}";
            if (booking.GhiChu.Length > 500)
                booking.GhiChu = booking.GhiChu[..500];
        }
        await RestoreServiceStockAsync(booking);
        if (actorUserId.HasValue)
            _db.LichSus.Add(ActivityLogService.Create(actorUserId.Value, "Hủy phiếu đặt sân",
                $"Đã hủy phiếu #{booking.MaPhieu} của khách {booking.KhachHang?.HoTen ?? "Khách hàng"}.",
                fieldId: booking.MaSan, bookingId: booking.MaPhieu));
        var account = await FindCustomerAccountAsync(booking);
        if (account != null)
        {
            _db.ThongBaos.Add(new ThongBao
            {
                MaNguoiDung = account.MaNguoiDung,
                NgayGui = DateTime.Now,
                TrangThai = false,
                NoiDung = string.IsNullOrWhiteSpace(reason)
                    ? $"Phiếu đặt sân #{booking.MaPhieu} đã bị hủy trước khi được xác nhận."
                    : $"Phiếu đặt sân #{booking.MaPhieu} đã bị hủy tự động: {reason.Trim()}"
            });
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new(true, account == null
            ? $"Đã hủy phiếu #{booking.MaPhieu}."
            : $"Đã hủy phiếu #{booking.MaPhieu} và gửi thông báo cho khách.", account != null);
    }

    public async Task<BookingWorkflowResult> CancelByCustomerAsync(int bookingId, int userId)
    {
        var user = await _db.NguoiDungs.Include(x => x.VaiTro)
            .FirstOrDefaultAsync(x => x.MaNguoiDung == userId && x.TrangThai);
        if (user == null)
            return new(false, "Tài khoản không còn hoạt động.");

        var role = user.VaiTro?.TenVaiTro;
        if (role is "Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân" or "Nhân viên" or "Nhân viên thu ngân")
            return new(false, "Tài khoản này không thể hủy phiếu với quyền khách hàng.");

        KhachHang? customer = null;
        if (!string.IsNullOrWhiteSpace(user.Email))
            customer = await _db.KhachHangs.FirstOrDefaultAsync(x => x.Email == user.Email);
        if (customer == null && !string.IsNullOrWhiteSpace(user.SoDienThoai))
            customer = await _db.KhachHangs.FirstOrDefaultAsync(x => x.SoDienThoai == user.SoDienThoai);
        if (customer == null && !await _db.PhieuDatSans.AnyAsync(x => x.MaPhieu == bookingId && x.MaNguoiDungDat == userId))
            return new(false, "Không tìm thấy hồ sơ khách hàng của tài khoản.");

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var booking = await _db.PhieuDatSans.Include(x => x.DichVuDatSans).FirstOrDefaultAsync(x => x.MaPhieu == bookingId &&
            (x.MaNguoiDungDat == userId || (customer != null && x.MaKhachHang == customer.MaKhachHang)));
        if (booking == null)
            return new(false, "Không tìm thấy phiếu đặt sân của bạn.");
        if (booking.TrangThai != "Chờ xác nhận")
            return new(false, "Chỉ có thể tự hủy phiếu đang chờ xác nhận.");

        booking.TrangThai = "Đã hủy";
        await RestoreServiceStockAsync(booking);
        var note = "Khách hàng tự hủy phiếu.";
        booking.GhiChu = string.IsNullOrWhiteSpace(booking.GhiChu)
            ? note
            : $"{booking.GhiChu.Trim()} · {note}";
        if (booking.GhiChu.Length > 500)
            booking.GhiChu = booking.GhiChu[..500];
        _db.LichSus.Add(ActivityLogService.Create(userId, "Khách hủy phiếu đặt sân",
            $"Khách {user.HoTen} đã tự hủy phiếu #{booking.MaPhieu}, sân #{booking.MaSan}.",
            fieldId: booking.MaSan, bookingId: booking.MaPhieu));
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new(true, $"Đã hủy phiếu đặt sân #{booking.MaPhieu}.");
    }

    public async Task<BookingWorkflowResult> CompleteAsync(int bookingId, int? actorUserId = null, int? employeeId = null)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var booking = await _db.PhieuDatSans.Include(x => x.KhachHang)
            .Include(x => x.DichVuDatSans)
            .Include(x => x.NguoiDungDat).ThenInclude(x => x!.VaiTro)
            .Include(x => x.HoaDon)
            .FirstOrDefaultAsync(x => x.MaPhieu == bookingId);
        if (booking == null)
            return new(false, "Không tìm thấy phiếu đặt sân.");
        if (booking.TrangThai != "Đã xác nhận")
            return new(false, "Chỉ có thể hoàn tất phiếu đã được xác nhận.");

        var invoice = booking.HoaDon;
        if (invoice == null)
        {
            var serviceTotal = booking.DichVuDatSans.Sum(x => x.SoLuong * x.DonGia);
            invoice = new HoaDon
            {
                MaPhieu = booking.MaPhieu,
                MaNhanVienLap = employeeId,
                NgayLap = DateTime.Now,
                TongTienSan = booking.TongTienSan,
                TongTienDichVu = serviceTotal,
                TongCong = booking.TongTienSan + serviceTotal,
                TrangThai = false
            };
            _db.HoaDons.Add(invoice);
            foreach (var selectedService in booking.DichVuDatSans)
            {
                invoice.ChiTietHoaDons.Add(new ChiTietHoaDon
                {
                    MaDichVu = selectedService.MaDichVu,
                    SoLuong = selectedService.SoLuong,
                    DonGia = selectedService.DonGia,
                    ThanhTien = selectedService.SoLuong * selectedService.DonGia
                });
            }
            await _db.SaveChangesAsync();
        }

        booking.TrangThai = "Đã hoàn thành";
        if (actorUserId.HasValue)
            _db.LichSus.Add(ActivityLogService.Create(actorUserId.Value, "Hoàn tất trận đấu",
                $"Đã đánh dấu hoàn tất phiếu #{booking.MaPhieu}; hóa đơn #{invoice.MaHoaDon} chờ thanh toán.",
                fieldId: booking.MaSan, bookingId: booking.MaPhieu, invoiceId: invoice.MaHoaDon));

        var customerAccount = await FindCustomerAccountAsync(booking);
        if (customerAccount != null)
            _db.ThongBaos.Add(new ThongBao
            {
                MaNguoiDung = customerAccount.MaNguoiDung,
                NgayGui = DateTime.Now,
                TrangThai = false,
                NoiDung = $"Trận đấu ở phiếu #{booking.MaPhieu} đã hoàn tất. Hóa đơn #{invoice.MaHoaDon} tổng {MoneyFormat.Vnd(invoice.TongCong)} đ đang chờ thanh toán."
            });

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new(true, customerAccount == null
            ? $"Đã hoàn tất phiếu #{booking.MaPhieu} và lập hóa đơn #{invoice.MaHoaDon}; chưa tìm thấy tài khoản khách để gửi thông báo."
            : $"Đã hoàn tất phiếu #{booking.MaPhieu}, lập hóa đơn #{invoice.MaHoaDon} và thông báo khách thanh toán.", customerAccount != null);
    }

    private async Task RestoreServiceStockAsync(PhieuDatSan booking)
    {
        var quantitiesByService = booking.DichVuDatSans
            .GroupBy(x => x.MaDichVu)
            .ToDictionary(group => group.Key, group => group.Sum(x => x.SoLuong));
        if (quantitiesByService.Count == 0) return;
        var services = await _db.DichVus.Where(x => quantitiesByService.Keys.Contains(x.MaDichVu)).ToListAsync();
        foreach (var service in services)
            service.SoLuongTon += quantitiesByService[service.MaDichVu];
    }

    private async Task<NguoiDung?> FindCustomerAccountAsync(PhieuDatSan booking)
    {
        var directAccount = booking.NguoiDungDat;
        if (directAccount is { TrangThai: true })
        {
            var directRole = directAccount.VaiTro?.TenVaiTro;
            if (directRole is not ("Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân" or "Nhân viên" or "Nhân viên thu ngân"))
                return directAccount;
        }

        var customer = booking.KhachHang;
        if (customer == null) return null;

        NguoiDung? account = null;
        if (!string.IsNullOrWhiteSpace(customer.Email))
            account = await _db.NguoiDungs.Include(x => x.VaiTro)
                .FirstOrDefaultAsync(x => x.TrangThai && x.Email == customer.Email);
        if (account == null && !string.IsNullOrWhiteSpace(customer.SoDienThoai))
            account = await _db.NguoiDungs.Include(x => x.VaiTro)
                .FirstOrDefaultAsync(x => x.TrangThai && x.SoDienThoai == customer.SoDienThoai);

        var role = account?.VaiTro?.TenVaiTro;
        return role is "Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân" or "Nhân viên" or "Nhân viên thu ngân"
            ? null
            : account;
    }
}
