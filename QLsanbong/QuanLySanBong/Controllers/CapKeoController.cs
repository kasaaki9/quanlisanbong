using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;

public class CapKeoController : Controller
{
    private static readonly string[] AllowedLevels = ["Vui vẻ", "Trung bình", "Khá - Căng"];
    private static readonly string[] AllowedSplits = ["Chia đôi 50-50", "Thua chịu 70-30", "Đội chủ bao sân", "Thỏa thuận"];
    private readonly AppDbContext _db;

    public CapKeoController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(int? soNguoi, string? trinhDo, string? tab, string? tuKhoa, CancellationToken cancellationToken)
    {
        var businessNow = BookingAvailabilityService.BusinessNow.DateTime;
        var today = businessNow.Date;
        var currentUserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : (int?)null;

        var selectedTab = tab?.ToLowerInvariant() switch
        {
            "matched" => "matched",
            "mine" when currentUserId.HasValue => "mine",
            _ => "open"
        };

        var allActiveKeos = await _db.KeoDaus.AsNoTracking()
            .Include(k => k.SanBong).ThenInclude(s => s!.LoaiSan)
            .Include(k => k.NguoiDang)
            .Where(k => k.TrangThai != "Đã hủy")
            .OrderBy(k => k.NgayThiDau)
            .ThenBy(k => k.GioBatDau)
            .ToListAsync(cancellationToken);

        var upcomingKeos = allActiveKeos
            .Where(k => k.NgayThiDau.Date.Add(k.GioKetThuc) >= businessNow || selectedTab == "mine")
            .ToList();

        var openCount = allActiveKeos.Count(k => k.TrangThai == "Đang tìm đối" && k.NgayThiDau.Date.Add(k.GioBatDau) > businessNow);
        var todayCount = allActiveKeos.Count(k => k.TrangThai == "Đang tìm đối" && k.NgayThiDau.Date == today && k.NgayThiDau.Date.Add(k.GioBatDau) > businessNow);
        var matchedCount = allActiveKeos.Count(k => k.TrangThai == "Đã chốt kèo" && k.NgayThiDau.Date >= today);

        IEnumerable<KeoDau> filtered = upcomingKeos;
        filtered = selectedTab switch
        {
            "matched" => filtered.Where(k => k.TrangThai == "Đã chốt kèo"),
            "mine" when currentUserId.HasValue => allActiveKeos.Where(k => k.MaNguoiDang == currentUserId.Value || k.MaNguoiNhan == currentUserId.Value)
                .OrderByDescending(k => k.NgayTao),
            _ => filtered.Where(k => k.TrangThai == "Đang tìm đối" && k.NgayThiDau.Date.Add(k.GioBatDau) > businessNow)
        };

        if (soNguoi is 5 or 7 or 11)
            filtered = filtered.Where(k => k.SanBong?.LoaiSan?.SoLuongToiDa == soNguoi.Value);

        if (!string.IsNullOrWhiteSpace(trinhDo) && AllowedLevels.Contains(trinhDo))
            filtered = filtered.Where(k => k.TrinhDo == trinhDo);

        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            var q = tuKhoa.Trim();
            filtered = filtered.Where(k =>
                k.TenDoiChu.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (k.SanBong?.TenSan.Contains(q, StringComparison.OrdinalIgnoreCase) == true) ||
                (k.SanBong?.DiaChi?.Contains(q, StringComparison.OrdinalIgnoreCase) == true) ||
                (k.MoTa?.Contains(q, StringComparison.OrdinalIgnoreCase) == true));
        }

        var sanOptions = await _db.SanBongs.AsNoTracking()
            .Include(s => s.LoaiSan)
            .Where(s => s.TrangThai == "Hoạt động")
            .OrderBy(s => s.LoaiSan != null ? s.LoaiSan.SoLuongToiDa : 99)
            .ThenBy(s => s.TenSan)
            .Select(s => new SelectListItem(
                $"{s.TenSan} ({(s.LoaiSan != null ? s.LoaiSan.SoLuongToiDa : 0)} người)",
                s.MaSan.ToString()))
            .ToListAsync(cancellationToken);

        string? defaultName = null;
        string? defaultPhone = null;
        var myUpcomingBookings = new List<MyBookingOptionViewModel>();

