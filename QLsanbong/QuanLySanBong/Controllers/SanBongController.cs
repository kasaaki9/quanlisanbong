using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;

public class SanBongController : Controller
{
    private const int BuocKhungGioPhut = BookingAvailabilityService.StartStepMinutes;
    private const double BanKinhTimSanGanKm = 15;
    private const string ChuaCapNhatDiaChi = "Chưa cập nhật địa chỉ";
    private static readonly int[] AllowedCourtSizes = [5, 7, 11];
    private static readonly List<string> TinhThanhOptions = TinhThanhVietNam.DanhSach;
    private readonly AppDbContext _db;
    private readonly BookingAvailabilityService _availability;

    public SanBongController(AppDbContext db, BookingAvailabilityService availability)
    {
        _db = db;
        _availability = availability;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? soNguoi, string? diaDiem, double? viDo, double? kinhDo)
    {
        var warnings = new List<string>();
        int? validatedSoNguoi = soNguoi;
        if (soNguoi.HasValue && !AllowedCourtSizes.Contains(soNguoi.Value))
        {
            validatedSoNguoi = null;
            warnings.Add("Loại sân không hợp lệ. Hệ thống chỉ hỗ trợ sân 5, 7 hoặc 11 người.");
        }

        var hasValidCoordinates = viDo is >= -90 and <= 90 && kinhDo is >= -180 and <= 180;
        if ((viDo.HasValue || kinhDo.HasValue) && !hasValidCoordinates)
        {
            warnings.Add("Tọa độ vị trí không hợp lệ (vĩ độ -90 đến 90, kinh độ -180 đến 180). Đang hiển thị tất cả sân.");
        }

        var query = _db.SanBongs.AsNoTracking().Include(s => s.LoaiSan).Include(s => s.BangGias)
            .Where(s => s.TrangThai == "Hoạt động");
        if (validatedSoNguoi.HasValue)
            query = query.Where(s => s.LoaiSan != null && s.LoaiSan.SoLuongToiDa == validatedSoNguoi.Value);
        if (!string.IsNullOrWhiteSpace(diaDiem))
        {
            var selectedLocation = diaDiem.Trim();
            var locationPattern = $"%{selectedLocation}%";
            query = query.Where(s => s.DiaChi != null && EF.Functions.Like(s.DiaChi, locationPattern));
        }

        var fields = await query.OrderByDescending(s => s.MaSan).ToListAsync();
        var model = new SanBongListViewModel
        {
            SoNguoi = validatedSoNguoi,
            DiaDiem = diaDiem,
            DiaDiemOptions = TinhThanhOptions,
            ViDoNguoiDung = hasValidCoordinates ? viDo : null,
            KinhDoNguoiDung = hasValidCoordinates ? kinhDo : null,
            BanKinhGanKm = BanKinhTimSanGanKm,
            FilterWarning = warnings.Count > 0 ? string.Join(" ", warnings) : null,
            SanBongs = fields.Select(s => new SanBongCardViewModel
            {
                MaSan = s.MaSan,
                TenSan = s.TenSan,
                TenLoaiSan = s.LoaiSan?.TenLoaiSan ?? "Sân bóng",
                SoNguoi = s.LoaiSan?.SoLuongToiDa ?? 0,
                MoTa = s.MoTa,
                DiaChi = string.IsNullOrWhiteSpace(s.DiaChi) ? ChuaCapNhatDiaChi : s.DiaChi,
                HinhAnh = !string.IsNullOrWhiteSpace(s.HinhAnh) ? s.HinhAnh : AnhMacDinh(s.LoaiSan?.SoLuongToiDa ?? 0),
                GiaTu = s.BangGias.Select(g => (decimal?)g.GiaTien).Min(),
                KhoangCachKm = hasValidCoordinates && s.ViDo.HasValue && s.KinhDo.HasValue
                    ? TinhKhoangCachKm(viDo!.Value, kinhDo!.Value, s.ViDo.Value, s.KinhDo.Value)
                    : null
            }).ToList()
        };
        if (hasValidCoordinates)
        {
            model.SanBongs = model.SanBongs
                .Where(court => court.KhoangCachKm.HasValue && court.KhoangCachKm.Value <= BanKinhTimSanGanKm)
                .OrderBy(court => court.KhoangCachKm)
                .ToList();
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> LichSan(
        DateTime? ngay,
        int? soNguoi,
        string? diaDiem,
        [FromServices] TimelineService timelineService,
        CancellationToken cancellationToken)
    {
        var model = await timelineService.BuildAsync(
            ngay, soNguoi, diaDiem, isAdminView: false, cancellationToken: cancellationToken);
        ViewData["Title"] = "Lịch sân trực quan";
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ChiTiet(int id, DateTime? ngay, int thoiLuongPhut = 60)
    {
        var field = await _db.SanBongs.AsNoTracking().Include(s => s.LoaiSan)
            .FirstOrDefaultAsync(s => s.MaSan == id && s.TrangThai == "Hoạt động");
        if (field == null) return NotFound();

        var businessNow = BookingAvailabilityService.BusinessNow;
        var businessToday = businessNow.Date;
        var maxDate = BookingAvailabilityService.BusinessMaxBookingDate;
        var selectedDate = ngay?.Date ?? businessToday;
        if (selectedDate < businessToday) selectedDate = businessToday;
        if (selectedDate > maxDate)
        {
            selectedDate = maxDate;
            TempData["BookingSelectionError"] = $"Hệ thống chỉ hỗ trợ đặt sân trước tối đa {BookingAvailabilityService.MaxAdvanceBookingDays} ngày (đến {maxDate:dd/MM/yyyy}).";
        }
        if (!LaThoiLuongHopLe(thoiLuongPhut)) thoiLuongPhut = 60;
        var prices = await _db.BangGias.AsNoTracking().Where(g => g.MaSan == id).ToListAsync();
        var dayType = selectedDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "Cuối tuần" : "Ngày thường";
        var dayPrices = prices.Where(p => string.IsNullOrWhiteSpace(p.LoaiNgay) || p.LoaiNgay is "Tất cả" or "Tất cả ngày" || p.LoaiNgay == dayType).ToList();
        var priceBands = dayPrices.Select(price => new BookingPriceBand(
            price.MaGia, price.GioBatDau, price.GioKetThuc, price.GiaTien, price.LoaiNgay)).ToList();
        var reservations = await _db.PhieuDatSans.AsNoTracking()
            .Where(p => p.MaSan == id && p.NgayDat == selectedDate)
            .Select(p => new BookingInterval(p.MaPhieu, p.GioBatDau, p.GioKetThuc, p.TrangThai))
            .ToListAsync();
        var currentTime = businessNow.TimeOfDay;

        var possibleStarts = dayPrices
            .Where(price => price.GioKetThuc > price.GioBatDau)
            .SelectMany(price =>
            {
                var count = (int)Math.Ceiling((price.GioKetThuc - price.GioBatDau).TotalMinutes / BuocKhungGioPhut);
                return Enumerable.Range(0, count)
                    .Select(index => price.GioBatDau.Add(TimeSpan.FromMinutes(index * BuocKhungGioPhut)))
                    .Where(start => start < price.GioKetThuc);
            })
            .Distinct()
            .OrderBy(start => start)
            .ToList();
        var minBookingStart = businessNow.DateTime.AddMinutes(BookingAvailabilityService.MinimumLeadTimeMinutes);
        var slots = new List<SanBongSlotViewModel>();
        foreach (var start in possibleStarts)
        {
            var slotStartDateTime = selectedDate.Add(start);
            var isPast = slotStartDateTime <= businessNow.DateTime;
            var isTooSoon = !isPast && slotStartDateTime < minBookingStart;
            var durationOptions = new List<SanBongDurationOptionViewModel>();
            foreach (var durationMinutes in BookingAvailabilityService.AllowedDurations)
            {
                var end = start + TimeSpan.FromMinutes(durationMinutes);
                var hasPrice = BookingAvailabilityService.TryCalculatePrice(
                    priceBands, selectedDate, start, end, out var totalPrice, out _, out _);
                var isBooked = BookingAvailabilityService.HasConflict(reservations, start, end);
                var status = isPast ? "da-qua-gio"
                    : isTooSoon ? "qua-sat-gio"
                    : isBooked ? "da-dat"
                    : hasPrice ? "con-trong"
                    : "ngoai-gio";
                durationOptions.Add(new SanBongDurationOptionViewModel
                {
                    Phut = durationMinutes,
                    TongTien = hasPrice ? totalPrice : 0,
                    TrongGioHoatDong = hasPrice,
                    ConTrong = hasPrice && !isBooked && !isPast && !isTooSoon,
                    TrangThai = status
                });
            }

            var currentOption = durationOptions.First(option => option.Phut == thoiLuongPhut);
            if (!durationOptions.Any(option => option.TrongGioHoatDong)) continue;
            var endTime = start + TimeSpan.FromMinutes(thoiLuongPhut);
            slots.Add(new SanBongSlotViewModel
            {
                BatDau = start,
                KetThuc = endTime,
                GiaMoiGio = currentOption.TrongGioHoatDong
                    ? currentOption.TongTien / (thoiLuongPhut / 60m)
                    : 0,
                TongTien = currentOption.TongTien,
                ConTrong = currentOption.ConTrong,
                DaQuaGio = isPast,
                QuaSatGio = isTooSoon,
                NgoaiGio = !currentOption.TrongGioHoatDong,
                ThoiLuongOptions = durationOptions
            });
        }

        var signedInUserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId) ? parsedUserId : 0;
        var canReview = false;
        if (signedInUserId != 0)
        {
            var pastCompletedBookings = await _db.PhieuDatSans.AsNoTracking()
                .Where(booking => booking.MaSan == id && booking.MaNguoiDungDat == signedInUserId &&
                    booking.TrangThai == "Đã hoàn thành" && booking.NgayDat < DateTime.Today.AddDays(1))
                .Select(booking => new { booking.NgayDat, booking.GioKetThuc })
                .ToListAsync();
            canReview = pastCompletedBookings.Any(booking => booking.NgayDat.Date.Add(booking.GioKetThuc) <= DateTime.Now);
        }
        var reviewQuery = _db.DanhGias.AsNoTracking().Where(r => r.MaSan == id && r.TrangThai == "Đã duyệt" &&
            r.MaPhieu != null && r.PhieuDatSan != null && r.PhieuDatSan.MaSan == r.MaSan &&
            r.PhieuDatSan.MaNguoiDungDat == r.MaNguoiDung && r.PhieuDatSan.TrangThai == "Đã hoàn thành" &&
            (r.PhieuDatSan.NgayDat < DateTime.Today ||
             (r.PhieuDatSan.NgayDat == DateTime.Today && r.PhieuDatSan.GioKetThuc <= DateTime.Now.TimeOfDay)));
        var reviewStats = await reviewQuery.Select(r => (double?)r.SoSao).AverageAsync();
        var reviews = await reviewQuery.Include(r => r.NguoiDung).OrderByDescending(r => r.NgayDanhGia).Take(12)
            .Select(r => new SanBongReviewViewModel
            {
                MaDanhGia = r.MaDanhGia,
                MaNguoiDung = r.MaNguoiDung,
                LaCuaToi = signedInUserId != 0 && r.MaNguoiDung == signedInUserId,
                TenNguoiDung = r.NguoiDung != null ? r.NguoiDung.HoTen : "Người chơi",
                SoSao = r.SoSao,
                NoiDung = r.NoiDung ?? "",
                NgayDanhGia = r.NgayDanhGia
            }).ToListAsync();

        const string sampleMarker = "[Dữ liệu mẫu]";
        foreach (var review in reviews)
        {
            if (review.NoiDung.StartsWith(sampleMarker, StringComparison.OrdinalIgnoreCase))
                review.NoiDung = review.NoiDung[sampleMarker.Length..].TrimStart();
        }

        var model = new SanBongDetailViewModel
        {
            MaSan = field.MaSan,
            TenSan = field.TenSan,
            TenLoaiSan = field.LoaiSan?.TenLoaiSan ?? "Sân bóng",
            SoNguoi = field.LoaiSan?.SoLuongToiDa ?? 0,
            MoTa = field.MoTa,
            DiaChi = string.IsNullOrWhiteSpace(field.DiaChi) ? ChuaCapNhatDiaChi : field.DiaChi,
            ViDo = field.ViDo,
            KinhDo = field.KinhDo,
            HinhAnh = !string.IsNullOrWhiteSpace(field.HinhAnh) ? field.HinhAnh : AnhMacDinh(field.LoaiSan?.SoLuongToiDa ?? 0),
            NgayChoi = selectedDate,
            ThoiLuongPhut = thoiLuongPhut,
            GiaTu = dayPrices.Select(p => (decimal?)p.GiaTien).Min(),
            DiemTrungBinh = reviewStats ?? 0,
            SoDanhGia = await reviewQuery.CountAsync(),
            CoTheDanhGia = canReview,
            KhungGios = slots,
            DanhGias = reviews
        };

        return View(model);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> ThanhToan(int maSan, DateTime ngayDat, TimeSpan gioBatDau, TimeSpan gioKetThuc)
    {
        var model = await TaoThongTinThanhToanAsync(maSan, ngayDat, gioBatDau, gioKetThuc);
        if (model == null)
        {
            var courtExistsAndActive = await _db.SanBongs.AsNoTracking()
                .AnyAsync(s => s.MaSan == maSan && s.TrangThai == "Hoạt động");
            if (!courtExistsAndActive)
                return NotFound();

            var availability = await _availability.CheckAsync(maSan, ngayDat, gioBatDau, gioKetThuc);
            TempData["BookingSelectionError"] = availability.Error ?? "Khung giờ này không còn khả dụng. Hãy chọn lại khung giờ.";
            var duration = (int)(gioKetThuc - gioBatDau).TotalMinutes;
            var safeDate = ngayDat.Date < BookingAvailabilityService.BusinessToday
                ? BookingAvailabilityService.BusinessToday
                : ngayDat.Date > BookingAvailabilityService.BusinessMaxBookingDate
                    ? BookingAvailabilityService.BusinessMaxBookingDate
                    : ngayDat.Date;
            return RedirectToAction(nameof(ChiTiet), new
            {
                id = maSan,
                ngay = safeDate.ToString("yyyy-MM-dd"),
                thoiLuongPhut = LaThoiLuongHopLe(duration) ? duration : 60
            });
        }
        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ThanhToan(DatSanThanhToanViewModel input)
    {
        var checkout = await TaoThongTinThanhToanAsync(input.MaSan, input.NgayDat, input.GioBatDau, input.GioKetThuc);
        if (checkout == null)
            return RedirectToAction(nameof(ChiTiet), new { id = input.MaSan, ngay = input.NgayDat.ToString("yyyy-MM-dd") });

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Challenge();
        var user = await _db.NguoiDungs.FirstOrDefaultAsync(u => u.MaNguoiDung == userId && u.TrangThai);
        if (user == null) return Challenge();

        input.DichVuOptions ??= new List<DatSanDichVuOptionViewModel>();
        foreach (var option in checkout.DichVuOptions)
            option.SoLuongChon = input.DichVuOptions.FirstOrDefault(x => x.MaDichVu == option.MaDichVu)?.SoLuongChon ?? 0;
        var requestedServices = input.DichVuOptions.Where(x => x.SoLuongChon > 0).ToList();
        if (input.DichVuOptions.Any(x => x.SoLuongChon < 0) ||
            input.DichVuOptions.Select(x => x.MaDichVu).Distinct().Count() != input.DichVuOptions.Count)
        {
            checkout.LoiLich = "Danh sách dịch vụ không hợp lệ. Vui lòng chọn lại.";
            return View(checkout);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var finalAvailability = await _availability.CheckAsync(checkout.MaSan, checkout.NgayDat,
            checkout.GioBatDau, checkout.GioKetThuc);
        if (!finalAvailability.IsAvailable)
        {
            checkout.LoiLich = finalAvailability.Error ?? "Khung giờ này không còn khả dụng. Vui lòng chọn lại.";
            return View(checkout);
        }
        checkout.GiaMoiGio = finalAvailability.HourlyPrice!.Value;
        checkout.TongTien = finalAvailability.TotalPrice!.Value;
        var serviceIds = requestedServices.Select(x => x.MaDichVu).ToList();
        var services = serviceIds.Count == 0
            ? new List<DichVu>()
            : await _db.DichVus.Where(x => serviceIds.Contains(x.MaDichVu)).ToListAsync();
        if (services.Count != serviceIds.Count || requestedServices.Any(selection =>
                services.FirstOrDefault(service => service.MaDichVu == selection.MaDichVu) is not { } service ||
                selection.SoLuongChon > service.SoLuongTon))
        {
            checkout.LoiLich = "Một dịch vụ vừa hết hàng hoặc không đủ số lượng. Vui lòng chọn lại.";
            return View(checkout);
        }

        var selectedServices = requestedServices.Select(selection =>
        {
            var service = services.Single(x => x.MaDichVu == selection.MaDichVu);
            return (Service: service, Quantity: selection.SoLuongChon);
        }).ToList();
        checkout.TongTienDichVu = selectedServices.Sum(x => x.Service.DonGia * x.Quantity);
        var customer = await TimKhachHangAsync(user);
        if (customer == null)
        {
            customer = new KhachHang
            {
                HoTen = user.HoTen,
                Email = user.Email,
                SoDienThoai = user.SoDienThoai,
                NgayTao = DateTime.Now,
                TrangThai = true
            };
            _db.KhachHangs.Add(customer);
            await _db.SaveChangesAsync();
        }

        var booking = new PhieuDatSan
        {
            MaKhachHang = customer.MaKhachHang,
            MaNguoiDungDat = user.MaNguoiDung,
            MaSan = checkout.MaSan,
            NgayDat = checkout.NgayDat.Date,
            GioBatDau = checkout.GioBatDau,
            GioKetThuc = checkout.GioKetThuc,
            TongTienSan = checkout.TongTien,
            TrangThai = "Chờ xác nhận",
            GhiChu = "Thanh toán sau khi trận đấu hoàn tất.",
            NgayTao = DateTime.Now
        };
        _db.PhieuDatSans.Add(booking);
        await _db.SaveChangesAsync();
        foreach (var selection in selectedServices)
        {
            selection.Service.SoLuongTon -= selection.Quantity;
            _db.PhieuDatSanDichVus.Add(new PhieuDatSanDichVu
            {
                MaPhieu = booking.MaPhieu,
                MaDichVu = selection.Service.MaDichVu,
                TenDichVu = selection.Service.TenDichVu,
                DonViTinh = selection.Service.DonViTinh,
                SoLuong = selection.Quantity,
                DonGia = selection.Service.DonGia
            });
        }
        _db.LichSus.Add(ActivityLogService.Create(
            user.MaNguoiDung,
            "Đặt sân",
            $"Đặt phiếu #{booking.MaPhieu} tại {checkout.TenSan}, {booking.NgayDat:dd/MM/yyyy} {booking.GioBatDau:hh\\:mm}–{booking.GioKetThuc:hh\\:mm}; chọn {selectedServices.Count} dịch vụ, thanh toán sau trận.",
            null,
            booking.MaSan,
            booking.MaPhieu));
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RedirectToAction(nameof(DatThanhCong), new { id = booking.MaPhieu });
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> DatThanhCong(int id)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Challenge();
        var user = await _db.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(u => u.MaNguoiDung == userId);
        if (user == null) return Challenge();
        var bookingQuery = _db.PhieuDatSans.AsNoTracking()
            .Include(p => p.SanBong)
            .Include(p => p.DichVuDatSans)
            .Where(p => p.MaPhieu == id);
        var booking = await bookingQuery.FirstOrDefaultAsync(p => p.MaNguoiDungDat == userId);
        if (booking == null)
        {
            var customer = await TimKhachHangAsync(user);
            if (customer != null)
                booking = await bookingQuery.FirstOrDefaultAsync(p => p.MaKhachHang == customer.MaKhachHang);
        }
        if (booking == null) return NotFound();
        return View(new DatSanHoanTatViewModel
        {
            MaPhieu = booking.MaPhieu,
            TenSan = booking.SanBong?.TenSan ?? "Sân bóng",
            NgayDat = booking.NgayDat,
            GioBatDau = booking.GioBatDau,
            GioKetThuc = booking.GioKetThuc,
            TongTien = booking.TongTienSan,
            TongTienDichVu = booking.DichVuDatSans.Sum(x => x.SoLuong * x.DonGia),
            TrangThai = booking.TrangThai,
            PhuongThuc = "Thanh toán sau khi trận đấu hoàn tất"
        });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuiDanhGia(int maSan, int soSao, string? noiDung)
    {
        if (soSao is < 1 or > 5 || !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return RedirectToAction(nameof(ChiTiet), new { id = maSan });
        var user = await _db.NguoiDungs.FirstOrDefaultAsync(u => u.MaNguoiDung == userId && u.TrangThai);
        if (user == null) return Challenge();
        var completedBookings = await _db.PhieuDatSans.AsNoTracking()
            .Where(booking => booking.MaSan == maSan && booking.MaNguoiDungDat == userId &&
                booking.TrangThai == "Đã hoàn thành" && booking.NgayDat < DateTime.Today.AddDays(1))
            .Select(booking => new { booking.MaPhieu, booking.NgayDat, booking.GioKetThuc })
            .ToListAsync();
        var eligibleBooking = completedBookings
            .Where(booking => booking.NgayDat.Date.Add(booking.GioKetThuc) <= DateTime.Now)
            .OrderByDescending(booking => booking.NgayDat)
            .FirstOrDefault();
        if (eligibleBooking == null)
        {
            TempData["ReviewMessage"] = "Bạn chỉ có thể đánh giá sân sau khi hoàn thành một lượt chơi tại đây.";
            return RedirectToReviewSection(maSan);
        }
        var review = await _db.DanhGias.FirstOrDefaultAsync(r => r.MaSan == maSan && r.MaNguoiDung == userId);
        if (review == null)
        {
            review = new DanhGia { MaSan = maSan, MaNguoiDung = user.MaNguoiDung };
            _db.DanhGias.Add(review);
        }
        review.SoSao = soSao;
        review.MaPhieu = eligibleBooking.MaPhieu;
        review.NoiDung = string.IsNullOrWhiteSpace(noiDung) ? null : noiDung.Trim()[..Math.Min(noiDung.Trim().Length, 500)];
        review.NgayDanhGia = DateTime.Now;
        review.TrangThai = "Chờ duyệt";
        review.LyDoAn = null;
        await _db.SaveChangesAsync();
        TempData["ReviewMessage"] = "Đã gửi đánh giá. Nội dung sẽ hiển thị sau khi được kiểm duyệt.";
        return RedirectToAction(nameof(ChiTiet), new { id = maSan, ngay = DateTime.Today.ToString("yyyy-MM-dd") });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BaoCaoDanhGia(int maDanhGia, string? lyDo)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Challenge();
        var review = await _db.DanhGias.FirstOrDefaultAsync(item => item.MaDanhGia == maDanhGia && item.TrangThai == "Đã duyệt");
        if (review == null) return NotFound();
        if (review.MaNguoiDung == userId)
        {
            TempData["ReviewMessage"] = "Bạn không thể báo cáo đánh giá của chính mình.";
            return RedirectToReviewSection(review.MaSan);
        }
        var accountExists = await _db.NguoiDungs.AnyAsync(account => account.MaNguoiDung == userId && account.TrangThai);
        if (!accountExists) return Challenge();
        var trimmedReason = lyDo?.Trim();
        var allowedReasons = new[] { "Nội dung không phù hợp", "Spam hoặc quảng cáo", "Thông tin sai lệch", "Khác" };
        if (trimmedReason == null || !allowedReasons.Contains(trimmedReason, StringComparer.Ordinal) || trimmedReason.Length > 300)
        {
            TempData["ReviewMessage"] = "Vui lòng chọn lý do báo cáo hợp lệ.";
            return RedirectToReviewSection(review.MaSan);
        }
        var previousReportCount = await _db.BaoCaoDanhGias.CountAsync(report => report.MaDanhGia == maDanhGia);
        if (await _db.BaoCaoDanhGias.AnyAsync(report => report.MaDanhGia == maDanhGia && report.MaNguoiDung == userId))
        {
            TempData["ReviewMessage"] = "Bạn đã báo cáo đánh giá này rồi.";
            return RedirectToReviewSection(review.MaSan);
        }
        var report = new BaoCaoDanhGia { MaDanhGia = maDanhGia, MaNguoiDung = userId, LyDo = trimmedReason };
        _db.BaoCaoDanhGias.Add(report);
        if (previousReportCount + 1 >= 2)
        {
            review.TrangThai = "Chờ duyệt";
            review.LyDoAn = "Tạm ẩn tự động sau khi nhận nhiều báo cáo; cần quản trị viên kiểm duyệt.";
        }
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            _db.Entry(report).State = EntityState.Detached;
            TempData["ReviewMessage"] = "Bạn đã gửi báo cáo đánh giá này rồi.";
            return RedirectToReviewSection(review.MaSan);
        }
        TempData["ReviewMessage"] = "Đã gửi báo cáo. Cảm ơn bạn đã giúp kiểm duyệt nội dung.";
        return RedirectToReviewSection(review.MaSan);
    }

    private async Task<DatSanThanhToanViewModel?> TaoThongTinThanhToanAsync(int maSan, DateTime ngayDat, TimeSpan start, TimeSpan end)
    {
        var field = await _db.SanBongs.AsNoTracking().Include(s => s.LoaiSan)
            .FirstOrDefaultAsync(s => s.MaSan == maSan && s.TrangThai == "Hoạt động");
        if (field == null) return null;
        var availability = await _availability.CheckAsync(maSan, ngayDat, start, end);
        if (!availability.IsAvailable || !availability.HourlyPrice.HasValue || !availability.TotalPrice.HasValue) return null;
        var availableServices = await _db.DichVus.AsNoTracking().Where(x => x.SoLuongTon > 0)
            .OrderBy(x => x.TenDichVu)
            .Select(x => new DatSanDichVuOptionViewModel
            {
                MaDichVu = x.MaDichVu,
                TenDichVu = x.TenDichVu,
                DonViTinh = x.DonViTinh,
                DonGia = x.DonGia,
                SoLuongTon = x.SoLuongTon
            }).ToListAsync();
        return new DatSanThanhToanViewModel
        {
            MaSan = field.MaSan,
            TenSan = field.TenSan,
            TenLoaiSan = field.LoaiSan?.TenLoaiSan ?? "Sân bóng",
            HinhAnh = !string.IsNullOrWhiteSpace(field.HinhAnh) ? field.HinhAnh : AnhMacDinh(field.LoaiSan?.SoLuongToiDa ?? 0),
            NgayDat = ngayDat.Date,
            GioBatDau = start,
            GioKetThuc = end,
            GiaMoiGio = availability.HourlyPrice.Value,
            TongTien = availability.TotalPrice.Value,
            DichVuOptions = availableServices
        };
    }

    private async Task<KhachHang?> TimKhachHangAsync(NguoiDung user)
    {
        if (user.Email == null && user.SoDienThoai == null) return null;
        return await _db.KhachHangs.FirstOrDefaultAsync(k =>
            (user.Email != null && k.Email == user.Email) ||
            (user.SoDienThoai != null && k.SoDienThoai == user.SoDienThoai));
    }

    private IActionResult RedirectToReviewSection(int courtId)
    {
        var path = Url.Action(nameof(ChiTiet), new { id = courtId }) ?? $"/SanBong/ChiTiet/{courtId}";
        return Redirect(path + "#reviews");
    }

    private static bool LaThoiLuongHopLe(int minutes) => BookingAvailabilityService.IsDurationAllowed(minutes);

    private static string AnhMacDinh(int soNguoi) => soNguoi switch
    {
        5 => "https://images.unsplash.com/photo-1522778119026-d647f0596c20?auto=format&fit=crop&w=1200&q=80",
        7 => "https://images.unsplash.com/photo-1518604666860-9ed391f76460?auto=format&fit=crop&w=1200&q=80",
        11 => "https://images.unsplash.com/photo-1729843352938-0e10fbf96585?auto=format&fit=crop&w=1200&q=80",
        _ => "https://images.unsplash.com/photo-1522778119026-d647f0596c20?auto=format&fit=crop&w=1200&q=80"
    };

    private static double TinhKhoangCachKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double radiusKm = 6371;
        var dLat = Math.PI / 180 * (lat2 - lat1);
        var dLon = Math.PI / 180 * (lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(Math.PI / 180 * lat1) * Math.Cos(Math.PI / 180 * lat2) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return radiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
}
