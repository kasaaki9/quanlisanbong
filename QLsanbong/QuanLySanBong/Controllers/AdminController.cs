using System.Security.Claims;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.Utilities;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;

[Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân,Nhân viên,Nhân viên thu ngân")]
public partial class AdminController : Controller
{
    private readonly AppDbContext _db;
    private readonly BookingAvailabilityService _availability;
    private static readonly HttpClient AdministrativeApiClient = CreateAdministrativeApiClient();
    private static readonly JsonSerializerOptions AdministrativeJsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim AdministrativeApiLock = new(1, 1);
    private static List<AdministrativeProvince>? CachedAdministrativeDivisions;
    private static DateTime AdministrativeDivisionsExpireAtUtc;

    private static HttpClient CreateAdministrativeApiClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("QuanLySanBong/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }

    private sealed class AdministrativeProvince
    {
        public string Name { get; set; } = "";
        [JsonPropertyName("wards")]
        public List<AdministrativeWard> Wards { get; set; } = new();
    }

    private sealed class AdministrativeWard
    {
        public string Name { get; set; } = "";
    }
    public AdminController(AppDbContext db, BookingAvailabilityService availability)
    {
        _db = db;
        _availability = availability;
    }

    private IActionResult RejectCustomerManagement()
    {
        TempData["AdminError"] = "Mục khách hàng chỉ cho phép xem thông tin chi tiết.";
        return RedirectToAction(nameof(Module), new { id = "khach-hang" });
    }

    private IActionResult RejectRoleEditing()
    {
        TempData["AdminError"] = "Không thể sửa vai trò tại đây.";
        return RedirectToAction(nameof(Module), new { id = "vai-tro" });
    }

    [HttpGet]
    public async Task<IActionResult> LichSan(
        DateTime? ngay,
        int? soNguoi,
        [FromServices] TimelineService timelineService,
        CancellationToken cancellationToken)
    {
        var isStaff = User.IsInRole("Nhân viên") || User.IsInRole("Nhân viên thu ngân");
        var accountId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : 0;
        var account = isStaff ? await _db.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(x => x.MaNguoiDung == accountId, cancellationToken) : null;
        NhanVien? employee = null;
        if (account != null)
            employee = await EmployeeAccountLinkService.FindForAccountAsync(_db, account);

        if (isStaff && (account == null || !account.TrangThai || employee is { TrangThai: false }))
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }

        var canStaffOperate = !isStaff || employee is { TrangThai: true };
        var model = await timelineService.BuildAsync(
            ngay, soNguoi, diaDiem: null, isAdminView: true, isStaff: isStaff, canStaffOperate: canStaffOperate, cancellationToken: cancellationToken);

        await SetSidebarCounts();
        if (isStaff)
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var currentTime = DateTime.Now.TimeOfDay;
            ViewBag.ScheduleCount = employee == null ? 0 : await _db.LichLams.CountAsync(x =>
                x.MaNhanVien == employee.MaNhanVien && x.TrangThai && (x.NgayLam >= tomorrow ||
                (x.NgayLam >= today && x.NgayLam < tomorrow && (x.CaLamViec == null || x.CaLamViec.ThoiGianKetThuc > currentTime))), cancellationToken);
            ViewBag.NotificationCount = await _db.ThongBaos.CountAsync(x => x.MaNguoiDung == accountId, cancellationToken);
        }

        ViewBag.ActiveModule = "lich-san";
        ViewData["Title"] = "Lịch sân trực quan";
        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> ViTriSan()
    {
        ViewBag.ActiveModule = "vi-tri-san";
        ViewBag.TinhThanhs = TinhThanhVietNam.DanhSach;
        ViewData["Title"] = "Địa chỉ sân";
        await SetSidebarCounts();
        var courts = await _db.SanBongs.AsNoTracking().Include(s => s.LoaiSan).OrderBy(s => s.TenSan).ToListAsync();
        return View(courts);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> CapNhatViTriSan(int maSan, string? tinhThanh, string? xaPhuong, string? diaChiChiTiet, double? viDo, double? kinhDo)
    {
        if (string.IsNullOrWhiteSpace(tinhThanh) || !TinhThanhVietNam.DanhSach.Contains(tinhThanh))
        {
            TempData["AdminError"] = "Hãy chọn tỉnh/thành phố hợp lệ.";
            return RedirectToAction(nameof(ViTriSan));
        }

        if ((viDo.HasValue || kinhDo.HasValue) && !(viDo is >= -90 and <= 90 && kinhDo is >= -180 and <= 180))
        {
            TempData["AdminError"] = "Tọa độ không hợp lệ. Vĩ độ phải trong [-90, 90] và kinh độ trong [-180, 180].";
            return RedirectToAction(nameof(ViTriSan));
        }

        var court = await _db.SanBongs.FirstOrDefaultAsync(s => s.MaSan == maSan);
        if (court == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(xaPhuong)
            && (xaPhuong.Length > 120
                || !(xaPhuong.StartsWith("Xã ", StringComparison.OrdinalIgnoreCase)
                    || xaPhuong.StartsWith("Phường ", StringComparison.OrdinalIgnoreCase)
                    || xaPhuong.StartsWith("Đặc khu ", StringComparison.OrdinalIgnoreCase))))
        {
            TempData["AdminError"] = "Xã/phường không hợp lệ.";
            return RedirectToAction(nameof(ViTriSan));
        }

        var addressParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(diaChiChiTiet))
            addressParts.Add(diaChiChiTiet.Trim());
        if (!string.IsNullOrWhiteSpace(xaPhuong))
            addressParts.Add(xaPhuong.Trim());
        addressParts.Add(tinhThanh);
        var address = string.Join(", ", addressParts);
        if (address.Length > 255)
        {
            TempData["AdminError"] = "Địa chỉ quá dài. Hãy rút gọn phần số nhà, đường.";
            return RedirectToAction(nameof(ViTriSan));
        }
        court.DiaChi = address;
        if (viDo.HasValue && kinhDo.HasValue)
        {
            court.ViDo = viDo.Value;
            court.KinhDo = kinhDo.Value;
        }
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = $"Đã cập nhật vị trí và tọa độ cho {court.TenSan}.";
        return RedirectToAction(nameof(ViTriSan));
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Super Admin,Qu\u1ea3n tr\u1ecb vi\u00ean,Qu\u1ea3n l\u00fd s\u00e2n")]
    public async Task<IActionResult> DanhSachXaPhuong(string? tinhThanh, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tinhThanh) || !TinhThanhVietNam.DanhSach.Contains(tinhThanh))
            return BadRequest();

        try
        {
            var env = HttpContext.RequestServices.GetService<IWebHostEnvironment>();
            var divisions = await GetCurrentAdministrativeDivisionsAsync(env?.ContentRootPath, cancellationToken);
            var selectedProvince = divisions.FirstOrDefault(item =>
                NormalizeProvinceName(item.Name).Equals(NormalizeProvinceName(tinhThanh), StringComparison.OrdinalIgnoreCase));
            if (selectedProvince == null)
                return NotFound();

            var wards = selectedProvince.Wards
                .Where(item => !string.IsNullOrWhiteSpace(item.Name))
                .Select(item => item.Name)
                .OrderBy(name => name)
                .ToArray();
            return Json(wards);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<List<AdministrativeProvince>> GetCurrentAdministrativeDivisionsAsync(string? contentRootPath, CancellationToken cancellationToken)
    {
        if (CachedAdministrativeDivisions is { Count: > 0 } && AdministrativeDivisionsExpireAtUtc > DateTime.UtcNow)
            return CachedAdministrativeDivisions;

        await AdministrativeApiLock.WaitAsync(cancellationToken);
        try
        {
            if (CachedAdministrativeDivisions is { Count: > 0 } && AdministrativeDivisionsExpireAtUtc > DateTime.UtcNow)
                return CachedAdministrativeDivisions;

            var localDivisions = await TryLoadLocalAdministrativeDivisionsAsync(contentRootPath, cancellationToken);
            if (localDivisions is { Count: > 0 })
            {
                CachedAdministrativeDivisions = localDivisions;
                AdministrativeDivisionsExpireAtUtc = DateTime.UtcNow.AddHours(12);
                return localDivisions;
            }

            var divisions = await AdministrativeApiClient.GetFromJsonAsync<List<AdministrativeProvince>>(
                "https://provinces.open-api.vn/api/v2/?depth=2", AdministrativeJsonOptions, cancellationToken);
            if (divisions == null || divisions.Count == 0)
                throw new HttpRequestException("Administrative division list was empty.");

            CachedAdministrativeDivisions = divisions;
            AdministrativeDivisionsExpireAtUtc = DateTime.UtcNow.AddHours(12);
            return divisions;
        }
        finally
        {
            AdministrativeApiLock.Release();
        }
    }

    private static async Task<List<AdministrativeProvince>?> TryLoadLocalAdministrativeDivisionsAsync(string? contentRootPath, CancellationToken cancellationToken)
    {
        var candidates = new[]
        {
            string.IsNullOrWhiteSpace(contentRootPath) ? null : Path.Combine(contentRootPath, "Data", "vietnam-wards-v2.json"),
            Path.Combine(AppContext.BaseDirectory, "Data", "vietnam-wards-v2.json")
        };

        foreach (var path in candidates)
        {
            if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
                continue;

            await using var stream = System.IO.File.OpenRead(path);
            var divisions = await JsonSerializer.DeserializeAsync<List<AdministrativeProvince>>(
                stream, AdministrativeJsonOptions, cancellationToken);
            if (divisions is { Count: > 0 })
                return divisions;
        }

        return null;
    }

    private static string NormalizeProvinceName(string name)
    {
        var value = name.Trim();
        foreach (var prefix in new[] { "T\u1ec9nh ", "Th\u00e0nh ph\u1ed1 ", "TP. " })
        {
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return value[prefix.Length..].Trim();
        }

        return value;
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Super Admin,Qu\u1ea3n tr\u1ecb vi\u00ean,Qu\u1ea3n l\u00fd s\u00e2n")]
    public async Task<IActionResult> ConfirmBooking(int id)
    {
        var actorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : (int?)null;
        var result = await new BookingWorkflowService(_db).ConfirmAsync(id, null, actorId);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Module), new { id = "phieu-dat-san" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> CancelBooking(int id)
    {
        var actorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : (int?)null;
        var result = await new BookingWorkflowService(_db).CancelByManagerAsync(id, actorId);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Module), new { id = "phieu-dat-san" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> CompleteBooking(int id)
    {
        var actorId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : (int?)null;
        var result = await new BookingWorkflowService(_db).CompleteAsync(id, actorId);
        TempData[result.Success ? "AdminSuccess" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Module), new { id = "phieu-dat-san" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkInvoicePaid(int id, string paymentMethod)
    {
        if (paymentMethod != "Tiền mặt")
            return BadRequest();

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var accountId))
            return Forbid();

        var account = await _db.NguoiDungs.Include(x => x.VaiTro)
            .FirstOrDefaultAsync(x => x.MaNguoiDung == accountId && x.TrangThai);
        if (account == null)
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }

        var managerRoles = new[] { "Admin", "Super Admin", "Quản trị viên", "Quản lý sân" };
        if (!managerRoles.Contains(account.VaiTro?.TenVaiTro))
        {
            var employee = await EmployeeAccountLinkService.FindForAccountAsync(_db, account);
            if (employee == null || !employee.TrangThai)
                return Forbid();
        }

        var invoice = await _db.HoaDons
            .Include(x => x.PhieuDatSan).ThenInclude(x => x!.KhachHang)
            .Include(x => x.PhieuDatSan).ThenInclude(x => x!.NguoiDungDat)
            .FirstOrDefaultAsync(x => x.MaHoaDon == id);
        if (invoice == null) return NotFound();
        if (invoice.PhieuDatSan?.TrangThai is not ("Đã xác nhận" or "Đã hoàn thành"))
        {
            TempData["AdminError"] = "Chỉ xác nhận thanh toán sau khi phiếu đặt sân đã được xác nhận.";
            return RedirectToAction(nameof(Module), new { id = "hoa-don" });
        }
        if (invoice.TrangThai)
        {
            TempData["AdminError"] = "Hóa đơn này đã được thanh toán.";
            return RedirectToAction(nameof(Module), new { id = "hoa-don" });
        }
        if (invoice.PhuongThucThanhToan != "Tiền mặt")
        {
            TempData["AdminError"] = "Chỉ xác nhận thủ công hóa đơn khách đã chọn thanh toán tiền mặt.";
            return RedirectToAction(nameof(Module), new { id = "hoa-don" });
        }

        var booking = invoice.PhieuDatSan;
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

        invoice.TrangThai = true;
        var paymentTypeId = await _db.LoaiThanhToans.AsNoTracking()
            .Where(type => type.TenLoaiTT == "Tiền mặt")
            .Select(type => (int?)type.MaLoaiTT)
            .FirstOrDefaultAsync();
        _db.LichSus.Add(ActivityLogService.Create(
            account.MaNguoiDung,
            "Xác nhận thu tiền mặt",
            $"{account.HoTen} xác nhận đã thu tiền mặt hóa đơn #{invoice.MaHoaDon}, tổng tiền {MoneyFormat.Vnd(invoice.TongCong)} đ.",
            paymentTypeId,
            booking?.MaSan,
            invoice.MaPhieu,
            invoice.MaHoaDon));
        if (payerAccountId.HasValue)
            _db.ThongBaos.Add(new ThongBao
            {
                MaNguoiDung = payerAccountId.Value,
                NgayGui = DateTime.Now,
                TrangThai = false,
                NoiDung = $"Nhân viên đã xác nhận hóa đơn #{invoice.MaHoaDon} thanh toán tiền mặt thành công ({MoneyFormat.Vnd(invoice.TongCong)} đ)."
            });

        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = $"Đã xác nhận thu tiền mặt hóa đơn #{id}.";
        return RedirectToAction(nameof(Module), new { id = "hoa-don" });
    }

    [HttpGet]
[Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var sixMonthsAgo = new DateTime(today.Year, today.Month, 1).AddMonths(-5);
        var activeFields = await _db.SanBongs.CountAsync(s => s.TrangThai == "Hoạt động");
        var totalFields = await _db.SanBongs.CountAsync();
        var totalBookings = await _db.PhieuDatSans.CountAsync();
        var bookingsToday = await _db.PhieuDatSans.CountAsync(p => p.NgayDat >= today && p.NgayDat < tomorrow);
        var pendingBookings = await _db.PhieuDatSans.CountAsync(p => p.TrangThai == "Chờ xác nhận");
        var revenueToday = await _db.HoaDons.Where(h => h.NgayLap >= today && h.NgayLap < tomorrow && h.TrangThai)
            .SumAsync(h => (decimal?)h.TongCong) ?? 0m;
        var recentBookings = await _db.PhieuDatSans.AsNoTracking()
            .Include(p => p.KhachHang).Include(p => p.SanBong)
            .OrderByDescending(p => p.NgayTao).Take(8)
            .Select(p => new AdminBookingRow
            {
                Id = p.MaPhieu,
                Customer = p.KhachHang != null ? p.KhachHang.HoTen : "Khách vãng lai",
                Field = p.SanBong != null ? p.SanBong.TenSan : "—",
                Date = p.NgayDat,
                Start = p.GioBatDau,
                End = p.GioKetThuc,
                Amount = p.TongTienSan,
                Status = p.TrangThai
            }).ToListAsync();
        var invoiceHistory = await _db.HoaDons.AsNoTracking()
            .Where(h => h.NgayLap >= sixMonthsAgo && h.TrangThai)
            .Select(h => new { h.NgayLap, h.TongCong }).ToListAsync();
        var monthlyRevenue = Enumerable.Range(0, 6).Select(offset =>
        {
            var month = sixMonthsAgo.AddMonths(offset);
            return new AdminRevenuePoint
            {
                Month = month.ToString("MMM"),
                Amount = invoiceHistory.Where(h => h.NgayLap.Year == month.Year && h.NgayLap.Month == month.Month).Sum(h => h.TongCong)
            };
        }).ToList();

        var todayBookingDurations = await _db.PhieuDatSans.AsNoTracking()
            .Where(p => p.NgayDat >= today && p.NgayDat < tomorrow && !p.TrangThai.Contains("hủy"))
            .Select(p => new { p.GioBatDau, p.GioKetThuc })
            .ToListAsync();
        var bookedMinutesToday = todayBookingDurations
            .Where(p => p.GioKetThuc > p.GioBatDau)
            .Sum(p => (p.GioKetThuc - p.GioBatDau).TotalMinutes);
        var totalOpenMinutesToday = activeFields * 17.0 * 60.0;
        var fillRateToday = totalOpenMinutesToday <= 0
            ? 0
            : Math.Min(100, (int)Math.Round(bookedMinutesToday * 100.0 / totalOpenMinutesToday));
        var customerListForCount = await GetFilteredCustomersAsync();

        var model = new AdminDashboardViewModel
        {
            RevenueToday = revenueToday,
            BookingsToday = bookingsToday,
            BookingCount = totalBookings,
            ActiveFields = activeFields,
            TotalFields = totalFields,
            PendingBookings = pendingBookings,
            FillRate = fillRateToday,
            CustomerCount = customerListForCount.Count,
            EmployeeCount = await _db.NhanViens.CountAsync(),
            ServiceCount = await _db.DichVus.CountAsync(),
            InvoiceCount = await _db.HoaDons.CountAsync(),
            FieldTypeCount = await _db.LoaiSans.CountAsync(),
            PriceCount = await _db.BangGias.CountAsync(),
            PaymentTypeCount = await _db.LoaiThanhToans.CountAsync(),
            ShiftCount = await _db.CaLamViecs.CountAsync(),
            ScheduleCount = await _db.LichLams.CountAsync(),
            ReviewCount = await _db.DanhGias.CountAsync(),
            NotificationCount = await _db.ThongBaos.CountAsync(),
            SupportCount = await _db.HoTros.CountAsync(),
            UserCount = await _db.NguoiDungs.CountAsync(),
            RoleCount = await _db.VaiTros.CountAsync(),
            LogCount = await _db.LichSus.CountAsync(),
            RecentBookings = recentBookings,
            MonthlyRevenue = monthlyRevenue
        };
        SetSidebarCounts(model);
        ViewBag.ActiveModule = "dashboard";
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Module(string id)
    {
        var isStaff = User.IsInRole("Nhân viên") || User.IsInRole("Nhân viên thu ngân");
        var staffModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "san-bong", "bang-gia", "khach-hang", "phieu-dat-san", "dich-vu", "hoa-don",
            "chi-tiet-hoa-don", "lich-lam", "danh-gia", "thong-bao", "ho-tro"
        };
        if (isStaff && !staffModules.Contains(id ?? string.Empty)) return Forbid();

        var accountId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : 0;
        var account = isStaff ? await _db.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(x => x.MaNguoiDung == accountId) : null;
        NhanVien? employee = null;
        if (account != null)
            employee = await EmployeeAccountLinkService.FindForAccountAsync(_db, account);

        if (isStaff && (account == null || !account.TrangThai || employee is { TrangThai: false }))
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Login", "Account");
        }
        IQueryable<LichLam> scheduleQuery = _db.LichLams.AsNoTracking().Include(x => x.NhanVien).Include(x => x.CaLamViec);
        IQueryable<ThongBao> notificationQuery = _db.ThongBaos.AsNoTracking().Include(x => x.NguoiDung);
        if (isStaff)
        {
            var employeeId = employee?.MaNhanVien ?? 0;
            scheduleQuery = scheduleQuery.Where(x => x.MaNhanVien == employeeId);
            notificationQuery = notificationQuery.Where(x => x.MaNguoiDung == accountId);
        }

        AdminModuleViewModel? model = id?.ToLowerInvariant() switch
        {
            "loai-san" => Create(await _db.LoaiSans.AsNoTracking().ToListAsync(), "loai-san", "Loại sân", "Danh mục loại sân và số lượng cầu thủ tối đa.", x => x.MaLoaiSan.ToString(), ("Tên loại sân", x => x.TenLoaiSan), ("Số người tối đa", x => x.SoLuongToiDa.ToString())),
            "san-bong" => Create(await _db.SanBongs.AsNoTracking().Include(x => x.LoaiSan).ToListAsync(), "san-bong", "Sân bóng", "Danh sách sân, sức chứa, địa chỉ và tình trạng hoạt động.", x => x.MaSan.ToString(), ("Tên sân", x => x.TenSan), ("Loại sân", x => x.LoaiSan?.TenLoaiSan ?? "—"), ("Sức chứa", x => x.LoaiSan == null ? "Chưa gán loại" : x.LoaiSan.SoLuongToiDa + " người"), ("Địa chỉ", x => string.IsNullOrWhiteSpace(x.DiaChi) ? "Chưa cập nhật" : x.DiaChi), ("Mô tả", x => x.MoTa ?? "—"), ("Trạng thái", x => x.TrangThai)),
            "bang-gia" => Create(await _db.BangGias.AsNoTracking().Include(x => x.SanBong).ToListAsync(), "bang-gia", "Bảng giá", "Khung giờ và giá thuê được thiết lập cho từng sân.", x => x.MaGia.ToString(), ("Sân", x => x.SanBong?.TenSan ?? "—"), ("Khung giờ", x => $"{x.GioBatDau:hh\\:mm} – {x.GioKetThuc:hh\\:mm}"), ("Giá", x => MoneyFormat.Vnd(x.GiaTien) + " đ"), ("Loại ngày", x => x.LoaiNgay ?? "Tất cả ngày")),
            "khach-hang" => Create(await GetFilteredCustomersAsync(), "khach-hang", "Khách hàng", "Hồ sơ và thông tin liên hệ khách hàng.", x => x.MaKhachHang.ToString(), ("Họ tên", x => x.HoTen), ("Điện thoại", x => x.SoDienThoai ?? "—"), ("Email", x => x.Email ?? "—"), ("Địa chỉ", x => x.DiaChi ?? "—"), ("Lý do khóa", x => x.LyDoKhoa ?? "—"), ("Trạng thái", x => x.TrangThai ? "Hoạt động" : "Ngừng hoạt động")),
            "phieu-dat-san" => Create(await _db.PhieuDatSans.AsNoTracking().Include(x => x.KhachHang).Include(x => x.SanBong).Include(x => x.HoaDon).OrderByDescending(x => x.NgayTao).ToListAsync(), "phieu-dat-san", "Phiếu đặt sân", "Theo dõi lịch đặt, khách hàng và trạng thái xác nhận.", x => x.MaPhieu.ToString(), ("Khách hàng", x => x.KhachHang?.HoTen ?? "—"), ("Sân", x => x.SanBong?.TenSan ?? "—"), ("Ngày", x => x.NgayDat.ToString("dd/MM/yyyy")), ("Giờ", x => $"{x.GioBatDau:hh\\:mm} – {x.GioKetThuc:hh\\:mm}"), ("Tổng tiền sân", x => MoneyFormat.Vnd(x.TongTienSan) + " đ"), ("Hóa đơn", x => x.HoaDon == null ? "Chưa lập" : x.HoaDon.TrangThai ? "Đã thanh toán" : "Chưa thanh toán"), ("Trạng thái", x => x.TrangThai)),
            "dich-vu" => Create(await _db.DichVus.AsNoTracking().ToListAsync(), "dich-vu", "Dịch vụ", "Nước uống, thuê dụng cụ và các dịch vụ đi kèm.", x => x.MaDichVu.ToString(), ("Tên dịch vụ", x => x.TenDichVu), ("Đơn giá", x => MoneyFormat.Vnd(x.DonGia) + " đ"), ("Đơn vị", x => x.DonViTinh), ("Tồn kho", x => x.SoLuongTon.ToString())),
            "hoa-don" => Create(await _db.HoaDons.AsNoTracking().Include(x => x.PhieuDatSan).Include(x => x.NhanVienLap).OrderByDescending(x => x.NgayLap).ToListAsync(), "hoa-don", "Hóa đơn", "Tổng hợp các hóa đơn và tình trạng thanh toán.", x => x.MaHoaDon.ToString(), ("Ngày lập", x => x.NgayLap.ToString("dd/MM/yyyy HH:mm")), ("Mã phiếu", x => x.MaPhieu.ToString()), ("Nhân viên lập", x => x.NhanVienLap?.HoTen ?? "Quản lý"), ("Tổng cộng", x => MoneyFormat.Vnd(x.TongCong) + " đ"), ("Thanh toán", x => x.PhuongThucThanhToan ?? "—"), ("Mã giao dịch ngân hàng", x => x.SePayReference ?? x.PayOSReference ?? "—"), ("Trạng thái phiếu", x => x.PhieuDatSan?.TrangThai ?? "—"), ("Trạng thái", x => x.TrangThai ? "Đã thanh toán" : "Chưa thanh toán")),
            "chi-tiet-hoa-don" => Create(await _db.ChiTietHoaDons.AsNoTracking().Include(x => x.HoaDon).Include(x => x.DichVu).ToListAsync(), "chi-tiet-hoa-don", "Chi tiết hóa đơn", "Các khoản dịch vụ và chi phí trong từng hóa đơn.", x => x.MaChiTiet.ToString(), ("Hóa đơn", x => x.MaHoaDon.ToString()), ("Dịch vụ", x => x.DichVu?.TenDichVu ?? "—"), ("Số lượng", x => x.SoLuong.ToString()), ("Đơn giá", x => MoneyFormat.Vnd(x.DonGia) + " đ"), ("Thành tiền", x => MoneyFormat.Vnd(x.ThanhTien) + " đ")),
            "loai-thanh-toan" => Create(await _db.LoaiThanhToans.AsNoTracking().ToListAsync(), "loai-thanh-toan", "Loại thanh toán", "Các phương thức thanh toán được hỗ trợ.", x => x.MaLoaiTT.ToString(), ("Tên phương thức", x => x.TenLoaiTT)),
            "nhan-vien" => Create(await _db.NhanViens.AsNoTracking().Include(x => x.NguoiDung).ToListAsync(), "nhan-vien", "Nhân viên", "Thông tin nhân sự, tài khoản đăng nhập và trạng thái làm việc.", x => x.MaNhanVien.ToString(), ("Họ tên", x => x.HoTen), ("Tài khoản", x => x.NguoiDung?.TenDangNhap ?? "Chưa liên kết"), ("Chức vụ", x => x.ChucVu ?? "—"), ("Điện thoại", x => x.SoDienThoai ?? "—"), ("Email", x => x.Email ?? "—"), ("Lý do khóa", x => x.LyDoKhoa ?? "—"), ("Trạng thái", x => x.TrangThai ? "Đang làm" : "Ngừng làm")),
            "ca-lam-viec" => Create(await _db.CaLamViecs.AsNoTracking().Include(x => x.NhanVien).ToListAsync(), "ca-lam-viec", "Ca làm việc", "Các ca trực và nhân viên phụ trách.", x => x.MaCa.ToString(), ("Tên ca", x => x.TenCa), ("Nhân viên", x => x.NhanVien?.HoTen ?? "—"), ("Khung giờ", x => $"{x.ThoiGianBatDau:hh\\:mm} – {x.ThoiGianKetThuc:hh\\:mm}"), ("Thứ", x => x.ThuTrongTuan ?? "Mỗi ngày")),
            "lich-lam" => Create(await scheduleQuery.OrderByDescending(x => x.NgayLam).ToListAsync(), "lich-lam", "Lịch làm", "Lịch phân công nhân viên theo ngày và ca.", x => x.MaLich.ToString(), ("Nhân viên", x => x.NhanVien?.HoTen ?? "—"), ("Ca", x => x.CaLamViec?.TenCa ?? "—"), ("Ngày làm", x => x.NgayLam.ToString("dd/MM/yyyy")), ("Trạng thái", x => x.TrangThai ? "Đã xếp lịch" : "Đã hủy")),
            "danh-gia" => Create(await _db.DanhGias.AsNoTracking().Include(x => x.NguoiDung).Include(x => x.PhieuDatSan).Include(x => x.BaoCaos).OrderByDescending(x => x.NgayDanhGia).ToListAsync(), "danh-gia", "Đánh giá", "Kiểm duyệt đánh giá đã xác minh lượt chơi và xem nội dung bị báo cáo.", x => x.MaDanhGia.ToString(), ("Khách hàng", x => x.NguoiDung?.HoTen ?? "—"), ("Số sao", x => x.SoSao + " / 5"), ("Nội dung", x => x.NoiDung ?? "—"), ("Ngày gửi", x => x.NgayDanhGia.ToString("dd/MM/yyyy")), ("Mã phiếu", x => x.MaPhieu?.ToString() ?? "—"), ("Số báo cáo", x => x.BaoCaos.Count.ToString()), ("Trạng thái", x => x.TrangThai)),
            "thong-bao" => Create(await notificationQuery.OrderByDescending(x => x.NgayGui).ToListAsync(), "thong-bao", "Thông báo", "Thông báo hệ thống và ưu đãi đã gửi cho người dùng.", x => x.MaThongBao.ToString(), ("Người nhận", x => x.NguoiDung?.HoTen ?? "—"), ("Nội dung", x => x.NoiDung), ("Ngày gửi", x => x.NgayGui.ToString("dd/MM/yyyy HH:mm")), ("Trạng thái", x => x.TrangThai ? "Đã đọc" : "Chưa đọc")),
            "ho-tro" => Create(await _db.HoTros.AsNoTracking().Include(x => x.NguoiDung).OrderByDescending(x => x.NgayTao).ToListAsync(), "ho-tro", "Yêu cầu hỗ trợ", "Tiếp nhận và theo dõi các yêu cầu của khách hàng.", x => x.MaHoTro.ToString(), ("Tiêu đề", x => x.TieuDe), ("Khách hàng", x => x.NguoiDung?.HoTen ?? "—"), ("Nội dung", x => x.NoiDung ?? "—"), ("Ngày tạo", x => x.NgayTao.ToString("dd/MM/yyyy HH:mm")), ("Trạng thái", x => x.TrangThai)),
            "nguoi-dung" => Create(await _db.NguoiDungs.AsNoTracking().Include(x => x.VaiTro).ToListAsync(), "nguoi-dung", "Người dùng", "Tài khoản và vai trò truy cập hệ thống.", x => x.MaNguoiDung.ToString(), ("Tên đăng nhập", x => x.TenDangNhap), ("Họ tên", x => x.HoTen), ("Vai trò", x => x.VaiTro?.TenVaiTro ?? "—"), ("Email", x => x.Email ?? "—"), ("Lý do khóa", x => x.LyDoKhoa ?? "—"), ("Trạng thái", x => x.TrangThai ? "Hoạt động" : "Đã khóa")),
            "vai-tro" => Create(await _db.VaiTros.AsNoTracking().Include(x => x.NguoiDungs).ToListAsync(), "vai-tro", "Vai trò", "Nhóm quyền và số người dùng đang được gán.", x => x.MaVaiTro.ToString(), ("Tên vai trò", x => x.TenVaiTro), ("Số người dùng", x => x.NguoiDungs.Count.ToString())),
            "lich-su" => Create(await _db.LichSus.AsNoTracking().Include(x => x.NguoiDung).Include(x => x.LoaiThanhToan).Include(x => x.SanBong).Include(x => x.PhieuDatSan).Include(x => x.HoaDon).OrderByDescending(x => x.ThoiGian).ToListAsync(), "lich-su", "Lịch sử hoạt động", "Ai đã đăng nhập, đặt sân và ghi nhận thanh toán.", x => x.MaLichSu.ToString(), ("Người dùng", x => x.NguoiDung?.HoTen ?? "—"), ("Hành động", x => x.HanhDong), ("Mô tả", x => x.MoTa ?? "—"), ("Sân", x => x.SanBong?.TenSan ?? "—"), ("Phiếu", x => x.MaPhieu?.ToString() ?? "—"), ("Hóa đơn", x => x.MaHoaDon?.ToString() ?? "—"), ("Thời gian", x => x.ThoiGian.ToString("dd/MM/yyyy HH:mm")), ("Loại thanh toán", x => x.LoaiThanhToan?.TenLoaiTT ?? "—")),
            _ => null
        };

        if (model == null) return NotFound();
        await SetSidebarCounts();
        if (isStaff)
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var currentTime = DateTime.Now.TimeOfDay;
            ViewBag.ScheduleCount = employee == null ? 0 : await _db.LichLams.CountAsync(x =>
                x.MaNhanVien == employee.MaNhanVien && x.TrangThai && (x.NgayLam >= tomorrow ||
                (x.NgayLam >= today && x.NgayLam < tomorrow && (x.CaLamViec == null || x.CaLamViec.ThoiGianKetThuc > currentTime))));
            ViewBag.NotificationCount = await _db.ThongBaos.CountAsync(x => x.MaNguoiDung == accountId);
        }
        ViewBag.StaffReadOnly = isStaff;
        ViewBag.StaffOperationsEnabled = !isStaff || employee is { TrangThai: true };
        ViewBag.ActiveModule = model.Id;
        return View(model);
    }

    private async Task SetSidebarCounts()
    {
        ViewBag.FieldTypeCount = await _db.LoaiSans.CountAsync();
        ViewBag.FieldCount = await _db.SanBongs.CountAsync();
        ViewBag.PriceCount = await _db.BangGias.CountAsync();
        ViewBag.CustomerCount = (await GetFilteredCustomersAsync()).Count;
        ViewBag.BookingCount = await _db.PhieuDatSans.CountAsync();
        ViewBag.PendingCount = await _db.PhieuDatSans.CountAsync(x => x.TrangThai == "Chờ xác nhận");
        ViewBag.ServiceCount = await _db.DichVus.CountAsync();
        ViewBag.InvoiceCount = await _db.HoaDons.CountAsync();
        ViewBag.InvoiceDetailCount = await _db.ChiTietHoaDons.CountAsync();
        ViewBag.PaymentTypeCount = await _db.LoaiThanhToans.CountAsync();
        ViewBag.EmployeeCount = await _db.NhanViens.CountAsync();
        ViewBag.ScheduleCount = await _db.LichLams.CountAsync();
        ViewBag.ReviewCount = await _db.DanhGias.CountAsync();
        ViewBag.NotificationCount = await _db.ThongBaos.CountAsync();
        ViewBag.SupportCount = await _db.HoTros.CountAsync();
        ViewBag.UserCount = await _db.NguoiDungs.CountAsync();
        ViewBag.LogCount = await _db.LichSus.CountAsync();
    }

    private void SetSidebarCounts(AdminDashboardViewModel model)
    {
        ViewBag.FieldTypeCount = model.FieldTypeCount;
        ViewBag.FieldCount = model.TotalFields;
        ViewBag.PriceCount = model.PriceCount;
        ViewBag.CustomerCount = model.CustomerCount;
        ViewBag.BookingCount = model.BookingCount;
        ViewBag.PendingCount = model.PendingBookings;
        ViewBag.ServiceCount = model.ServiceCount;
        ViewBag.InvoiceCount = model.InvoiceCount;
        ViewBag.PaymentTypeCount = model.PaymentTypeCount;
        ViewBag.EmployeeCount = model.EmployeeCount;
        ViewBag.ScheduleCount = model.ScheduleCount;
        ViewBag.ReviewCount = model.ReviewCount;
        ViewBag.NotificationCount = model.NotificationCount;
        ViewBag.SupportCount = model.SupportCount;
        ViewBag.UserCount = model.UserCount;
        ViewBag.LogCount = model.LogCount;
    }

    private async Task<List<KhachHang>> GetFilteredCustomersAsync()
    {
        var nonCustomerRoles = new[] { "Admin", "Super Admin", "Quản trị viên", "Quản lý sân", "Nhân viên", "Nhân viên thu ngân" };
        var staffAccounts = await _db.NguoiDungs.AsNoTracking()
            .Include(u => u.VaiTro)
            .Where(u => u.VaiTro != null && nonCustomerRoles.Contains(u.VaiTro.TenVaiTro))
            .Select(u => new { u.Email, u.SoDienThoai, u.HoTen })
            .ToListAsync();
        var staffEmails = staffAccounts
            .Where(u => !string.IsNullOrWhiteSpace(u.Email))
            .Select(u => u.Email!.Trim().ToLowerInvariant())
            .ToHashSet();
        var staffPhones = staffAccounts
            .Where(u => !string.IsNullOrWhiteSpace(u.SoDienThoai))
            .Select(u => u.SoDienThoai!.Trim())
            .ToHashSet();

        var allCustomers = await _db.KhachHangs.AsNoTracking().ToListAsync();
        return allCustomers.Where(c =>
            !(c.Email != null && staffEmails.Contains(c.Email.Trim().ToLowerInvariant())) &&
            !(c.SoDienThoai != null && staffPhones.Contains(c.SoDienThoai.Trim())) &&
            !string.Equals(c.HoTen?.Trim(), "Quản trị viên", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static AdminModuleViewModel Create<T>(IReadOnlyCollection<T> data, string id, string title, string description, Func<T, string> key, params (string Header, Func<T, string> Value)[] columns)
    {
        return new AdminModuleViewModel
        {
            Id = id,
            Title = title,
            Description = description,
            Headers = columns.Select(column => column.Header).ToList(),
            Rows = data.Select(item => new AdminModuleRow
            {
                Key = key(item),
                Values = columns.Select(column => column.Value(item)).ToList()
            }).ToList()
        };
    }
}