        if (currentUserId.HasValue)
        {
            var user = await _db.NguoiDungs.AsNoTracking()
                .FirstOrDefaultAsync(u => u.MaNguoiDung == currentUserId.Value && u.TrangThai, cancellationToken);
            if (user != null)
            {
                defaultName = $"FC {user.HoTen.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? user.HoTen}";
                defaultPhone = user.SoDienThoai;

                var bookings = await _db.PhieuDatSans.AsNoTracking()
                    .Include(p => p.SanBong)
                    .Where(p => p.MaNguoiDungDat == user.MaNguoiDung &&
                                p.NgayDat >= today &&
                                (p.TrangThai == "Chờ xác nhận" || p.TrangThai == "Đã xác nhận"))
                    .OrderBy(p => p.NgayDat)
                    .ThenBy(p => p.GioBatDau)
                    .ToListAsync(cancellationToken);

                myUpcomingBookings = bookings
                    .Where(p => p.NgayDat.Date.Add(p.GioBatDau) > businessNow)
                    .Select(p => new MyBookingOptionViewModel
                    {
                        MaPhieu = p.MaPhieu,
                        MaSan = p.MaSan,
                        Label = $"#{p.MaPhieu} · {p.SanBong?.TenSan} · {p.NgayDat:dd/MM} ({p.GioBatDau:hh\\:mm}–{p.GioKetThuc:hh\\:mm})",
                        Ngay = p.NgayDat.ToString("yyyy-MM-dd"),
                        GioBatDau = p.GioBatDau.ToString(@"hh\:mm"),
                        GioKetThuc = p.GioKetThuc.ToString(@"hh\:mm")
                    })
                    .ToList();
            }
        }

        var model = new CapKeoIndexViewModel
        {
            SoNguoi = soNguoi is 5 or 7 or 11 ? soNguoi : null,
            TrinhDo = trinhDo,
            Tab = selectedTab,
            TuKhoa = tuKhoa,
            OpenCount = openCount,
            TodayCount = todayCount,
            MatchedCount = matchedCount,
            CurrentUserId = currentUserId,
            DefaultHostName = defaultName,
            DefaultHostPhone = defaultPhone,
            SanOptions = sanOptions,
            MyUpcomingBookings = myUpcomingBookings,
            Keos = filtered.Select(k => new KeoDauCardViewModel
            {
                MaKeo = k.MaKeo,
                MaNguoiDang = k.MaNguoiDang,
                MaNguoiNhan = k.MaNguoiNhan,
                MaPhieuDatSan = k.MaPhieuDatSan,
                MaSan = k.MaSan,
                TenSan = k.SanBong?.TenSan ?? "Sân bóng",
                DiaChiSan = string.IsNullOrWhiteSpace(k.SanBong?.DiaChi) ? "Chưa cập nhật địa chỉ" : k.SanBong!.DiaChi!,
                SoNguoi = k.SanBong?.LoaiSan?.SoLuongToiDa ?? 0,
                NgayThiDau = k.NgayThiDau,
                GioBatDau = k.GioBatDau,
                GioKetThuc = k.GioKetThuc,
                TenDoiChu = k.TenDoiChu,
                TenNguoiDang = k.NguoiDang?.HoTen ?? "Đội trưởng",
                SoDienThoaiLienHe = k.SoDienThoaiLienHe,
                TrinhDo = k.TrinhDo,
                TiLeChiaTien = k.TiLeChiaTien,
                MoTa = k.MoTa,
                TrangThai = k.TrangThai,
                TenDoiKhach = k.TenDoiKhach,
                SoDienThoaiKhach = k.SoDienThoaiKhach,
                GhiChuNhanKeo = k.GhiChuNhanKeo,
                NgayTao = k.NgayTao,
                DaQuaGio = k.NgayThiDau.Date.Add(k.GioBatDau) <= businessNow
            }).ToList()
        };

        ViewData["Title"] = "Tìm đối · Cáp kèo";
        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TaoKeo(TaoKeoDauRequest request)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return RedirectToAction("Login", "Account");

        if (!ModelState.IsValid)
        {
            TempData["CapKeoError"] = "Vui lòng điền đầy đủ thông tin bắt buộc để đăng kèo.";
            return RedirectToAction(nameof(Index));
        }

        var businessNow = BookingAvailabilityService.BusinessNow.DateTime;
        var matchDate = request.NgayThiDau.Date;
        if (request.GioKetThuc <= request.GioBatDau)
        {
            TempData["CapKeoError"] = "Giờ kết thúc phải lớn hơn giờ bắt đầu.";
            return RedirectToAction(nameof(Index));
        }

        if (matchDate.Add(request.GioBatDau) <= businessNow)
        {
            TempData["CapKeoError"] = "Thời gian thi đấu phải ở trong tương lai.";
            return RedirectToAction(nameof(Index));
        }

