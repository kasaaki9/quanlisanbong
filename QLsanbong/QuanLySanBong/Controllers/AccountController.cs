using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.Utilities;
using QuanLySanBong.ViewModels;
using Microsoft.AspNetCore.Authorization;

namespace QuanLySanBong.Controllers
{
    public class AccountController : Controller
    {
        private readonly AppDbContext _context;
        private readonly PayOSPaymentService _payOS;
        private readonly SePayPaymentService _sePay;
        private readonly ITimeLimitedDataProtector _resetProtector;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<AccountController> _logger;
        private readonly PasswordHasher<NguoiDung> _passwordHasher = new();

        public AccountController(
            AppDbContext context,
            PayOSPaymentService payOS,
            SePayPaymentService sePay,
            IDataProtectionProvider dataProtectionProvider,
            IWebHostEnvironment environment,
            ILogger<AccountController> logger)
        {
            _context = context;
            _payOS = payOS;
            _sePay = sePay;
            _resetProtector = dataProtectionProvider
                .CreateProtector("SanPhui90.PasswordReset.v1")
                .ToTimeLimitedDataProtector();
            _environment = environment;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectAuthenticatedUser();
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            if (!ModelState.IsValid)
                return View(model);

            var thongTinDangNhap = model.TenDangNhap.Trim().ToLower();

            var nguoiDung = await _context.NguoiDungs
                .Include(u => u.VaiTro)
                .FirstOrDefaultAsync(u =>
                    u.TenDangNhap.ToLower() == thongTinDangNhap ||
                    (u.Email != null && u.Email.ToLower() == thongTinDangNhap));

            if (nguoiDung == null)
            {
                ModelState.AddModelError(string.Empty, "Tên đăng nhập, email hoặc mật khẩu không đúng.");
                return View(model);
            }

            var ketQua = _passwordHasher.VerifyHashedPassword(
                nguoiDung,
                nguoiDung.MatKhau,
                model.MatKhau);

            if (ketQua == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(string.Empty, "Tên đăng nhập, email hoặc mật khẩu không đúng.");
                return View(model);
            }

            if (!nguoiDung.TrangThai)
            {
                ModelState.AddModelError(string.Empty, TaoThongBaoKhoa("Tài khoản", nguoiDung.LyDoKhoa));
                return View(model);
            }

            var roleName = nguoiDung.VaiTro?.TenVaiTro;
            if (roleName is "Nhân viên" or "Nhân viên thu ngân")
            {
                var employee = await EmployeeAccountLinkService.EnsureProfileForAccountAsync(_context, nguoiDung, roleName);
                if (employee is { TrangThai: false })
                {
                    ModelState.AddModelError(string.Empty, TaoThongBaoKhoa("Hồ sơ nhân viên", employee.LyDoKhoa));
                    return View(model);
                }
            }
            else if (roleName is not ("Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân"))
            {
                var customer = await _context.KhachHangs.AsNoTracking().FirstOrDefaultAsync(x =>
                    (nguoiDung.Email != null && x.Email == nguoiDung.Email) ||
                    (nguoiDung.SoDienThoai != null && x.SoDienThoai == nguoiDung.SoDienThoai));
                if (customer is { TrangThai: false })
                {
                    ModelState.AddModelError(string.Empty, TaoThongBaoKhoa("Hồ sơ khách hàng", customer.LyDoKhoa));
                    return View(model);
                }
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, nguoiDung.MaNguoiDung.ToString()),
                new Claim(ClaimTypes.Name, nguoiDung.HoTen),
                new Claim(ClaimTypes.Role, nguoiDung.VaiTro?.TenVaiTro ?? "Khách hàng")
            };

            var identity = new ClaimsIdentity(claims, "Cookies");
            var principal = new ClaimsPrincipal(identity);

            _context.LichSus.Add(ActivityLogService.Create(
                nguoiDung.MaNguoiDung,
                "Đăng nhập",
                $"Tài khoản {nguoiDung.TenDangNhap} đăng nhập thành công với vai trò {roleName ?? "Khách hàng"}."));
            await _context.SaveChangesAsync();

