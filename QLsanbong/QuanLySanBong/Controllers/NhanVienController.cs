using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;

[Authorize(Roles = "Nhân viên,Nhân viên thu ngân")]
public class NhanVienController : Controller
{
    private static readonly TimeSpan BookingDuration = TimeSpan.FromMinutes(90);
    private readonly AppDbContext _db;
    public NhanVienController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var accountId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
        var account = await _db.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(x => x.MaNguoiDung == accountId);
        if (account == null || !account.TrangThai)
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }

        var name = account.HoTen;
        var employee = await EmployeeAccountLinkService.FindForAccountAsync(_db, account);

        if (employee is { TrangThai: false })
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }

        var currentTime = DateTime.Now.TimeOfDay;
        var model = new NhanVienDashboardViewModel
        {
            EmployeeName = name,
            Position = employee?.ChucVu ?? "Nhân viên",
            HasEmployeeProfile = employee != null,
            ActiveFields = await _db.SanBongs.CountAsync(x => x.TrangThai == "Hoạt động"),
            BookingsToday = await _db.PhieuDatSans.CountAsync(x => x.NgayDat >= today && x.NgayDat < tomorrow),
            PendingBookings = await _db.PhieuDatSans.CountAsync(x => x.TrangThai == "Chờ xác nhận"),
            CustomerCount = await _db.KhachHangs.CountAsync(),
            RevenueToday = await _db.HoaDons.Where(x => x.NgayLap >= today && x.NgayLap < tomorrow && x.TrangThai)
                .SumAsync(x => (decimal?)x.TongCong) ?? 0m,
            RecentBookings = await _db.PhieuDatSans.AsNoTracking().Include(x => x.KhachHang).Include(x => x.SanBong)
                .OrderByDescending(x => x.NgayTao).Take(8).Select(x => new AdminBookingRow
                {
                    Id = x.MaPhieu, Customer = x.KhachHang != null ? x.KhachHang.HoTen : "Khách vãng lai",
                    Field = x.SanBong != null ? x.SanBong.TenSan : "—", Date = x.NgayDat,
                    Start = x.GioBatDau, End = x.GioKetThuc, Amount = x.TongTienSan, Status = x.TrangThai
                }).ToListAsync(),
            UpcomingShifts = employee == null ? new List<NhanVienShiftRow>() : await _db.LichLams.AsNoTracking()
                .Where(x => x.MaNhanVien == employee.MaNhanVien && x.TrangThai &&
                    (x.NgayLam >= tomorrow || (x.NgayLam >= today && x.NgayLam < tomorrow &&
                    (x.CaLamViec == null || x.CaLamViec.ThoiGianKetThuc > currentTime))))
                .Include(x => x.CaLamViec).OrderBy(x => x.NgayLam)
                .ThenBy(x => x.CaLamViec == null ? TimeSpan.Zero : x.CaLamViec.ThoiGianBatDau).Take(6).Select(x => new NhanVienShiftRow
                {
                    Date = x.NgayLam, Shift = x.CaLamViec != null ? x.CaLamViec.TenCa : "Ca làm",
                    Start = x.CaLamViec != null ? x.CaLamViec.ThoiGianBatDau : TimeSpan.Zero,
                    End = x.CaLamViec != null ? x.CaLamViec.ThoiGianKetThuc : TimeSpan.Zero
                }).ToListAsync()
        };
        await SetSidebarCounts(employee?.MaNhanVien, accountId);
        ViewBag.ActiveModule = "dashboard";
        ViewData["Title"] = "Tổng quan nhân viên";
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> TaoPhieuDatSan()
    {
        var (account, employee) = await LoadStaffContextAsync();
        if (account == null || employee is { TrangThai: false })
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }
        if (employee == null)
        {
            TempData["AdminError"] = "Tài khoản chưa được liên kết với hồ sơ nhân viên.";
            return RedirectToAction(nameof(Index));
        }

        var model = new StaffBookingCreateViewModel();
        await FillBookingOptionsAsync(model);
        await SetSidebarCounts(employee.MaNhanVien, account.MaNguoiDung);
        ViewBag.ActiveModule = "phieu-dat-san";
        ViewData["Title"] = "Tạo phiếu đặt sân";
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TaoPhieuDatSan(StaffBookingCreateViewModel model)
    {
        var (account, employee) = await LoadStaffContextAsync();
        if (account == null || employee is { TrangThai: false })
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }
        if (employee == null)
        {
            TempData["AdminError"] = "Tài khoản chưa được liên kết với hồ sơ nhân viên.";
            return RedirectToAction(nameof(Index));
        }

        async Task<IActionResult> RebuildViewAsync()
        {
            await FillBookingOptionsAsync(model);
            await SetSidebarCounts(employee.MaNhanVien, account.MaNguoiDung);
            ViewBag.ActiveModule = "phieu-dat-san";
            ViewData["Title"] = "Tạo phiếu đặt sân";
            return View(model);
        }

        if (!ModelState.IsValid)
            return await RebuildViewAsync();

        var bookingDate = model.NgayDat.Date;
        if (bookingDate < DateTime.Today || (bookingDate == DateTime.Today && model.GioBatDau <= DateTime.Now.TimeOfDay))
            ModelState.AddModelError(string.Empty, "Thời gian đặt sân phải ở hiện tại hoặc trong tương lai.");
        if (model.GioKetThuc - model.GioBatDau != BookingDuration)
            ModelState.AddModelError(string.Empty, "Mỗi phiếu đặt sân có thời lượng 90 phút.");
        if (model.GioBatDau < TimeSpan.Zero || model.GioKetThuc >= TimeSpan.FromDays(1))
            ModelState.AddModelError(string.Empty, "Khung giờ không hợp lệ.");

        var customer = await _db.KhachHangs.FirstOrDefaultAsync(x =>
            x.MaKhachHang == model.MaKhachHang && x.TrangThai);
        if (customer == null)
            ModelState.AddModelError(nameof(model.MaKhachHang), "Vui lòng chọn khách hàng đang hoạt động.");

        var field = await _db.SanBongs.FirstOrDefaultAsync(x =>
            x.MaSan == model.MaSan && x.TrangThai == "Hoạt động");
        if (field == null)
            ModelState.AddModelError(nameof(model.MaSan), "Vui lòng chọn sân đang hoạt động.");

        BangGia? rate = null;
        if (field != null && model.GioKetThuc - model.GioBatDau == BookingDuration)
        {
            var dayType = bookingDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "Cuối tuần" : "Ngày thường";
            var rates = await _db.BangGias.AsNoTracking().Where(x => x.MaSan == field.MaSan).ToListAsync();
            rate = rates.Where(x => x.GioBatDau <= model.GioBatDau && x.GioKetThuc >= model.GioKetThuc &&
                    (string.IsNullOrWhiteSpace(x.LoaiNgay) || x.LoaiNgay == "Tất cả" || x.LoaiNgay == dayType))
                .OrderByDescending(x => x.LoaiNgay == dayType).FirstOrDefault();

            if (rate == null)
                ModelState.AddModelError(string.Empty, "Không có bảng giá áp dụng cho sân và khung giờ đã chọn.");
            else if ((model.GioBatDau - rate.GioBatDau).Ticks % BookingDuration.Ticks != 0)
                ModelState.AddModelError(string.Empty, "Giờ bắt đầu cần nằm đúng khung 90 phút theo bảng giá.");

            var hasConflict = await _db.PhieuDatSans.AnyAsync(x => x.MaSan == field.MaSan &&
                x.NgayDat == bookingDate && !x.TrangThai.Contains("hủy") &&
                x.GioBatDau < model.GioKetThuc && x.GioKetThuc > model.GioBatDau);
            if (hasConflict)
                ModelState.AddModelError(string.Empty, "Sân đã có phiếu đặt trùng khung giờ.");
        }

        if (!ModelState.IsValid || customer == null || field == null || rate == null)
            return await RebuildViewAsync();

        var booking = new PhieuDatSan
        {
            MaKhachHang = customer.MaKhachHang,
            MaSan = field.MaSan,
            NgayDat = bookingDate,
            GioBatDau = model.GioBatDau,
            GioKetThuc = model.GioKetThuc,
            TongTienSan = decimal.Round(rate.GiaTien * (decimal)BookingDuration.TotalHours, 0),
            TrangThai = "Chờ xác nhận",
            GhiChu = string.IsNullOrWhiteSpace(model.GhiChu)
                ? "Được nhân viên tạo trực tiếp."
                : $"Được nhân viên tạo trực tiếp. {model.GhiChu.Trim()}",
            NgayTao = DateTime.Now
        };
        await using var bookingTransaction = await _db.Database.BeginTransactionAsync();
        _db.PhieuDatSans.Add(booking);
        await _db.SaveChangesAsync();
        _db.LichSus.Add(ActivityLogService.Create(account.MaNguoiDung, "Tạo phiếu đặt sân",
            $"Nhân viên {account.HoTen} lập phiếu #{booking.MaPhieu} cho khách {customer.HoTen}, sân {field.TenSan}, {booking.NgayDat:dd/MM/yyyy} {booking.GioBatDau:hh\\:mm}–{booking.GioKetThuc:hh\\:mm}.",
            fieldId: booking.MaSan, bookingId: booking.MaPhieu));
        await _db.SaveChangesAsync();
        await bookingTransaction.CommitAsync();
        TempData["AdminSuccess"] = $"Đã tạo phiếu #{booking.MaPhieu}, đang chờ xác nhận. Tiền sân: {booking.TongTienSan:N0} đ.";
        return RedirectToAction("Module", "Admin", new { id = "phieu-dat-san" });
    }

    private async Task FillBookingOptionsAsync(StaffBookingCreateViewModel model)
    {
        model.KhachHangOptions = await _db.KhachHangs.AsNoTracking().Where(x => x.TrangThai)
            .OrderBy(x => x.HoTen)
            .Select(x => new SelectListItem(x.HoTen + (x.SoDienThoai == null ? "" : " · " + x.SoDienThoai), x.MaKhachHang.ToString()))
            .ToListAsync();
        model.SanOptions = await _db.SanBongs.AsNoTracking().Where(x => x.TrangThai == "Hoạt động")
            .OrderBy(x => x.TenSan)
            .Select(x => new SelectListItem(x.TenSan, x.MaSan.ToString()))
            .ToListAsync();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateBookingStatus(int id, string status)
    {
        var (account, employee) = await LoadStaffContextAsync();
        if (account == null || employee is { TrangThai: false })
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }
        if (employee == null)
        {
            TempData["AdminError"] = "Tài khoản chưa được liên kết với hồ sơ nhân viên.";
            return RedirectToAction(nameof(Index));
        }

        if (status is not ("Đã xác nhận" or "Đã hủy" or "Đã hoàn thành"))
            return BadRequest();

        var workflow = new BookingWorkflowService(_db);
        var result = status switch
        {
            "Đã xác nhận" => await workflow.ConfirmAsync(id, employee.MaNhanVien, account.MaNguoiDung),
            "Đã hoàn thành" => await workflow.CompleteAsync(id, account.MaNguoiDung),
            _ => await workflow.CancelByManagerAsync(id, account.MaNguoiDung)
        };
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        var moduleId = result.Success && status == "Đã xác nhận" ? "hoa-don" : "phieu-dat-san";
        return RedirectToAction("Module", "Admin", new { id = moduleId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateInvoice(int bookingId)
    {
        var (account, employee) = await LoadStaffContextAsync();
        if (account == null || employee is { TrangThai: false })
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }
        if (employee == null)
        {
            TempData["AdminError"] = "Tài khoản chưa được liên kết với hồ sơ nhân viên.";
            return RedirectToAction(nameof(Index));
        }

        var booking = await _db.PhieuDatSans.Include(x => x.DichVuDatSans).FirstOrDefaultAsync(x => x.MaPhieu == bookingId);
        if (booking == null) return NotFound();
        if (booking.TrangThai != "Đã xác nhận")
        {
            TempData["AdminError"] = "Chỉ lập hóa đơn cho phiếu đã được xác nhận.";
            return RedirectToAction("Module", "Admin", new { id = "phieu-dat-san" });
        }
        if (await _db.HoaDons.AnyAsync(x => x.MaPhieu == bookingId))
        {
            TempData["AdminError"] = "Phiếu này đã có hóa đơn.";
            return RedirectToAction("Module", "Admin", new { id = "phieu-dat-san" });
        }

        var invoice = new HoaDon
        {
            MaPhieu = booking.MaPhieu,
            MaNhanVienLap = employee.MaNhanVien,
            NgayLap = DateTime.Now,
            TongTienSan = booking.TongTienSan,
            TongTienDichVu = booking.DichVuDatSans.Sum(x => x.SoLuong * x.DonGia),
            TongCong = booking.TongTienSan + booking.DichVuDatSans.Sum(x => x.SoLuong * x.DonGia),
            TrangThai = false
        };
        await using var invoiceTransaction = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.HoaDons.Add(invoice);
            await _db.SaveChangesAsync();
            foreach (var service in booking.DichVuDatSans)
            {
                _db.ChiTietHoaDons.Add(new ChiTietHoaDon
                {
                    MaHoaDon = invoice.MaHoaDon,
                    MaDichVu = service.MaDichVu,
                    SoLuong = service.SoLuong,
                    DonGia = service.DonGia,
                    ThanhTien = service.SoLuong * service.DonGia
                });
            }
            await _db.SaveChangesAsync();
            _db.LichSus.Add(ActivityLogService.Create(account.MaNguoiDung, "Lập hóa đơn",
                $"Nhân viên {account.HoTen} lập hóa đơn #{invoice.MaHoaDon} cho phiếu #{booking.MaPhieu}, sân #{booking.MaSan}.",
                fieldId: booking.MaSan, bookingId: booking.MaPhieu, invoiceId: invoice.MaHoaDon));
            await _db.SaveChangesAsync();
            await invoiceTransaction.CommitAsync();
            TempData["AdminSuccess"] = $"Đã lập hóa đơn cho phiếu #{bookingId}.";
        }
        catch (DbUpdateException)
        {
            _db.ChangeTracker.Clear();
            TempData["AdminError"] = "Không thể lập hóa đơn. Hãy tải lại danh sách để kiểm tra phiếu đã có hóa đơn chưa.";
        }

        return RedirectToAction("Module", "Admin", new { id = "phieu-dat-san" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkInvoicePaid(int id, string paymentMethod)
    {
        var (account, employee) = await LoadStaffContextAsync();
        if (account == null || employee is { TrangThai: false })
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }
        if (employee == null)
        {
            TempData["AdminError"] = "Tài khoản chưa được liên kết với hồ sơ nhân viên.";
            return RedirectToAction(nameof(Index));
        }

        var allowedMethods = new[] { "Tiền mặt" };
        if (!allowedMethods.Contains(paymentMethod))
            return BadRequest();

        var invoice = await _db.HoaDons.Include(x => x.PhieuDatSan).ThenInclude(x => x!.KhachHang)
            .Include(x => x.PhieuDatSan).ThenInclude(x => x!.NguoiDungDat)
            .FirstOrDefaultAsync(x => x.MaHoaDon == id);
        if (invoice == null) return NotFound();
        if (invoice.PhieuDatSan?.TrangThai is not ("Đã xác nhận" or "Đã hoàn thành"))
        {
            TempData["AdminError"] = "Chỉ xác nhận thanh toán sau khi phiếu đặt sân đã được xác nhận.";
            return RedirectToAction("Module", "Admin", new { id = "hoa-don" });
        }
        if (invoice.TrangThai)
        {
            TempData["AdminError"] = "Hóa đơn này đã được thanh toán.";
            return RedirectToAction("Module", "Admin", new { id = "hoa-don" });
        }
        if (invoice.PhuongThucThanhToan != "Tiền mặt")
        {
            TempData["AdminError"] = "Chỉ xác nhận thủ công hóa đơn khách đã chọn thanh toán tiền mặt.";
            return RedirectToAction("Module", "Admin", new { id = "hoa-don" });
        }

        invoice.PhuongThucThanhToan = paymentMethod;
        invoice.TrangThai = true;
        var booking = invoice.PhieuDatSan;
        var payerName = booking?.KhachHang?.HoTen ?? booking?.NguoiDungDat?.HoTen ?? "Khách hàng";
        var payerAccountId = booking?.MaNguoiDungDat;
        if (!payerAccountId.HasValue && booking?.KhachHang != null)
        {
            var customerEmail = booking.KhachHang.Email;
            var customerPhone = booking.KhachHang.SoDienThoai;
            payerAccountId = await _db.NguoiDungs.AsNoTracking()
                .Where(user => (!string.IsNullOrWhiteSpace(customerEmail) && user.Email == customerEmail) ||
                               (!string.IsNullOrWhiteSpace(customerPhone) && user.SoDienThoai == customerPhone))
                .Select(user => (int?)user.MaNguoiDung)
                .FirstOrDefaultAsync();
        }
        var paymentTypeId = await _db.LoaiThanhToans.AsNoTracking()
            .Where(type => type.TenLoaiTT == paymentMethod)
            .Select(type => (int?)type.MaLoaiTT)
            .FirstOrDefaultAsync();
        var paymentVerb = paymentMethod == "Chuyển khoản" ? "chuyển khoản" : "thanh toán";
        _db.LichSus.Add(ActivityLogService.Create(payerAccountId ?? account.MaNguoiDung,
            "Ghi nhận thanh toán",
            $"Khách {payerName} {paymentVerb} hóa đơn #{invoice.MaHoaDon} bằng {paymentMethod}, tổng tiền {invoice.TongCong:N0} đ. Nhân viên xác nhận: {account.HoTen}.",
            paymentTypeId, booking?.MaSan, invoice.MaPhieu, invoice.MaHoaDon));
        if (payerAccountId.HasValue)
            _db.ThongBaos.Add(new ThongBao
            {
                MaNguoiDung = payerAccountId.Value,
                NgayGui = DateTime.Now,
                TrangThai = false,
                NoiDung = $"Thanh toán hóa đơn #{invoice.MaHoaDon} đã được nhân viên xác nhận. Số tiền {invoice.TongCong:N0} đ, phương thức {paymentMethod}. Cảm ơn bạn đã đặt sân!"
            });
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = $"Đã ghi nhận thanh toán hóa đơn #{id} bằng {paymentMethod}.";
        return RedirectToAction("Module", "Admin", new { id = "hoa-don" });
    }

    private async Task<(NguoiDung? Account, NhanVien? Employee)> LoadStaffContextAsync()
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var accountId))
            return (null, null);

        var account = await _db.NguoiDungs.FirstOrDefaultAsync(x => x.MaNguoiDung == accountId);
        if (account == null || !account.TrangThai)
            return (null, null);

        var employee = await EmployeeAccountLinkService.FindForAccountAsync(_db, account, tracking: true);

        return (account, employee);
    }

    private async Task SetSidebarCounts(int? employeeId, int accountId)
    {
        ViewBag.FieldCount = await _db.SanBongs.CountAsync();
        ViewBag.PriceCount = await _db.BangGias.CountAsync();
        ViewBag.CustomerCount = await _db.KhachHangs.CountAsync();
        ViewBag.PendingCount = await _db.PhieuDatSans.CountAsync(x => x.TrangThai == "Chờ xác nhận");
        ViewBag.ServiceCount = await _db.DichVus.CountAsync();
        ViewBag.InvoiceCount = await _db.HoaDons.CountAsync();
        ViewBag.InvoiceDetailCount = await _db.ChiTietHoaDons.CountAsync();
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var currentTime = DateTime.Now.TimeOfDay;
        ViewBag.ScheduleCount = employeeId == null ? 0 : await _db.LichLams.CountAsync(x =>
            x.MaNhanVien == employeeId && x.TrangThai && (x.NgayLam >= tomorrow ||
            (x.NgayLam >= today && x.NgayLam < tomorrow && (x.CaLamViec == null || x.CaLamViec.ThoiGianKetThuc > currentTime))));
        ViewBag.ReviewCount = await _db.DanhGias.CountAsync();
        ViewBag.NotificationCount = await _db.ThongBaos.CountAsync(x => x.MaNguoiDung == accountId);
        ViewBag.SupportCount = await _db.HoTros.CountAsync();
    }
}