        var court = await _db.SanBongs.AsNoTracking()
            .FirstOrDefaultAsync(s => s.MaSan == request.MaSan && s.TrangThai == "Hoạt động");
        if (court == null)
        {
            TempData["CapKeoError"] = "Sân bóng đã chọn không còn hoạt động.";
            return RedirectToAction(nameof(Index));
        }

        int? linkedBookingId = null;
        if (request.MaPhieuDatSan.HasValue)
        {
            var booking = await _db.PhieuDatSans.AsNoTracking()
                .FirstOrDefaultAsync(p => p.MaPhieu == request.MaPhieuDatSan.Value && p.MaNguoiDungDat == userId);
            if (booking != null)
            {
                linkedBookingId = booking.MaPhieu;
                matchDate = booking.NgayDat.Date;
                request.MaSan = booking.MaSan;
                request.GioBatDau = booking.GioBatDau;
                request.GioKetThuc = booking.GioKetThuc;
            }
        }

        var level = AllowedLevels.Contains(request.TrinhDo) ? request.TrinhDo : "Trung bình";
        var split = AllowedSplits.Contains(request.TiLeChiaTien) ? request.TiLeChiaTien : "Chia đôi 50-50";

        var keo = new KeoDau
        {
            MaNguoiDang = userId,
            MaPhieuDatSan = linkedBookingId,
            MaSan = request.MaSan,
            NgayThiDau = matchDate,
            GioBatDau = request.GioBatDau,
            GioKetThuc = request.GioKetThuc,
            TenDoiChu = request.TenDoiChu.Trim(),
            SoDienThoaiLienHe = request.SoDienThoaiLienHe.Trim(),
            TrinhDo = level,
            TiLeChiaTien = split,
            MoTa = string.IsNullOrWhiteSpace(request.MoTa) ? null : request.MoTa.Trim(),
            TrangThai = "Đang tìm đối",
            NgayTao = DateTime.Now
        };

        _db.KeoDaus.Add(keo);
        await _db.SaveChangesAsync();

        _db.LichSus.Add(ActivityLogService.Create(
            userId,
            "Đăng tin tìm đối",
            $"Đăng kèo #{keo.MaKeo} ({keo.TenDoiChu}) tại {court.TenSan}, {keo.NgayThiDau:dd/MM/yyyy} {keo.GioBatDau:hh\\:mm}–{keo.GioKetThuc:hh\\:mm}.",
            fieldId: keo.MaSan,
            bookingId: keo.MaPhieuDatSan));
        await _db.SaveChangesAsync();

        TempData["CapKeoSuccess"] = $"Đã đăng kèo #{keo.MaKeo} thành công! Các đội khác có thể bấm nhận kèo ngay bây giờ.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NhanKeo(NhanKeoRequest request)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return RedirectToAction("Login", "Account");

        if (!ModelState.IsValid)
        {
            TempData["CapKeoError"] = "Vui lòng nhập tên đội và số điện thoại để nhận kèo.";
            return RedirectToAction(nameof(Index));
        }

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var keo = await _db.KeoDaus
            .Include(k => k.SanBong)
            .FirstOrDefaultAsync(k => k.MaKeo == request.MaKeo);
        if (keo == null)
        {
            TempData["CapKeoError"] = "Không tìm thấy kèo đấu này.";
            return RedirectToAction(nameof(Index));
        }

        if (keo.MaNguoiDang == userId)
        {
            TempData["CapKeoError"] = "Bạn không thể tự nhận kèo do chính mình đăng.";
            return RedirectToAction(nameof(Index));
        }

        if (keo.TrangThai != "Đang tìm đối")
        {
            TempData["CapKeoError"] = "Kèo này đã có đội khác nhận hoặc đã bị hủy.";
            return RedirectToAction(nameof(Index));
        }

        if (keo.NgayThiDau.Date.Add(keo.GioBatDau) <= BookingAvailabilityService.BusinessNow.DateTime)
        {
            TempData["CapKeoError"] = "Kèo đấu này đã qua giờ bóng lăn.";
            return RedirectToAction(nameof(Index));
        }

        keo.MaNguoiNhan = userId;
        keo.TenDoiKhach = request.TenDoiKhach.Trim();
        keo.SoDienThoaiKhach = request.SoDienThoaiKhach.Trim();
        keo.GhiChuNhanKeo = string.IsNullOrWhiteSpace(request.GhiChuNhanKeo) ? null : request.GhiChuNhanKeo.Trim();
        keo.TrangThai = "Đã chốt kèo";
        keo.NgayChot = DateTime.Now;