            await HttpContext.SignInAsync(
                "Cookies",
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = model.GhiNhoDangNhap
                });

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);
            if (roleName is "Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân")
                return RedirectToAction("Index", "Admin");
            if (roleName is "Nhân viên" or "Nhân viên thu ngân")
                return RedirectToAction("Index", "NhanVien");
            return RedirectToAction(nameof(Profile));
        }

        private static string TaoThongBaoKhoa(string tenHoSo, string? lyDo)
        {
            return string.IsNullOrWhiteSpace(lyDo)
                ? $"{tenHoSo} của bạn đang bị khóa. Vui lòng liên hệ quản trị viên."
                : $"{tenHoSo} của bạn đang bị khóa. Lý do: {lyDo}";
        }
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var idDangNhap = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(idDangNhap, out var maNguoiDung))
                return RedirectToAction(nameof(Login));

            var nguoiDung = await _context.NguoiDungs
                .AsNoTracking()
                .Include(u => u.VaiTro)
                .FirstOrDefaultAsync(u => u.MaNguoiDung == maNguoiDung);

            if (nguoiDung == null || !nguoiDung.TrangThai)
            {
                await HttpContext.SignOutAsync("Cookies");
                return RedirectToAction(nameof(Login));
            }

            var model = new ProfileViewModel
            {
                HoTen = nguoiDung.HoTen,
                TenDangNhap = nguoiDung.TenDangNhap,
                Email = nguoiDung.Email ?? "Chưa cập nhật",
                SoDienThoai = nguoiDung.SoDienThoai ?? "Chưa cập nhật",
                TenVaiTro = nguoiDung.VaiTro?.TenVaiTro ?? "Khách hàng"
            };

            var roleName = nguoiDung.VaiTro?.TenVaiTro;
            if (roleName is not ("Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân" or "Nhân viên" or "Nhân viên thu ngân"))
            {
                model.HienThiDatSan = true;
                KhachHang? customer = null;
                if (!string.IsNullOrWhiteSpace(nguoiDung.Email))
                    customer = await _context.KhachHangs.AsNoTracking().FirstOrDefaultAsync(x => x.Email == nguoiDung.Email);
                if (customer == null && !string.IsNullOrWhiteSpace(nguoiDung.SoDienThoai))
                    customer = await _context.KhachHangs.AsNoTracking().FirstOrDefaultAsync(x => x.SoDienThoai == nguoiDung.SoDienThoai);

                var customerId = customer?.MaKhachHang;
                var bookings = await _context.PhieuDatSans.AsNoTracking()
                    .Where(x => x.MaNguoiDungDat == maNguoiDung || (customerId.HasValue && x.MaKhachHang == customerId.Value))
                    .Include(x => x.SanBong)
                    .Include(x => x.DichVuDatSans)
                    .Include(x => x.HoaDon).ThenInclude(x => x!.ChiTietHoaDons).ThenInclude(x => x.DichVu)
                    .OrderByDescending(x => x.NgayTao)
                    .ToListAsync();

                model.DatSans = bookings.Select(x => new ProfileBookingViewModel
                    {
                        MaPhieu = x.MaPhieu,
                        TenSan = x.SanBong != null ? x.SanBong.TenSan : "Sân bóng",
                        NgayDat = x.NgayDat,
                        GioBatDau = x.GioBatDau,
                        GioKetThuc = x.GioKetThuc,
                        TongTienSan = x.TongTienSan,
                        TrangThai = x.TrangThai,
                        MaHoaDon = x.HoaDon?.MaHoaDon,
                        TongCong = x.HoaDon?.TongCong ?? (x.TongTienSan + x.DichVuDatSans.Sum(service => service.SoLuong * service.DonGia)),
                        HoaDonDaThanhToan = x.HoaDon?.TrangThai ?? false,
                        PhuongThucThanhToan = x.HoaDon?.PhuongThucThanhToan,
                        DichVu = x.HoaDon != null && x.HoaDon.ChiTietHoaDons.Count > 0
                            ? x.HoaDon.ChiTietHoaDons.Select(line => new ProfileBookingServiceViewModel
                            {
                                TenDichVu = line.DichVu?.TenDichVu ?? "Dịch vụ",
                                DonViTinh = line.DichVu?.DonViTinh,
                                SoLuong = line.SoLuong,
                                DonGia = line.DonGia,
                                ThanhTien = line.ThanhTien
                            }).ToList()
                            : x.DichVuDatSans.Select(service => new ProfileBookingServiceViewModel
                            {
                                TenDichVu = service.TenDichVu,
                                DonViTinh = service.DonViTinh,
                                SoLuong = service.SoLuong,
                                DonGia = service.DonGia,
                                ThanhTien = service.SoLuong * service.DonGia
                            }).ToList()
                    }).ToList();
            }

            return View(model);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelBooking(int id)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return RedirectToAction(nameof(Login));

            var result = await new BookingWorkflowService(_context).CancelByCustomerAsync(id, userId);
            TempData[result.Success ? "ProfileSuccess" : "ProfileError"] = result.Message;
            return RedirectToAction(nameof(Profile));
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> ThanhToanHoaDon(int id)
        {
            var account = await GetActiveCustomerAccountAsync();
            if (account == null) return Forbid();

            var invoice = await LoadInvoiceForCustomerAsync(id);
            if (invoice == null) return NotFound();
            if (!InvoiceBelongsToAccount(invoice, account)) return Forbid();
            if (invoice.PhieuDatSan?.TrangThai is not ("Đã xác nhận" or "Đã hoàn thành"))
            {
                TempData["ProfileError"] = "Phiếu đặt sân cần được nhân viên xác nhận trước khi thanh toán.";
                return RedirectToAction(nameof(Profile));
            }
            if (invoice.TrangThai)
            {
                TempData["ProfileSuccess"] = "Hóa đơn này đã được thanh toán.";
                return RedirectToAction(nameof(Profile));
            }

            return View(CreatePaymentViewModel(invoice, _sePay));
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> KiemTraThanhToan(int id)
        {
            var account = await GetActiveCustomerAccountAsync();
            if (account == null) return Forbid();

            var invoice = await LoadInvoiceForCustomerAsync(id);
            if (invoice == null) return NotFound();
            if (!InvoiceBelongsToAccount(invoice, account)) return Forbid();

            return Json(new { paid = invoice.TrangThai });
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuiYeuCauThanhToan(int id, string paymentMethod)
        {
            var account = await GetActiveCustomerAccountAsync();
            if (account == null) return Forbid();

            if (paymentMethod is not ("Tiền mặt" or "Chuyển khoản")) return BadRequest();
            var invoice = await LoadInvoiceForCustomerAsync(id);
            if (invoice == null) return NotFound();
            if (!InvoiceBelongsToAccount(invoice, account)) return Forbid();
            if (invoice.PhieuDatSan?.TrangThai is not ("Đã xác nhận" or "Đã hoàn thành"))
            {
                TempData["ProfileError"] = "Phiếu đặt sân chưa được nhân viên xác nhận.";
                return RedirectToAction(nameof(Profile));
            }
            if (invoice.TrangThai)
            {
                TempData["ProfileSuccess"] = "Hóa đơn này đã được thanh toán.";
                return RedirectToAction(nameof(Profile));
            }
            if (!string.IsNullOrWhiteSpace(invoice.PhuongThucThanhToan) &&
                invoice.PhuongThucThanhToan != paymentMethod &&
                !(invoice.PhuongThucThanhToan == "Tiền mặt" && paymentMethod == "Chuyển khoản"))
            {
                TempData["ProfileError"] = "Bạn đã chọn phương thức thanh toán khác. Hãy liên hệ nhân viên nếu cần đổi.";
                return RedirectToAction(nameof(ThanhToanHoaDon), new { id });
            }

            if (paymentMethod == "Chuyển khoản")
            {
                // QR generation only needs the receiving bank account. Webhook credentials
                // are optional here and are only needed for automatic payment confirmation.
                if (!_sePay.CanCreateQr)
                {
                    TempData["ProfileError"] = "Chưa cấu hình SePay:BankName hoặc SePay:AccountNumber. Hãy điền trong appsettings.Local.json khi chạy Development hoặc biến môi trường của host khi chạy Production.";
                    return RedirectToAction(nameof(ThanhToanHoaDon), new { id });
                }
                if (invoice.TongCong != decimal.Truncate(invoice.TongCong) || invoice.TongCong <= 0)
                {
                    TempData["ProfileError"] = "Số tiền hóa đơn không hợp lệ để tạo mã QR.";
                    return RedirectToAction(nameof(ThanhToanHoaDon), new { id });
                }

                if (invoice.PhuongThucThanhToan == "Chuyển khoản" && !string.IsNullOrWhiteSpace(invoice.SePayTransferCode))
                    return RedirectToAction(nameof(ThanhToanHoaDon), new { id });

                var transferCode = await GenerateSePayTransferCodeAsync();
                try
                {
                    _ = _sePay.BuildQrImageUrl(invoice.TongCong, transferCode);
                    invoice.SePayTransferCode = transferCode;
                    invoice.PhuongThucThanhToan = "Chuyển khoản";
                    _context.LichSus.Add(ActivityLogService.Create(
                        account.MaNguoiDung,
                        "Tạo mã QR SePay",
                        $"Khách hàng tạo mã QR SePay cho hóa đơn #{invoice.MaHoaDon}, số tiền {MoneyFormat.Vnd(invoice.TongCong)} đ.",
                        fieldId: invoice.PhieuDatSan?.MaSan,
                        bookingId: invoice.MaPhieu,
                        invoiceId: invoice.MaHoaDon));
                    _context.ThongBaos.Add(new ThongBao
                    {
                        MaNguoiDung = account.MaNguoiDung,
                        NgayGui = DateTime.Now,
                        TrangThai = false,
                        NoiDung = $"Hóa đơn #{invoice.MaHoaDon}: mã QR chuyển khoản đã sẵn sàng. Sau khi SePay xác nhận giao dịch, hóa đơn sẽ tự cập nhật."
                    });
                    await _context.SaveChangesAsync();
                    return RedirectToAction(nameof(ThanhToanHoaDon), new { id });
                }
                catch (InvalidOperationException exception)
                {
                    TempData["ProfileError"] = exception.Message;
                    return RedirectToAction(nameof(ThanhToanHoaDon), new { id });
                }
            }

            if (invoice.PhuongThucThanhToan == "Tiền mặt")
            {
                TempData["ProfileSuccess"] = "Đã ghi nhận lựa chọn tiền mặt. Nhân viên sẽ xác nhận sau khi nhận tiền.";
                return RedirectToAction(nameof(Profile));
            }

            invoice.PhuongThucThanhToan = "Tiền mặt";
            _context.LichSus.Add(ActivityLogService.Create(
                account.MaNguoiDung,
                "Chọn thanh toán tiền mặt",
                $"Khách hàng {account.HoTen} chọn thanh toán tiền mặt cho hóa đơn #{invoice.MaHoaDon}, số tiền {MoneyFormat.Vnd(invoice.TongCong)} đ.",
                fieldId: invoice.PhieuDatSan?.MaSan,
                bookingId: invoice.MaPhieu,
                invoiceId: invoice.MaHoaDon));
            _context.ThongBaos.Add(new ThongBao
            {
                MaNguoiDung = account.MaNguoiDung,
                NgayGui = DateTime.Now,
                TrangThai = false,
                NoiDung = $"Đã ghi nhận bạn chọn tiền mặt cho hóa đơn #{invoice.MaHoaDon}. Nhân viên sẽ xác nhận sau khi thu tiền."
            });

            var staffRoles = new[] { "Admin", "Super Admin", "Quản trị viên", "Quản lý sân", "Nhân viên", "Nhân viên thu ngân" };
            var staffAccounts = await _context.NguoiDungs.Include(x => x.VaiTro)
                .Where(x => x.TrangThai && staffRoles.Contains(x.VaiTro!.TenVaiTro))
                .Select(x => x.MaNguoiDung)
                .ToListAsync();
            foreach (var staffId in staffAccounts)
                _context.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = staffId,
                    NgayGui = DateTime.Now,
                    TrangThai = false,
                    NoiDung = $"Khách {account.HoTen} chọn tiền mặt cho hóa đơn #{invoice.MaHoaDon} ({MoneyFormat.Vnd(invoice.TongCong)} đ). Xác nhận sau khi đã thu tiền."
                });

            await _context.SaveChangesAsync();
            TempData["ProfileSuccess"] = $"Đã ghi nhận chọn tiền mặt cho hóa đơn #{invoice.MaHoaDon}. Nhân viên sẽ xác nhận sau khi thu tiền.";
            return RedirectToAction(nameof(Profile));
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> PayOSReturn(int id)
        {
            var account = await GetActiveCustomerAccountAsync();
            if (account == null) return Forbid();
            var invoice = await LoadInvoiceForCustomerAsync(id);
            if (invoice == null) return NotFound();
            if (!InvoiceBelongsToAccount(invoice, account)) return Forbid();

            TempData["ProfileSuccess"] = invoice.TrangThai
                ? $"PayOS đã xác nhận hóa đơn #{invoice.MaHoaDon} đã thanh toán."
                : $"Đã quay lại từ PayOS. Hệ thống sẽ cập nhật hóa đơn #{invoice.MaHoaDon} khi nhận xác nhận bảo mật từ PayOS.";
            return RedirectToAction(nameof(Profile));
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> PayOSCancel(int id)
        {
            var account = await GetActiveCustomerAccountAsync();
            if (account == null) return Forbid();
            var invoice = await LoadInvoiceForCustomerAsync(id);
            if (invoice == null) return NotFound();
            if (!InvoiceBelongsToAccount(invoice, account)) return Forbid();

            TempData["ProfileError"] = invoice.TrangThai
                ? $"Hóa đơn #{invoice.MaHoaDon} đã được thanh toán."
                : $"Bạn đã rời trang PayOS trước khi hoàn tất hóa đơn #{invoice.MaHoaDon}. Bạn có thể tiếp tục từ hồ sơ.";
            return RedirectToAction(nameof(Profile));
        }

        [AllowAnonymous]
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> PayOSWebhook([FromBody] PayOSWebhookEnvelope payload)
        {
            if (payload == null || payload.Data.ValueKind != System.Text.Json.JsonValueKind.Object ||
                !_payOS.VerifyWebhook(payload.Data, payload.Signature))
                return Unauthorized();

            if (!payload.Success || payload.Code != "00") return Ok();

            var data = payload.Data;
            if (!data.TryGetProperty("orderCode", out var orderCodeElement) ||
                !orderCodeElement.TryGetInt64(out var orderCode) ||
                !data.TryGetProperty("amount", out var amountElement) ||
                !amountElement.TryGetInt64(out var paidAmount))
                return BadRequest();

            if (data.TryGetProperty("code", out var paymentCode) && paymentCode.GetString() != "00")
                return Ok();
            if (data.TryGetProperty("currency", out var currency) &&
                !string.Equals(currency.GetString(), "VND", StringComparison.OrdinalIgnoreCase))
                return BadRequest();

            var reference = data.TryGetProperty("reference", out var referenceElement)
                ? referenceElement.GetString()
                : null;
            var paymentLinkId = data.TryGetProperty("paymentLinkId", out var paymentLinkElement)
                ? paymentLinkElement.GetString()
                : null;

            await using var transaction = await _context.Database.BeginTransactionAsync();
            var invoice = await _context.HoaDons.AsNoTracking()
                .Include(x => x.PhieuDatSan).ThenInclude(x => x!.KhachHang)
                .Include(x => x.PhieuDatSan).ThenInclude(x => x!.NguoiDungDat)
                .FirstOrDefaultAsync(x => x.PayOSOrderCode == orderCode);
            if (invoice == null || invoice.TrangThai)
            {
                await transaction.RollbackAsync();
                return Ok();
            }

            if (invoice.PhuongThucThanhToan != "Chuyển khoản" ||
                invoice.PayOSPaymentLinkId != paymentLinkId ||
                invoice.PhieuDatSan?.TrangThai is not ("Đã xác nhận" or "Đã hoàn thành") ||
                invoice.TongCong != decimal.Truncate(invoice.TongCong) ||
                decimal.ToInt64(invoice.TongCong) != paidAmount)
            {
                await transaction.RollbackAsync();
                return BadRequest();
            }

            var updated = await _context.HoaDons
                .Where(x => x.MaHoaDon == invoice.MaHoaDon && x.PayOSOrderCode == orderCode && !x.TrangThai)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.TrangThai, true)
                    .SetProperty(x => x.PhuongThucThanhToan, "Chuyển khoản")
                    .SetProperty(x => x.PayOSReference, reference));
            if (updated == 0)
            {
                await transaction.RollbackAsync();
                return Ok();
            }

            var booking = invoice.PhieuDatSan!;
            var payerAccountId = booking.MaNguoiDungDat;
            if (!payerAccountId.HasValue && booking.KhachHang != null)
            {
                var email = booking.KhachHang.Email;
                var phone = booking.KhachHang.SoDienThoai;
                payerAccountId = await _context.NguoiDungs.AsNoTracking()
                    .Where(user => (!string.IsNullOrWhiteSpace(email) && user.Email == email) ||
                                   (!string.IsNullOrWhiteSpace(phone) && user.SoDienThoai == phone))
                    .Select(user => (int?)user.MaNguoiDung)
                    .FirstOrDefaultAsync();
            }

            if (payerAccountId.HasValue)
            {
                var paymentTypeId = await _context.LoaiThanhToans.AsNoTracking()
                    .Where(type => type.TenLoaiTT == "Chuyển khoản")
                    .Select(type => (int?)type.MaLoaiTT)
                    .FirstOrDefaultAsync();
                _context.LichSus.Add(ActivityLogService.Create(
                    payerAccountId.Value,
                    "PayOS xác nhận thanh toán",
                    $"PayOS xác nhận hóa đơn #{invoice.MaHoaDon} đã thanh toán {MoneyFormat.Vnd(invoice.TongCong)} đ. Mã giao dịch: {reference ?? "—"}.",
                    paymentTypeId,
                    booking.MaSan,
                    booking.MaPhieu,
                    invoice.MaHoaDon));
                _context.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = payerAccountId.Value,
                    NgayGui = DateTime.Now,
                    TrangThai = false,
                    NoiDung = $"PayOS đã xác nhận hóa đơn #{invoice.MaHoaDon} thanh toán thành công ({MoneyFormat.Vnd(invoice.TongCong)} đ)."
                });
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return Ok(new { error = 0, message = "success" });
        }

        [AllowAnonymous]
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> SePayWebhook([FromBody] SePayWebhookPayload? payload)
        {
            if (!_sePay.VerifyWebhookAuthorization(Request.Headers["Authorization"].ToString()))
                return Unauthorized(new { success = false, message = "Invalid webhook authorization." });
            if (payload == null || payload.Id <= 0)
                return BadRequest(new { success = false, message = "Invalid transaction payload." });

            if (!string.Equals(payload.TransferType, "in", StringComparison.OrdinalIgnoreCase))
                return Ok(new { success = true });
            if (!_sePay.IsReceivingAccount(payload.AccountNumber))
                return Unauthorized(new { success = false, message = "Unexpected receiving account." });

            var transferCode = SePayPaymentService.FindTransferCode(payload.Code, payload.Content);
            if (transferCode == null)
                return Ok(new { success = true });

            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (await _context.HoaDons.AnyAsync(x => x.SePayTransactionId == payload.Id))
            {
                await transaction.RollbackAsync();
                return Ok(new { success = true });
            }

            var invoice = await _context.HoaDons
                .Include(x => x.PhieuDatSan).ThenInclude(x => x!.KhachHang)
                .Include(x => x.PhieuDatSan).ThenInclude(x => x!.NguoiDungDat)
                .FirstOrDefaultAsync(x => x.SePayTransferCode == transferCode);
            if (invoice == null || invoice.TrangThai)
            {
                await transaction.RollbackAsync();
                return Ok(new { success = true });
            }

            if (invoice.PhuongThucThanhToan != "Chuyển khoản" ||
                invoice.PhieuDatSan?.TrangThai is not ("Đã xác nhận" or "Đã hoàn thành") ||
                invoice.TongCong != decimal.Truncate(invoice.TongCong) ||
                payload.TransferAmount != invoice.TongCong)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { success = false, message = "Transaction does not match the invoice." });
            }

            invoice.TrangThai = true;
            invoice.SePayTransactionId = payload.Id;
            invoice.SePayReference = payload.ReferenceCode;
            var booking = invoice.PhieuDatSan!;
            var payerAccountId = booking.MaNguoiDungDat;
            if (!payerAccountId.HasValue && booking.KhachHang != null)
            {
                var email = booking.KhachHang.Email;
                var phone = booking.KhachHang.SoDienThoai;
                payerAccountId = await _context.NguoiDungs.AsNoTracking()
                    .Where(user => (!string.IsNullOrWhiteSpace(email) && user.Email == email) ||
                                   (!string.IsNullOrWhiteSpace(phone) && user.SoDienThoai == phone))
                    .Select(user => (int?)user.MaNguoiDung)
                    .FirstOrDefaultAsync();
            }

            if (payerAccountId.HasValue)
            {
                var paymentTypeId = await _context.LoaiThanhToans.AsNoTracking()
                    .Where(type => type.TenLoaiTT == "Chuyển khoản")
                    .Select(type => (int?)type.MaLoaiTT)
                    .FirstOrDefaultAsync();
                _context.LichSus.Add(ActivityLogService.Create(
                    payerAccountId.Value,
                    "SePay xác nhận thanh toán",
                    $"SePay xác nhận hóa đơn #{invoice.MaHoaDon} đã thanh toán {MoneyFormat.Vnd(invoice.TongCong)} đ. Mã giao dịch: {payload.ReferenceCode ?? payload.Id.ToString()}.",
                    paymentTypeId,
                    booking.MaSan,
                    booking.MaPhieu,
                    invoice.MaHoaDon));
                _context.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = payerAccountId.Value,
                    NgayGui = DateTime.Now,
                    TrangThai = false,
                    NoiDung = $"SePay đã xác nhận hóa đơn #{invoice.MaHoaDon} thanh toán thành công ({MoneyFormat.Vnd(invoice.TongCong)} đ)."
                });
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return Ok(new { success = true });
        }

        private async Task<string> GenerateSePayTransferCodeAsync()
        {
            string transferCode;
            do
            {
                transferCode = SePayPaymentService.CreateTransferCode();
            } while (await _context.HoaDons.AnyAsync(x => x.SePayTransferCode == transferCode));

            return transferCode;
        }

        private async Task<int> GeneratePayOSOrderCodeAsync()
        {
            int orderCode;
            do
            {
                orderCode = RandomNumberGenerator.GetInt32(100_000_000, int.MaxValue);
            } while (await _context.HoaDons.AnyAsync(x => x.PayOSOrderCode == orderCode));

            return orderCode;
        }

        private static string CreatePayOSDescription(int invoiceId)
        {
            const string alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            var value = (uint)invoiceId;
            var encoded = new StringBuilder();
            do
            {
                encoded.Insert(0, alphabet[(int)(value % 36)]);
                value /= 36;
            } while (value > 0);

            return "H" + encoded;
        }

        private async Task<NguoiDung?> GetActiveCustomerAccountAsync()
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return null;
            var account = await _context.NguoiDungs.Include(x => x.VaiTro)
                .FirstOrDefaultAsync(x => x.MaNguoiDung == userId && x.TrangThai);
            if (account?.VaiTro?.TenVaiTro is "Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân" or "Nhân viên" or "Nhân viên thu ngân")
                return null;
            return account;
        }

        private async Task<HoaDon?> LoadInvoiceForCustomerAsync(int invoiceId) => await _context.HoaDons
            .Include(x => x.PhieuDatSan).ThenInclude(x => x!.SanBong)
            .Include(x => x.PhieuDatSan).ThenInclude(x => x!.KhachHang)
            .Include(x => x.ChiTietHoaDons).ThenInclude(x => x.DichVu)
            .FirstOrDefaultAsync(x => x.MaHoaDon == invoiceId);

        private static bool InvoiceBelongsToAccount(HoaDon invoice, NguoiDung account)
        {
            var booking = invoice.PhieuDatSan;
            var customer = booking?.KhachHang;
            return booking != null && (booking.MaNguoiDungDat == account.MaNguoiDung ||
                (!string.IsNullOrWhiteSpace(account.Email) && customer?.Email == account.Email) ||
                (!string.IsNullOrWhiteSpace(account.SoDienThoai) && customer?.SoDienThoai == account.SoDienThoai));
        }

        private static ThanhToanHoaDonViewModel CreatePaymentViewModel(HoaDon invoice, SePayPaymentService sePay)
        {
            var booking = invoice.PhieuDatSan!;
            return new ThanhToanHoaDonViewModel
            {
                MaHoaDon = invoice.MaHoaDon,
                MaPhieu = invoice.MaPhieu,
                TenSan = booking.SanBong?.TenSan ?? "Sân bóng",
                NgayDat = booking.NgayDat,
                GioBatDau = booking.GioBatDau,
                GioKetThuc = booking.GioKetThuc,
                TongTienSan = invoice.TongTienSan,
                TongTienDichVu = invoice.TongTienDichVu,
                TongCong = invoice.TongCong,
                PhuongThucDaChon = invoice.PhuongThucThanhToan,
                SePayTransferCode = invoice.SePayTransferCode,
                SePayQrImageUrl = invoice.SePayTransferCode != null && sePay.CanCreateQr
                    ? sePay.BuildQrImageUrl(invoice.TongCong, invoice.SePayTransferCode)
                    : null,
                SePayBankName = sePay.BankName,
                SePayAccountNumber = sePay.AccountNumber,
                SePayAccountHolder = sePay.AccountHolder,
                SePayReady = sePay.IsReady,
                DichVu = invoice.ChiTietHoaDons.Select(line => new ProfileBookingServiceViewModel
                {
                    TenDichVu = line.DichVu?.TenDichVu ?? "Dịch vụ",
                    DonViTinh = line.DichVu?.DonViTinh,
                    SoLuong = line.SoLuong,
                    DonGia = line.DonGia,
                    ThanhTien = line.ThanhTien
                }).ToList()
            };
        }
        
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> EditProfile()
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return RedirectToAction(nameof(Login));

            var account = await _context.NguoiDungs.AsNoTracking()
                .FirstOrDefaultAsync(user => user.MaNguoiDung == userId);
            if (account == null || !account.TrangThai)
            {
                await HttpContext.SignOutAsync("Cookies");
                return RedirectToAction(nameof(Login));
            }

            return View(new ProfileEditViewModel
            {
                HoTen = account.HoTen,
                TenDangNhap = account.TenDangNhap,
                Email = account.Email,
                SoDienThoai = account.SoDienThoai
            });
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(ProfileEditViewModel model)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return RedirectToAction(nameof(Login));

            if (!ModelState.IsValid)
                return View(model);

            var account = await _context.NguoiDungs.Include(user => user.VaiTro)
                .FirstOrDefaultAsync(user => user.MaNguoiDung == userId);
            if (account == null || !account.TrangThai)
            {
                await HttpContext.SignOutAsync("Cookies");
                return RedirectToAction(nameof(Login));
            }

            var fullName = model.HoTen.Trim();
            var email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim().ToLowerInvariant();
            var phone = string.IsNullOrWhiteSpace(model.SoDienThoai) ? null : model.SoDienThoai.Trim();
            if (fullName.Length is < 2 or > 100)
                ModelState.AddModelError(nameof(model.HoTen), "Họ tên phải từ 2 đến 100 ký tự.");

            if (email != null && await _context.NguoiDungs.AnyAsync(user =>
                    user.MaNguoiDung != userId && user.Email != null && user.Email.ToLower() == email))
                ModelState.AddModelError(nameof(model.Email), "Email này đã được tài khoản khác sử dụng.");

            if (phone != null && await _context.NguoiDungs.AnyAsync(user =>
                    user.MaNguoiDung != userId && user.SoDienThoai == phone))
                ModelState.AddModelError(nameof(model.SoDienThoai), "Số điện thoại này đã được tài khoản khác sử dụng.");

            var passwordChangeRequested =
                !string.IsNullOrWhiteSpace(model.MatKhauHienTai) ||
                !string.IsNullOrWhiteSpace(model.MatKhauMoi) ||
                !string.IsNullOrWhiteSpace(model.XacNhanMatKhauMoi);

            if (passwordChangeRequested)
            {
                if (string.IsNullOrWhiteSpace(model.MatKhauHienTai))
                    ModelState.AddModelError(nameof(model.MatKhauHienTai), "Nhập mật khẩu hiện tại để xác nhận đổi mật khẩu.");
                else if (_passwordHasher.VerifyHashedPassword(account, account.MatKhau, model.MatKhauHienTai) == PasswordVerificationResult.Failed)
                    ModelState.AddModelError(nameof(model.MatKhauHienTai), "Mật khẩu hiện tại không đúng.");

                if (string.IsNullOrWhiteSpace(model.MatKhauMoi))
                    ModelState.AddModelError(nameof(model.MatKhauMoi), "Nhập mật khẩu mới.");
                else if (model.MatKhauMoi.Length < 8 || model.MatKhauMoi.Length > 64)
                    ModelState.AddModelError(nameof(model.MatKhauMoi), "Mật khẩu mới phải từ 8 đến 64 ký tự.");
                else if (!Regex.IsMatch(model.MatKhauMoi, @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z\d]).+$"))
                    ModelState.AddModelError(nameof(model.MatKhauMoi), "Mật khẩu cần có chữ hoa, chữ thường, số và ký tự đặc biệt.");
            }

            if (!ModelState.IsValid)
                return View(model);

            var oldEmail = account.Email;
            var oldPhone = account.SoDienThoai;
            var roleName = account.VaiTro?.TenVaiTro;
            KhachHang? customerProfile = null;
            NhanVien? employeeProfile = null;

            if (roleName is "Nhân viên" or "Nhân viên thu ngân")
            {
                employeeProfile = await EmployeeAccountLinkService.FindForAccountAsync(_context, account, tracking: true);
            }
            else if (roleName is not ("Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân"))
            {
                if (!string.IsNullOrWhiteSpace(oldEmail))
                    customerProfile = await _context.KhachHangs.FirstOrDefaultAsync(customer => customer.Email == oldEmail);
                if (customerProfile == null && !string.IsNullOrWhiteSpace(oldPhone))
                    customerProfile = await _context.KhachHangs.FirstOrDefaultAsync(customer => customer.SoDienThoai == oldPhone);
            }

            account.HoTen = fullName;
            account.Email = email;
            account.SoDienThoai = phone;
            if (passwordChangeRequested)
                account.MatKhau = _passwordHasher.HashPassword(account, model.MatKhauMoi!);

            if (customerProfile != null)
            {
                customerProfile.HoTen = fullName;
                customerProfile.Email = email;
                customerProfile.SoDienThoai = phone;
            }
            if (employeeProfile != null)
            {
                employeeProfile.HoTen = fullName;
                employeeProfile.Email = email;
                employeeProfile.SoDienThoai = phone;
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(string.Empty, "Không thể lưu thay đổi. Hãy kiểm tra email hoặc số điện thoại rồi thử lại.");
                return View(model);
            }

            var authentication = await HttpContext.AuthenticateAsync("Cookies");
            if (authentication.Principal?.Identity is ClaimsIdentity identity)
            {
                foreach (var oldNameClaim in identity.FindAll(ClaimTypes.Name).ToList())
                    identity.RemoveClaim(oldNameClaim);
                identity.AddClaim(new Claim(ClaimTypes.Name, fullName));
                await HttpContext.SignInAsync("Cookies", authentication.Principal, authentication.Properties);
            }

            TempData["ProfileSuccess"] = passwordChangeRequested
                ? "Đã cập nhật thông tin và đổi mật khẩu thành công."
                : "Đã cập nhật thông tin tài khoản.";
            return RedirectToAction(nameof(Profile));
        }
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectAuthenticatedUser();
            return View();
        }

        private IActionResult RedirectAuthenticatedUser()
        {
            if (User.IsInRole("Admin") || User.IsInRole("Super Admin") || User.IsInRole("Quản trị viên") || User.IsInRole("Quản lý sân"))
                return RedirectToAction("Index", "Admin");
            if (User.IsInRole("Nhân viên") || User.IsInRole("Nhân viên thu ngân"))
                return RedirectToAction("Index", "NhanVien");
            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var tenDangNhap = model.TenDangNhap.Trim();
            var email = model.Email.Trim().ToLower();
            var soDienThoai = model.SoDienThoai.Trim();

            var biTrungTenDangNhap = await _context.NguoiDungs
                .AnyAsync(u => u.TenDangNhap.ToLower() == tenDangNhap.ToLower());

            if (biTrungTenDangNhap)
            {
                ModelState.AddModelError(nameof(model.TenDangNhap), "Tên đăng nhập này đã được sử dụng.");
                return View(model);
            }

            var biTrungEmail = await _context.NguoiDungs
                .AnyAsync(u => u.Email != null && u.Email.ToLower() == email);

            if (biTrungEmail)
            {
                ModelState.AddModelError(nameof(model.Email), "Email này đã được đăng ký.");
                return View(model);
            }

            var biTrungSoDienThoai = await _context.NguoiDungs
                .AnyAsync(u => u.SoDienThoai == soDienThoai);

            if (biTrungSoDienThoai)
            {
                ModelState.AddModelError(nameof(model.SoDienThoai), "Số điện thoại này đã được đăng ký.");
                return View(model);
            }

            // Tìm vai trò khách hàng; tạo vai trò nếu bảng VaiTro chưa có.
            var vaiTroKhachHang = await _context.VaiTros
                .FirstOrDefaultAsync(v =>
                    v.TenVaiTro == "Khách hàng" ||
                    v.TenVaiTro == "KhachHang");

            if (vaiTroKhachHang == null)
            {
                vaiTroKhachHang = new VaiTro { TenVaiTro = "Khách hàng" };
                _context.VaiTros.Add(vaiTroKhachHang);
                await _context.SaveChangesAsync();
            }

            var nguoiDungMoi = new NguoiDung
            {
                TenDangNhap = tenDangNhap,
                HoTen = model.HoTen.Trim(),
                Email = email,
                SoDienThoai = soDienThoai,
                TrangThai = true,
                MaVaiTro = vaiTroKhachHang.MaVaiTro
            };

            nguoiDungMoi.MatKhau = _passwordHasher.HashPassword(
                nguoiDungMoi,
                model.MatKhau);

            var khachHangMoi = new KhachHang
            {
                HoTen = nguoiDungMoi.HoTen,
                Email = email,
                SoDienThoai = soDienThoai,
                NgayTao = DateTime.Now,
                TrangThai = true
            };

            _context.NguoiDungs.Add(nguoiDungMoi);
            _context.KhachHangs.Add(khachHangMoi);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(string.Empty,
                    "Thông tin tài khoản đã tồn tại. Hãy kiểm tra tên đăng nhập, email hoặc số điện thoại.");
                return View(model);
            }

            TempData["ThongBao"] = "Đăng ký thành công. Bạn có thể đăng nhập.";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var lookup = model.EmailOrUsername.Trim().ToLowerInvariant();
            var user = await _context.NguoiDungs.AsNoTracking()
                .FirstOrDefaultAsync(u => u.TrangThai && (
                    u.TenDangNhap.ToLower() == lookup ||
                    (u.Email != null && u.Email.ToLower() == lookup)));

            if (user != null)
            {
                var fingerprint = ComputePasswordFingerprint(user.MatKhau);
                var payload = $"{user.MaNguoiDung}|{fingerprint}";
                var token = _resetProtector.Protect(payload, TimeSpan.FromMinutes(15));
                var resetUrl = Url.Action(nameof(ResetPassword), "Account", new { token }, Request.Scheme);

                _logger.LogInformation("Password reset requested for user {UserId}. Link: {ResetUrl}", user.MaNguoiDung, resetUrl);
                if (_environment.IsDevelopment() && !string.IsNullOrWhiteSpace(resetUrl))
                {
                    TempData["DevResetLink"] = resetUrl;
                }
            }

            TempData["ForgotPasswordSuccess"] = "Nếu thông tin khớp với tài khoản đang hoạt động, hướng dẫn đặt lại mật khẩu đã được tạo (hiệu lực 15 phút).";
            return RedirectToAction(nameof(ForgotPassword));
        }

        [HttpGet]
        public async Task<IActionResult> ResetPassword(string? token)
        {
            if (string.IsNullOrWhiteSpace(token) || await ResolveUserFromResetTokenAsync(token) == null)
            {
                ModelState.AddModelError(string.Empty, "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn. Vui lòng yêu cầu lại.");
                return View(nameof(ForgotPassword), new ForgotPasswordViewModel());
            }

            return View(new ResetPasswordViewModel { Token = token });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await ResolveUserFromResetTokenAsync(model.Token, tracking: true);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn. Vui lòng yêu cầu lại.");
                return View(nameof(ForgotPassword), new ForgotPasswordViewModel());
            }

            user.MatKhau = _passwordHasher.HashPassword(user, model.MatKhauMoi);
            _context.LichSus.Add(ActivityLogService.Create(
                user.MaNguoiDung,
                "Đặt lại mật khẩu",
                $"Tài khoản {user.TenDangNhap} đã đặt lại mật khẩu thành công."));
            await _context.SaveChangesAsync();

            TempData["ThongBao"] = "Đặt lại mật khẩu thành công. Bạn có thể đăng nhập bằng mật khẩu mới.";
            return RedirectToAction(nameof(Login));
        }

        private async Task<NguoiDung?> ResolveUserFromResetTokenAsync(string token, bool tracking = false)
        {
            try
            {
                var unprotected = _resetProtector.Unprotect(token, out _);
                var parts = unprotected.Split('|', 2);
                if (parts.Length != 2 || !int.TryParse(parts[0], out var userId))
                    return null;

                var query = tracking ? _context.NguoiDungs : _context.NguoiDungs.AsNoTracking();
                var user = await query.FirstOrDefaultAsync(u => u.MaNguoiDung == userId && u.TrangThai);
                if (user == null)
                    return null;

                var expected = ComputePasswordFingerprint(user.MatKhau);
                return CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expected),
                    Encoding.UTF8.GetBytes(parts[1]))
                    ? user
                    : null;
            }
            catch (CryptographicException)
            {
                return null;
            }
        }

        private static string ComputePasswordFingerprint(string hashedPassword)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(hashedPassword ?? string.Empty));
            return Convert.ToHexString(bytes)[..16];
        }

        [HttpGet]
        public IActionResult Logout() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Logout")]
        public async Task<IActionResult> LogoutPost()
        {
            await HttpContext.SignOutAsync("Cookies");
            return RedirectToAction("Index", "Home");
        }
    }
}