        var sanTen = keo.SanBong?.TenSan ?? "Sân bóng";
        var timeInfo = $"{keo.NgayThiDau:dd/MM/yyyy} ({keo.GioBatDau:hh\\:mm}–{keo.GioKetThuc:hh\\:mm})";

        _db.ThongBaos.Add(new ThongBao
        {
            MaNguoiDung = keo.MaNguoiDang,
            NgayGui = DateTime.Now,
            TrangThai = false,
            NoiDung = $"Kèo #{keo.MaKeo} tại {sanTen} lúc {timeInfo} đã được {keo.TenDoiKhach} nhận kèo! Liên hệ đội bạn: {keo.SoDienThoaiKhach}."
        });

        _db.ThongBaos.Add(new ThongBao
        {
            MaNguoiDung = userId,
            NgayGui = DateTime.Now,
            TrangThai = false,
            NoiDung = $"Bạn đã nhận kèo #{keo.MaKeo} với {keo.TenDoiChu} tại {sanTen} lúc {timeInfo}. SĐT đội chủ sân: {keo.SoDienThoaiLienHe}."
        });

        _db.LichSus.Add(ActivityLogService.Create(
            userId,
            "Nhận kèo giao hữu",
            $"{keo.TenDoiKhach} nhận kèo #{keo.MaKeo} của {keo.TenDoiChu} tại {sanTen}, {timeInfo}.",
            fieldId: keo.MaSan,
            bookingId: keo.MaPhieuDatSan));

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["CapKeoSuccess"] = $"Đã chốt kèo #{keo.MaKeo} với {keo.TenDoiChu}! SĐT liên hệ: {keo.SoDienThoaiLienHe}.";
        return RedirectToAction(nameof(Index), new { tab = "mine" });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HuyKeo(int maKeo)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return RedirectToAction("Login", "Account");

        var keo = await _db.KeoDaus.Include(k => k.SanBong).FirstOrDefaultAsync(k => k.MaKeo == maKeo);
        if (keo == null || keo.MaNguoiDang != userId)
        {
            TempData["CapKeoError"] = "Bạn không có quyền hủy kèo này.";
            return RedirectToAction(nameof(Index));
        }

        if (keo.TrangThai == "Đã hủy")
            return RedirectToAction(nameof(Index), new { tab = "mine" });

        var previousGuestId = keo.MaNguoiNhan;
        keo.TrangThai = "Đã hủy";

        if (previousGuestId.HasValue)
        {
            _db.ThongBaos.Add(new ThongBao
            {
                MaNguoiDung = previousGuestId.Value,
                NgayGui = DateTime.Now,
                TrangThai = false,
                NoiDung = $"Đội chủ {keo.TenDoiChu} đã hủy kèo #{keo.MaKeo} tại {keo.SanBong?.TenSan} ngày {keo.NgayThiDau:dd/MM/yyyy}."
            });
        }

        await _db.SaveChangesAsync();
        TempData["CapKeoSuccess"] = $"Đã hủy kèo #{keo.MaKeo}.";
        return RedirectToAction(nameof(Index), new { tab = "mine" });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HuyNhanKeo(int maKeo)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return RedirectToAction("Login", "Account");

        var keo = await _db.KeoDaus.Include(k => k.SanBong).FirstOrDefaultAsync(k => k.MaKeo == maKeo);
        if (keo == null || keo.MaNguoiNhan != userId || keo.TrangThai != "Đã chốt kèo")
        {
            TempData["CapKeoError"] = "Không thể rút khỏi kèo này.";
            return RedirectToAction(nameof(Index), new { tab = "mine" });
        }

        var guestName = keo.TenDoiKhach ?? "Đội khách";
        keo.MaNguoiNhan = null;
        keo.TenDoiKhach = null;
        keo.SoDienThoaiKhach = null;
        keo.GhiChuNhanKeo = null;
        keo.NgayChot = null;
        keo.TrangThai = "Đang tìm đối";

        _db.ThongBaos.Add(new ThongBao
        {
            MaNguoiDung = keo.MaNguoiDang,
            NgayGui = DateTime.Now,
            TrangThai = false,
            NoiDung = $"{guestName} đã rút khỏi kèo #{keo.MaKeo} tại {keo.SanBong?.TenSan} ngày {keo.NgayThiDau:dd/MM/yyyy}. Kèo của bạn đã mở lại để tìm đối mới."
        });

        await _db.SaveChangesAsync();
        TempData["CapKeoSuccess"] = $"Đã rút khỏi kèo #{keo.MaKeo}. Kèo đã được mở lại cho đội khác.";
        return RedirectToAction(nameof(Index), new { tab = "mine" });
    }
}
