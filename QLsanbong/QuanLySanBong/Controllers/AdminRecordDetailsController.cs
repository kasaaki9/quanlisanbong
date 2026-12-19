using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.Utilities;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;

public partial class AdminController
{
    [HttpGet]
    [Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân,Nhân viên,Nhân viên thu ngân")]
    public async Task<IActionResult> ChiTiet(string id, int key)
    {
        id = id?.ToLowerInvariant() ?? string.Empty;
        var isStaff = User.IsInRole("Nhân viên") || User.IsInRole("Nhân viên thu ngân");
        var staffDetailModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "san-bong", "bang-gia", "khach-hang", "phieu-dat-san", "dich-vu", "hoa-don",
            "chi-tiet-hoa-don", "lich-lam", "danh-gia", "thong-bao", "ho-tro", "loai-san", "nguoi-dung", "nhan-vien", "ca-lam-viec", "lich-su"
        };
        if (isStaff && !staffDetailModules.Contains(id)) return Forbid();
        var staffEmployeeId = 0;
        if (isStaff)
        {
            var accountId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedId) ? parsedId : 0;
            var account = await _db.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(x => x.MaNguoiDung == accountId);
            if (account == null || !account.TrangThai) return Forbid();
            var employee = await EmployeeAccountLinkService.FindForAccountAsync(_db, account);
            if (employee is { TrangThai: false }) return Forbid();
            staffEmployeeId = employee?.MaNhanVien ?? 0;
        }

        AdminRecordDetailsViewModel? result = null;
        switch (id)
        {
            case "loai-san":
            {
                var item = await _db.LoaiSans.AsNoTracking().FirstOrDefaultAsync(x => x.MaLoaiSan == key);
                if (item == null) break;
                var courts = await _db.SanBongs.AsNoTracking().Where(x => x.MaLoaiSan == key).OrderBy(x => x.TenSan).ToListAsync();
                result = NewDetail(id, key, item.TenLoaiSan, "Danh mục quy định số người và các sân sử dụng loại hình này.", "bi-diagram-3", courts.Count.ToString() + " sân");
                AddHighlight(result, "Số người tối đa", item.SoLuongToiDa + " người", "bi-people");
                AddHighlight(result, "Số sân thuộc loại", courts.Count.ToString(), "bi-dribbble");
                AddSection(result, "Thông tin loại sân", "bi-info-circle", ("Tên loại sân", item.TenLoaiSan), ("Số lượng tối đa", item.SoLuongToiDa + " người"), ("Mã loại sân", "#" + key));
                foreach (var court in courts)
                    AddRelated(result, "san-bong", court.MaSan, court.TenSan, court.DiaChi ?? "Chưa cập nhật địa chỉ", "bi-dribbble", court.TrangThai);
                break;
            }
            case "san-bong":
            {
                var item = await _db.SanBongs.AsNoTracking().Include(x => x.LoaiSan).FirstOrDefaultAsync(x => x.MaSan == key);
                if (item == null) break;
                var prices = await _db.BangGias.AsNoTracking().Where(x => x.MaSan == key).OrderBy(x => x.GioBatDau).ToListAsync();
                var bookings = await _db.PhieuDatSans.AsNoTracking().Include(x => x.KhachHang).Where(x => x.MaSan == key).OrderByDescending(x => x.NgayDat).Take(10).ToListAsync();
                var activities = await _db.LichSus.AsNoTracking().Include(x => x.NguoiDung).Include(x => x.LoaiThanhToan)
                    .Where(x => x.MaSan == key).OrderByDescending(x => x.ThoiGian).Take(12).ToListAsync();
                result = NewDetail(id, key, item.TenSan, item.LoaiSan?.TenLoaiSan ?? "Sân bóng", "bi-dribbble", item.TrangThai);
                result.ImageUrl = SafeImageUrl(item.HinhAnh) ?? DefaultCourtImage(item.LoaiSan?.SoLuongToiDa ?? 0);
                AddHighlight(result, "Khung giá", prices.Count.ToString(), "bi-tag");
                AddHighlight(result, "Lượt đặt gần đây", bookings.Count.ToString(), "bi-calendar-check", "blue");
                AddHighlight(result, "Hoạt động ghi nhận", activities.Count.ToString(), "bi-activity", "purple");
                AddSection(result, "Thông tin sân", "bi-card-text", ("Tên sân", item.TenSan), ("Loại sân", item.LoaiSan?.TenLoaiSan ?? "—"), ("Sức chứa", item.LoaiSan == null ? "Chưa gán loại sân" : item.LoaiSan.SoLuongToiDa + " người"), ("Trạng thái", item.TrangThai), ("Mô tả", item.MoTa ?? "Chưa có mô tả"));
                AddSection(result, "Địa điểm", "bi-geo-alt", ("Địa chỉ", string.IsNullOrWhiteSpace(item.DiaChi) ? "Chưa cập nhật địa chỉ" : item.DiaChi), ("Tọa độ", item.ViDo.HasValue && item.KinhDo.HasValue ? $"{item.ViDo:0.####}, {item.KinhDo:0.####}" : "Chưa cập nhật"));
                AddRelated(result, "loai-san", item.MaLoaiSan, item.LoaiSan?.TenLoaiSan ?? "Loại sân", "Mở danh mục loại sân", "bi-diagram-3");
                foreach (var price in prices)
                    AddRelated(result, "bang-gia", price.MaGia, $"{price.GioBatDau:hh':'mm} – {price.GioKetThuc:hh':'mm}", $"{MoneyFormat.Vnd(price.GiaTien)} đ · {price.LoaiNgay ?? "Tất cả ngày"}", "bi-tag");
                foreach (var booking in bookings)
                    AddRelated(result, "phieu-dat-san", booking.MaPhieu, $"Phiếu #{booking.MaPhieu} · {booking.NgayDat:dd/MM/yyyy}", $"{booking.KhachHang?.HoTen ?? "Khách vãng lai"} · {booking.TrangThai}", "bi-calendar-check", booking.TrangThai);
                foreach (var activity in activities)
                    AddRelated(result, "lich-su", activity.MaLichSu, activity.HanhDong,
                        $"{activity.NguoiDung?.HoTen ?? "Người dùng"} · {activity.ThoiGian:dd/MM/yyyy HH:mm} · {activity.MoTa ?? ""}",
                        activity.HanhDong.Contains("thanh toán", StringComparison.OrdinalIgnoreCase) ? "bi-cash-coin" : "bi-clock-history",
                        activity.LoaiThanhToan?.TenLoaiTT ?? "Hoạt động");
                break;
            }
            case "bang-gia":
            {
                var item = await _db.BangGias.AsNoTracking().Include(x => x.SanBong).ThenInclude(x => x!.LoaiSan).FirstOrDefaultAsync(x => x.MaGia == key);
                if (item == null) break;
                result = NewDetail(id, key, item.SanBong?.TenSan ?? "Khung giá", "Giá thuê theo khung giờ và loại ngày áp dụng.", "bi-tag", item.LoaiNgay ?? "Tất cả ngày");
                AddHighlight(result, "Giá thuê", MoneyFormat.Vnd(item.GiaTien) + " đ", "bi-currency-exchange");
                AddHighlight(result, "Khung giờ", $"{item.GioBatDau:hh':'mm} – {item.GioKetThuc:hh':'mm}", "bi-clock", "blue");
                AddSection(result, "Chi tiết khung giá", "bi-receipt", ("Sân áp dụng", item.SanBong?.TenSan ?? "—"), ("Loại sân", item.SanBong?.LoaiSan?.TenLoaiSan ?? "—"), ("Bắt đầu", item.GioBatDau.ToString(@"hh\:mm")), ("Kết thúc", item.GioKetThuc.ToString(@"hh\:mm")), ("Loại ngày", item.LoaiNgay ?? "Tất cả ngày"), ("Giá", MoneyFormat.Vnd(item.GiaTien) + " đ"));
                if (item.SanBong != null) AddRelated(result, "san-bong", item.MaSan, item.SanBong.TenSan, item.SanBong.LoaiSan?.TenLoaiSan ?? "Sân bóng", "bi-dribbble", item.SanBong.TrangThai);
                break;
            }
            case "khach-hang":
            {
                var item = await _db.KhachHangs.AsNoTracking().FirstOrDefaultAsync(x => x.MaKhachHang == key);
                if (item == null) break;
                var bookings = await _db.PhieuDatSans.AsNoTracking().Include(x => x.SanBong).Include(x => x.HoaDon)
                    .Where(x => x.MaKhachHang == key).OrderByDescending(x => x.NgayTao).Take(12).ToListAsync();
                var accountQuery = _db.NguoiDungs.AsNoTracking().Include(x => x.VaiTro).AsQueryable();
                if (!string.IsNullOrWhiteSpace(item.Email) || !string.IsNullOrWhiteSpace(item.SoDienThoai))
                {
                    var email = item.Email;
                    var phone = item.SoDienThoai;
                    var account = await accountQuery.FirstOrDefaultAsync(x =>
                        (!string.IsNullOrWhiteSpace(email) && x.Email == email) ||
                        (!string.IsNullOrWhiteSpace(phone) && x.SoDienThoai == phone));
                    if (account != null)
                    {
                        var reviews = await _db.DanhGias.AsNoTracking().Where(x => x.MaNguoiDung == account.MaNguoiDung).OrderByDescending(x => x.NgayDanhGia).Take(8).ToListAsync();
                        var tickets = await _db.HoTros.AsNoTracking().Where(x => x.MaNguoiDung == account.MaNguoiDung).OrderByDescending(x => x.NgayTao).Take(8).ToListAsync();
                        var accountLogQuery = _db.LichSus.AsNoTracking().Where(x => x.MaNguoiDung == account.MaNguoiDung);
                        if (isStaff) accountLogQuery = accountLogQuery.Where(x => x.MaSan != null || x.MaPhieu != null || x.MaHoaDon != null);
                        var accountLogs = await accountLogQuery.OrderByDescending(x => x.ThoiGian).Take(10).ToListAsync();
                        result = NewDetail(id, key, item.HoTen, "Hồ sơ khách hàng và lịch sử giao dịch liên quan.", "bi-person-vcard", item.TrangThai ? "Hoạt động" : "Ngừng hoạt động");
                        AddRelated(result, "nguoi-dung", account.MaNguoiDung, account.HoTen, $"@{account.TenDangNhap} · {account.VaiTro?.TenVaiTro ?? "Tài khoản"}", "bi-person-badge", account.TrangThai ? "Hoạt động" : "Đã khóa");
                        foreach (var review in reviews) AddRelated(result, "danh-gia", review.MaDanhGia, $"Đánh giá {review.SoSao}/5", review.NgayDanhGia.ToString("dd/MM/yyyy") + " · " + (review.NoiDung ?? "Không có nội dung"), "bi-star");
                        foreach (var ticket in tickets) AddRelated(result, "ho-tro", ticket.MaHoTro, ticket.TieuDe, ticket.TrangThai, "bi-life-preserver", ticket.TrangThai);
                        foreach (var log in accountLogs) AddRelated(result, "lich-su", log.MaLichSu, log.HanhDong, $"{log.ThoiGian:dd/MM/yyyy HH:mm} · {log.MoTa ?? ""}", "bi-clock-history");
                    }
                }
                result ??= NewDetail(id, key, item.HoTen, "Hồ sơ khách hàng và lịch sử giao dịch liên quan.", "bi-person-vcard", item.TrangThai ? "Hoạt động" : "Ngừng hoạt động");
                AddHighlight(result, "Tổng lượt đặt", bookings.Count.ToString(), "bi-calendar-check");
                AddHighlight(result, "Ngày tạo hồ sơ", item.NgayTao.ToString("dd/MM/yyyy"), "bi-calendar2-plus", "blue");
                AddSection(result, "Thông tin liên hệ", "bi-person-lines-fill", ("Họ và tên", item.HoTen), ("Số điện thoại", item.SoDienThoai ?? "Chưa cập nhật"), ("Email", item.Email ?? "Chưa cập nhật"), ("Địa chỉ", item.DiaChi ?? "Chưa cập nhật"));
                AddSection(result, "Trạng thái tài khoản", "bi-shield-check", ("Trạng thái", item.TrangThai ? "Hoạt động" : "Ngừng hoạt động"), ("Lý do khóa", item.LyDoKhoa ?? "Không có"), ("Mã khách hàng", "#" + item.MaKhachHang));
                foreach (var booking in bookings)
                {
                    AddRelated(result, "phieu-dat-san", booking.MaPhieu, $"Phiếu #{booking.MaPhieu} · {booking.NgayDat:dd/MM/yyyy}", $"{booking.SanBong?.TenSan ?? "Sân"} · {booking.TrangThai}", "bi-calendar-check", booking.TrangThai);
                    if (booking.HoaDon != null) AddRelated(result, "hoa-don", booking.HoaDon.MaHoaDon, $"Hóa đơn #{booking.HoaDon.MaHoaDon}", $"{MoneyFormat.Vnd(booking.HoaDon.TongCong)} đ · {(booking.HoaDon.TrangThai ? "Đã thanh toán" : "Chưa thanh toán")}", "bi-receipt", booking.HoaDon.TrangThai ? "Đã thanh toán" : "Chưa thanh toán");
                }
                break;
            }
            case "phieu-dat-san":
            {
                var item = await _db.PhieuDatSans.AsNoTracking().Include(x => x.KhachHang).Include(x => x.SanBong).Include(x => x.DichVuDatSans).Include(x => x.HoaDon)
                    .ThenInclude(x => x!.ChiTietHoaDons).ThenInclude(x => x.DichVu).FirstOrDefaultAsync(x => x.MaPhieu == key);
                if (item == null) break;
                result = NewDetail(id, key, "Phiếu đặt sân #" + key, $"{item.KhachHang?.HoTen ?? "Khách vãng lai"} · {item.SanBong?.TenSan ?? "Sân"}", "bi-calendar2-check", item.TrangThai);
                var serviceTotal = item.DichVuDatSans.Sum(x => x.SoLuong * x.DonGia);
                AddHighlight(result, "Tổng dự kiến", MoneyFormat.Vnd(item.HoaDon?.TongCong ?? item.TongTienSan + serviceTotal) + " đ", "bi-currency-exchange");
                AddHighlight(result, "Ngày chơi", item.NgayDat.ToString("dd/MM/yyyy"), "bi-calendar-event", "blue");
                AddSection(result, "Lịch đặt", "bi-clock-history", ("Ngày đặt", item.NgayDat.ToString("dddd, dd/MM/yyyy")), ("Khung giờ", $"{item.GioBatDau:hh':'mm} – {item.GioKetThuc:hh':'mm}"), ("Ngày tạo phiếu", item.NgayTao.ToString("dd/MM/yyyy HH:mm")), ("Trạng thái", item.TrangThai));
                AddSection(result, "Thanh toán", "bi-wallet2", ("Tiền sân", MoneyFormat.Vnd(item.TongTienSan) + " đ"), ("Tiền dịch vụ", MoneyFormat.Vnd(serviceTotal) + " đ"), ("Tổng dự kiến", MoneyFormat.Vnd(item.HoaDon?.TongCong ?? item.TongTienSan + serviceTotal) + " đ"), ("Hóa đơn", item.HoaDon == null ? "Chưa lập" : "#" + item.HoaDon.MaHoaDon), ("Tình trạng", item.HoaDon == null ? "Chưa lập hóa đơn" : item.HoaDon.TrangThai ? "Đã thanh toán" : "Chưa thanh toán"), ("Ghi chú", item.GhiChu ?? "Không có"));
                if (item.DichVuDatSans.Count > 0)
                {
                    AddSection(result, "Dịch vụ đã chọn", "bi-cup-straw", item.DichVuDatSans.Select(service =>
                        ($"{service.TenDichVu} × {service.SoLuong}", $"{MoneyFormat.Vnd(service.SoLuong * service.DonGia)} đ" )).ToArray());
                }
                if (item.KhachHang != null) AddRelated(result, "khach-hang", item.MaKhachHang, item.KhachHang.HoTen, item.KhachHang.SoDienThoai ?? item.KhachHang.Email ?? "Thông tin khách hàng", "bi-person-vcard", item.KhachHang.TrangThai ? "Hoạt động" : "Ngừng hoạt động");
                if (item.SanBong != null) AddRelated(result, "san-bong", item.MaSan, item.SanBong.TenSan, "Sân bóng", "bi-dribbble", item.SanBong.TrangThai);
                if (item.HoaDon != null)
                {
                    AddRelated(result, "hoa-don", item.HoaDon.MaHoaDon, "Hóa đơn #" + item.HoaDon.MaHoaDon, $"{MoneyFormat.Vnd(item.HoaDon.TongCong)} đ · {(item.HoaDon.TrangThai ? "Đã thanh toán" : "Chưa thanh toán")}", "bi-receipt", item.HoaDon.TrangThai ? "Đã thanh toán" : "Chưa thanh toán");
                    foreach (var line in item.HoaDon.ChiTietHoaDons) if (line.DichVu != null) AddRelated(result, "dich-vu", line.MaDichVu, line.DichVu.TenDichVu, $"{line.SoLuong} × {MoneyFormat.Vnd(line.DonGia)} đ", "bi-cup-straw");
                }
                break;
            }
            case "dich-vu":
            {
                var item = await _db.DichVus.AsNoTracking().FirstOrDefaultAsync(x => x.MaDichVu == key);
                if (item == null) break;
                var lines = await _db.ChiTietHoaDons.AsNoTracking().Include(x => x.HoaDon).ThenInclude(x => x!.PhieuDatSan).ThenInclude(x => x!.KhachHang)
                    .Where(x => x.MaDichVu == key).OrderByDescending(x => x.HoaDon!.NgayLap).Take(12).ToListAsync();
                result = NewDetail(id, key, item.TenDichVu, "Thông tin giá bán, đơn vị và tình trạng tồn kho.", "bi-cup-straw", item.SoLuongTon > 0 ? "Còn hàng" : "Hết hàng");
                AddHighlight(result, "Đơn giá", MoneyFormat.Vnd(item.DonGia) + " đ", "bi-currency-exchange");
                AddHighlight(result, "Tồn kho", item.SoLuongTon.ToString(), "bi-box-seam", item.SoLuongTon > 0 ? "green" : "red");
                AddSection(result, "Thông tin dịch vụ", "bi-card-text", ("Tên dịch vụ", item.TenDichVu), ("Đơn giá", MoneyFormat.Vnd(item.DonGia) + " đ"), ("Đơn vị", item.DonViTinh ?? "Chưa thiết lập"), ("Số lượng tồn", item.SoLuongTon.ToString()));
                foreach (var line in lines)
                {
                    AddRelated(result, "chi-tiet-hoa-don", line.MaChiTiet, $"Dòng hóa đơn #{line.MaChiTiet}", $"SL {line.SoLuong} · {MoneyFormat.Vnd(line.ThanhTien)} đ", "bi-receipt-cutoff");
                    if (line.HoaDon != null) AddRelated(result, "hoa-don", line.MaHoaDon, $"Hóa đơn #{line.MaHoaDon}", $"{line.HoaDon.PhieuDatSan?.KhachHang?.HoTen ?? "Khách hàng"} · {line.HoaDon.NgayLap:dd/MM/yyyy}", "bi-receipt", line.HoaDon.TrangThai ? "Đã thanh toán" : "Chưa thanh toán");
                }
                break;
            }
            case "hoa-don":
            {
                var item = await _db.HoaDons.AsNoTracking().Include(x => x.PhieuDatSan).ThenInclude(x => x!.KhachHang).Include(x => x.PhieuDatSan).ThenInclude(x => x!.SanBong)
                    .Include(x => x.NhanVienLap).Include(x => x.ChiTietHoaDons).ThenInclude(x => x.DichVu).FirstOrDefaultAsync(x => x.MaHoaDon == key);
                if (item == null) break;
                result = NewDetail(id, key, "Hóa đơn #" + key, $"Lập ngày {item.NgayLap:dd/MM/yyyy HH:mm}", "bi-receipt", item.TrangThai ? "Đã thanh toán" : "Chưa thanh toán");
                AddHighlight(result, "Tổng thanh toán", MoneyFormat.Vnd(item.TongCong) + " đ", "bi-cash-stack");
                AddHighlight(result, "Tiền sân", MoneyFormat.Vnd(item.TongTienSan) + " đ", "bi-dribbble", "blue");
                AddHighlight(result, "Dịch vụ", MoneyFormat.Vnd(item.TongTienDichVu) + " đ", "bi-cup-straw", "purple");
                AddSection(result, "Thông tin hóa đơn", "bi-receipt", ("Mã hóa đơn", "#" + item.MaHoaDon), ("Ngày lập", item.NgayLap.ToString("dd/MM/yyyy HH:mm")), ("Nhân viên lập", item.NhanVienLap?.HoTen ?? "Quản lý"), ("Phương thức thanh toán", item.PhuongThucThanhToan ?? "Chưa thanh toán"), ("Trạng thái", item.TrangThai ? "Đã thanh toán" : "Chưa thanh toán"));
                AddSection(result, "Tổng hợp chi phí", "bi-calculator", ("Tiền sân", MoneyFormat.Vnd(item.TongTienSan) + " đ"), ("Tiền dịch vụ", MoneyFormat.Vnd(item.TongTienDichVu) + " đ"), ("Tổng cộng", MoneyFormat.Vnd(item.TongCong) + " đ"));
                if (item.PhieuDatSan != null)
                {
                    AddRelated(result, "phieu-dat-san", item.MaPhieu, "Phiếu đặt sân #" + item.MaPhieu, $"{item.PhieuDatSan.KhachHang?.HoTen ?? "Khách hàng"} · {item.PhieuDatSan.NgayDat:dd/MM/yyyy}", "bi-calendar-check", item.PhieuDatSan.TrangThai);
                    if (item.PhieuDatSan.KhachHang != null) AddRelated(result, "khach-hang", item.PhieuDatSan.MaKhachHang, item.PhieuDatSan.KhachHang.HoTen, item.PhieuDatSan.KhachHang.SoDienThoai ?? item.PhieuDatSan.KhachHang.Email ?? "Khách hàng", "bi-person-vcard");
                    if (item.PhieuDatSan.SanBong != null) AddRelated(result, "san-bong", item.PhieuDatSan.MaSan, item.PhieuDatSan.SanBong.TenSan, "Sân đã đặt", "bi-dribbble");
                }
                foreach (var line in item.ChiTietHoaDons)
                    if (line.DichVu != null) AddRelated(result, "chi-tiet-hoa-don", line.MaChiTiet, line.DichVu.TenDichVu, $"{line.SoLuong} × {MoneyFormat.Vnd(line.DonGia)} đ = {MoneyFormat.Vnd(line.ThanhTien)} đ", "bi-cup-straw");
                break;
            }
            case "chi-tiet-hoa-don":
            {
                var item = await _db.ChiTietHoaDons.AsNoTracking().Include(x => x.DichVu).Include(x => x.HoaDon).ThenInclude(x => x!.PhieuDatSan).ThenInclude(x => x!.KhachHang).FirstOrDefaultAsync(x => x.MaChiTiet == key);
                if (item == null) break;
                result = NewDetail(id, key, item.DichVu?.TenDichVu ?? "Chi tiết hóa đơn", "Một khoản dịch vụ được ghi nhận trong hóa đơn.", "bi-receipt-cutoff", "Đã ghi nhận");
                AddHighlight(result, "Thành tiền", MoneyFormat.Vnd(item.ThanhTien) + " đ", "bi-cash-stack");
                AddSection(result, "Chi tiết khoản thu", "bi-cup-straw", ("Dịch vụ", item.DichVu?.TenDichVu ?? "—"), ("Số lượng", item.SoLuong.ToString()), ("Đơn giá", MoneyFormat.Vnd(item.DonGia) + " đ"), ("Thành tiền", MoneyFormat.Vnd(item.ThanhTien) + " đ"));
                if (item.HoaDon != null)
                {
                    AddRelated(result, "hoa-don", item.MaHoaDon, "Hóa đơn #" + item.MaHoaDon, $"{MoneyFormat.Vnd(item.HoaDon.TongCong)} đ · {item.HoaDon.NgayLap:dd/MM/yyyy}", "bi-receipt", item.HoaDon.TrangThai ? "Đã thanh toán" : "Chưa thanh toán");
                    if (item.HoaDon.PhieuDatSan?.KhachHang != null) AddRelated(result, "khach-hang", item.HoaDon.PhieuDatSan.MaKhachHang, item.HoaDon.PhieuDatSan.KhachHang.HoTen, "Khách hàng đặt sân", "bi-person-vcard");
                }
                break;
            }
            case "loai-thanh-toan":
            {
                var item = await _db.LoaiThanhToans.AsNoTracking().FirstOrDefaultAsync(x => x.MaLoaiTT == key);
                if (item == null) break;
                var logs = await _db.LichSus.AsNoTracking().Include(x => x.NguoiDung).Where(x => x.MaLoaiTT == key).OrderByDescending(x => x.ThoiGian).Take(10).ToListAsync();
                var invoices = await _db.HoaDons.AsNoTracking().Include(x => x.PhieuDatSan).ThenInclude(x => x!.KhachHang).Where(x => x.PhuongThucThanhToan == item.TenLoaiTT).OrderByDescending(x => x.NgayLap).Take(10).ToListAsync();
                result = NewDetail(id, key, item.TenLoaiTT, "Phương thức được dùng để ghi nhận thanh toán và nhật ký liên quan.", "bi-credit-card-2-front", "Đang cấu hình");
                AddHighlight(result, "Giao dịch gần đây", invoices.Count.ToString(), "bi-receipt");
                AddHighlight(result, "Nhật ký liên quan", logs.Count.ToString(), "bi-clock-history", "blue");
                AddSection(result, "Phương thức", "bi-credit-card", ("Tên phương thức", item.TenLoaiTT), ("Mã phương thức", "#" + item.MaLoaiTT));
                foreach (var invoice in invoices) AddRelated(result, "hoa-don", invoice.MaHoaDon, $"Hóa đơn #{invoice.MaHoaDon}", $"{invoice.PhieuDatSan?.KhachHang?.HoTen ?? "Khách hàng"} · {MoneyFormat.Vnd(invoice.TongCong)} đ", "bi-receipt", invoice.TrangThai ? "Đã thanh toán" : "Chưa thanh toán");
                foreach (var log in logs) AddRelated(result, "lich-su", log.MaLichSu, log.HanhDong, $"{log.NguoiDung?.HoTen ?? "Người dùng"} · {log.ThoiGian:dd/MM/yyyy HH:mm}", "bi-clock-history");
                break;
            }
            case "nhan-vien":
            {
                var item = await _db.NhanViens.AsNoTracking().Include(x => x.NguoiDung).ThenInclude(x => x!.VaiTro).FirstOrDefaultAsync(x => x.MaNhanVien == key);
                if (item == null) break;
                if (isStaff && item.MaNhanVien != staffEmployeeId) return Forbid();
                var shifts = await _db.LichLams.AsNoTracking().Include(x => x.CaLamViec).Where(x => x.MaNhanVien == key).OrderByDescending(x => x.NgayLam).Take(12).ToListAsync();
                var shiftTypes = await _db.CaLamViecs.AsNoTracking().Where(x => x.MaNhanVien == key).OrderBy(x => x.ThoiGianBatDau).ToListAsync();
                var invoices = await _db.HoaDons.AsNoTracking().Where(x => x.MaNhanVienLap == key).OrderByDescending(x => x.NgayLap).Take(10).ToListAsync();
                result = NewDetail(id, key, item.HoTen, item.ChucVu ?? "Nhân viên", "bi-person-workspace", item.TrangThai ? "Đang làm" : "Ngừng làm");
                AddHighlight(result, "Ca làm", shiftTypes.Count.ToString(), "bi-clock");
                AddHighlight(result, "Lịch đã phân công", shifts.Count.ToString(), "bi-calendar-week", "blue");
                AddSection(result, "Hồ sơ nhân viên", "bi-person-lines-fill", ("Họ tên", item.HoTen), ("Chức vụ", item.ChucVu ?? "Chưa cập nhật"), ("Tài khoản đăng nhập", item.NguoiDung?.TenDangNhap ?? "Chưa liên kết"), ("Vai trò tài khoản", item.NguoiDung?.VaiTro?.TenVaiTro ?? "—"), ("Số điện thoại", item.SoDienThoai ?? "Chưa cập nhật"), ("Email", item.Email ?? "Chưa cập nhật"), ("Trạng thái", item.TrangThai ? "Đang làm" : "Ngừng làm"), ("Lý do khóa", item.LyDoKhoa ?? "Không có"));
                if (item.NguoiDung != null && item.MaNguoiDung.HasValue) AddRelated(result, "nguoi-dung", item.MaNguoiDung.Value, "Tài khoản @" + item.NguoiDung.TenDangNhap, item.NguoiDung.VaiTro?.TenVaiTro ?? "Tài khoản nhân viên", "bi-person-badge", item.NguoiDung.TrangThai ? "Hoạt động" : "Đã khóa");
                foreach (var shift in shiftTypes) AddRelated(result, "ca-lam-viec", shift.MaCa, shift.TenCa, $"{shift.ThoiGianBatDau:hh':'mm} – {shift.ThoiGianKetThuc:hh':'mm} · {shift.ThuTrongTuan ?? "Mỗi ngày"}", "bi-clock");
                foreach (var shift in shifts) AddRelated(result, "lich-lam", shift.MaLich, shift.NgayLam.ToString("dddd, dd/MM/yyyy"), $"{shift.CaLamViec?.TenCa ?? "Ca làm"} · {(shift.TrangThai ? "Đã xếp" : "Đã hủy")}", "bi-calendar-week", shift.TrangThai ? "Đã xếp" : "Đã hủy");
                foreach (var invoice in invoices) AddRelated(result, "hoa-don", invoice.MaHoaDon, "Hóa đơn #" + invoice.MaHoaDon, $"{MoneyFormat.Vnd(invoice.TongCong)} đ · {invoice.NgayLap:dd/MM/yyyy}", "bi-receipt");
                break;
            }
            case "ca-lam-viec":
            {
                var item = await _db.CaLamViecs.AsNoTracking().Include(x => x.NhanVien).FirstOrDefaultAsync(x => x.MaCa == key);
                if (item == null) break;
                if (isStaff && item.MaNhanVien != staffEmployeeId) return Forbid();
                var shifts = await _db.LichLams.AsNoTracking().Where(x => x.MaCa == key).OrderByDescending(x => x.NgayLam).Take(12).ToListAsync();
                result = NewDetail(id, key, item.TenCa, item.NhanVien?.HoTen ?? "Chưa phân công nhân viên", "bi-clock-history", "Đang thiết lập");
                AddHighlight(result, "Khung giờ", $"{item.ThoiGianBatDau:hh':'mm} – {item.ThoiGianKetThuc:hh':'mm}", "bi-clock");
                AddHighlight(result, "Lịch sắp xếp", shifts.Count.ToString(), "bi-calendar-week", "blue");
                AddSection(result, "Thông tin ca", "bi-clock", ("Tên ca", item.TenCa), ("Nhân viên", item.NhanVien?.HoTen ?? "—"), ("Bắt đầu", item.ThoiGianBatDau.ToString(@"hh\:mm")), ("Kết thúc", item.ThoiGianKetThuc.ToString(@"hh\:mm")), ("Thứ áp dụng", item.ThuTrongTuan ?? "Mỗi ngày"));
                if (item.NhanVien != null) AddRelated(result, "nhan-vien", item.MaNhanVien, item.NhanVien.HoTen, item.NhanVien.ChucVu ?? "Nhân viên", "bi-person-workspace");
                foreach (var shift in shifts) AddRelated(result, "lich-lam", shift.MaLich, shift.NgayLam.ToString("dddd, dd/MM/yyyy"), shift.TrangThai ? "Đã xếp lịch" : "Đã hủy", "bi-calendar-week", shift.TrangThai ? "Đã xếp" : "Đã hủy");
                break;
            }
            case "lich-lam":
            {
                var item = await _db.LichLams.AsNoTracking().Include(x => x.NhanVien).Include(x => x.CaLamViec).FirstOrDefaultAsync(x => x.MaLich == key);
                if (item == null) break;
                if (isStaff && item.MaNhanVien != staffEmployeeId) return Forbid();
                result = NewDetail(id, key, item.NhanVien?.HoTen ?? "Lịch làm #" + key, item.NgayLam.ToString("dddd, dd/MM/yyyy"), "bi-calendar-week", item.TrangThai ? "Đã xếp lịch" : "Đã hủy");
                AddHighlight(result, "Ca trực", item.CaLamViec?.TenCa ?? "Ca làm", "bi-clock");
                AddHighlight(result, "Giờ trực", item.CaLamViec == null ? "—" : $"{item.CaLamViec.ThoiGianBatDau:hh':'mm} – {item.CaLamViec.ThoiGianKetThuc:hh':'mm}", "bi-alarm", "blue");
                AddSection(result, "Chi tiết phân công", "bi-calendar2-check", ("Ngày làm", item.NgayLam.ToString("dddd, dd/MM/yyyy")), ("Nhân viên", item.NhanVien?.HoTen ?? "—"), ("Ca làm", item.CaLamViec?.TenCa ?? "—"), ("Khung giờ", item.CaLamViec == null ? "—" : $"{item.CaLamViec.ThoiGianBatDau:hh':'mm} – {item.CaLamViec.ThoiGianKetThuc:hh':'mm}"), ("Trạng thái", item.TrangThai ? "Đã xếp lịch" : "Đã hủy"));
                if (item.NhanVien != null) AddRelated(result, "nhan-vien", item.MaNhanVien, item.NhanVien.HoTen, item.NhanVien.ChucVu ?? "Nhân viên", "bi-person-workspace");
                if (item.CaLamViec != null) AddRelated(result, "ca-lam-viec", item.MaCa, item.CaLamViec.TenCa, "Thông tin ca làm", "bi-clock");
                break;
            }
            case "danh-gia":
            {
                var item = await _db.DanhGias.AsNoTracking().Include(x => x.NguoiDung).Include(x => x.SanBong).Include(x => x.PhieuDatSan)
                    .Include(x => x.BaoCaos).ThenInclude(x => x.NguoiDung).FirstOrDefaultAsync(x => x.MaDanhGia == key);
                if (item == null) break;
                result = NewDetail(id, key, $"Đánh giá {item.SoSao}/5", item.NguoiDung?.HoTen ?? "Khách hàng", "bi-star", item.TrangThai);
                AddHighlight(result, "Điểm đánh giá", item.SoSao + " / 5", "bi-star-fill", "amber");
                AddHighlight(result, "Ngày gửi", item.NgayDanhGia.ToString("dd/MM/yyyy"), "bi-calendar-event", "blue");
                AddSection(result, "Nội dung đánh giá", "bi-chat-square-text", ("Khách hàng", item.NguoiDung?.HoTen ?? "—"), ("Sân bóng", item.SanBong?.TenSan ?? "—"), ("Số sao", item.SoSao + " / 5"), ("Ngày gửi", item.NgayDanhGia.ToString("dd/MM/yyyy HH:mm")), ("Trạng thái", item.TrangThai), ("Lý do ẩn", item.LyDoAn ?? "—"), ("Nhận xét", item.NoiDung ?? "Không có nội dung"));
                AddSection(result, "Bằng chứng lượt chơi", "bi-calendar-check", ("Mã phiếu", item.MaPhieu?.ToString() ?? "Không gắn phiếu"), ("Trạng thái phiếu", item.PhieuDatSan?.TrangThai ?? "Không có dữ liệu"), ("Ngày chơi", item.PhieuDatSan?.NgayDat.ToString("dd/MM/yyyy") ?? "—"), ("Sân trên phiếu", item.PhieuDatSan?.MaSan == item.MaSan ? "Khớp sân đánh giá" : "Không khớp sân"), ("Số báo cáo", item.BaoCaos.Count.ToString()));
                foreach (var report in item.BaoCaos.OrderByDescending(x => x.NgayBaoCao))
                    AddSection(result, "Báo cáo " + report.NgayBaoCao.ToString("dd/MM/yyyy HH:mm"), "bi-flag", ("Người báo cáo", report.NguoiDung?.HoTen ?? "Tài khoản #" + report.MaNguoiDung), ("Lý do", report.LyDo));
                if (item.NguoiDung != null) AddRelated(result, "nguoi-dung", item.MaNguoiDung, item.NguoiDung.HoTen, "Tài khoản khách hàng", "bi-person-badge");
                if (item.SanBong != null) AddRelated(result, "san-bong", item.MaSan, item.SanBong.TenSan, "Sân được đánh giá", "bi-dribbble");
                if (item.MaPhieu.HasValue) AddRelated(result, "phieu-dat-san", item.MaPhieu.Value, "Phiếu đặt sân #" + item.MaPhieu, "Lịch đặt liên quan", "bi-calendar-check");
                break;
            }
            case "thong-bao":
            {
                var item = await _db.ThongBaos.AsNoTracking().Include(x => x.NguoiDung).FirstOrDefaultAsync(x => x.MaThongBao == key);
                if (item == null) break;
                result = NewDetail(id, key, "Thông báo #" + key, item.NguoiDung?.HoTen ?? "Người nhận", "bi-bell", item.TrangThai ? "Đã đọc" : "Chưa đọc");
                AddHighlight(result, "Ngày gửi", item.NgayGui.ToString("dd/MM/yyyy HH:mm"), "bi-calendar-event", "blue");
                AddSection(result, "Nội dung thông báo", "bi-chat-left-text", ("Người nhận", item.NguoiDung?.HoTen ?? "—"), ("Tài khoản", item.NguoiDung?.TenDangNhap ?? "—"), ("Ngày gửi", item.NgayGui.ToString("dd/MM/yyyy HH:mm")), ("Trạng thái", item.TrangThai ? "Đã đọc" : "Chưa đọc"), ("Nội dung", item.NoiDung));
                if (item.NguoiDung != null) AddRelated(result, "nguoi-dung", item.MaNguoiDung, item.NguoiDung.HoTen, "Tài khoản nhận thông báo", "bi-person-badge");
                break;
            }
            case "ho-tro":
            {
                var item = await _db.HoTros.AsNoTracking().Include(x => x.NguoiDung).FirstOrDefaultAsync(x => x.MaHoTro == key);
                if (item == null) break;
                var bookings = await _db.PhieuDatSans.AsNoTracking().Include(x => x.SanBong).Where(x => x.MaNguoiDungDat == item.MaNguoiDung).OrderByDescending(x => x.NgayTao).Take(6).ToListAsync();
                result = NewDetail(id, key, item.TieuDe, item.NguoiDung?.HoTen ?? "Khách hàng", "bi-life-preserver", item.TrangThai);
                AddHighlight(result, "Ngày tiếp nhận", item.NgayTao.ToString("dd/MM/yyyy HH:mm"), "bi-calendar-event", "blue");
                AddSection(result, "Yêu cầu hỗ trợ", "bi-chat-square-text", ("Khách hàng", item.NguoiDung?.HoTen ?? "—"), ("Email", item.NguoiDung?.Email ?? "Chưa cập nhật"), ("Tiêu đề", item.TieuDe), ("Ngày tạo", item.NgayTao.ToString("dd/MM/yyyy HH:mm")), ("Trạng thái", item.TrangThai), ("Nội dung", item.NoiDung ?? "Không có nội dung"));
                if (item.NguoiDung != null) AddRelated(result, "nguoi-dung", item.MaNguoiDung, item.NguoiDung.HoTen, "Tài khoản gửi yêu cầu", "bi-person-badge");
                foreach (var booking in bookings) AddRelated(result, "phieu-dat-san", booking.MaPhieu, "Phiếu đặt sân #" + booking.MaPhieu, $"{booking.SanBong?.TenSan ?? "Sân"} · {booking.NgayDat:dd/MM/yyyy}", "bi-calendar-check", booking.TrangThai);
                break;
            }
            case "nguoi-dung":
            {
                var item = await _db.NguoiDungs.AsNoTracking().Include(x => x.VaiTro).FirstOrDefaultAsync(x => x.MaNguoiDung == key);
                if (item == null) break;
                if (isStaff)
                {
                    var isCustomerAccount = await _db.KhachHangs.AsNoTracking().AnyAsync(x =>
                        (!string.IsNullOrWhiteSpace(item.Email) && x.Email == item.Email) ||
                        (!string.IsNullOrWhiteSpace(item.SoDienThoai) && x.SoDienThoai == item.SoDienThoai));
                    if (!isCustomerAccount) return Forbid();
                }
                var bookings = await _db.PhieuDatSans.AsNoTracking().Include(x => x.SanBong).Where(x => x.MaNguoiDungDat == key).OrderByDescending(x => x.NgayTao).Take(8).ToListAsync();
                var reviews = await _db.DanhGias.AsNoTracking().Where(x => x.MaNguoiDung == key).OrderByDescending(x => x.NgayDanhGia).Take(8).ToListAsync();
                var tickets = await _db.HoTros.AsNoTracking().Where(x => x.MaNguoiDung == key).OrderByDescending(x => x.NgayTao).Take(8).ToListAsync();
                var notifications = await _db.ThongBaos.AsNoTracking().Where(x => x.MaNguoiDung == key).OrderByDescending(x => x.NgayGui).Take(8).ToListAsync();
                var userLogQuery = _db.LichSus.AsNoTracking().Where(x => x.MaNguoiDung == key);
                if (isStaff) userLogQuery = userLogQuery.Where(x => x.MaSan != null || x.MaPhieu != null || x.MaHoaDon != null);
                var activityLogs = await userLogQuery.OrderByDescending(x => x.ThoiGian).Take(10).ToListAsync();
                result = NewDetail(id, key, item.HoTen, "@" + item.TenDangNhap, "bi-person-badge", item.TrangThai ? "Hoạt động" : "Đã khóa");
                AddHighlight(result, "Vai trò", item.VaiTro?.TenVaiTro ?? "—", "bi-shield-check");
                AddHighlight(result, "Lịch đặt", bookings.Count.ToString(), "bi-calendar-check", "blue");
                AddHighlight(result, "Hoạt động gần đây", activityLogs.Count.ToString(), "bi-activity", "purple");
                AddSection(result, "Tài khoản", "bi-person-lines-fill", ("Họ tên", item.HoTen), ("Tên đăng nhập", item.TenDangNhap), ("Vai trò", item.VaiTro?.TenVaiTro ?? "—"), ("Email", item.Email ?? "Chưa cập nhật"), ("Số điện thoại", item.SoDienThoai ?? "Chưa cập nhật"), ("Trạng thái", item.TrangThai ? "Hoạt động" : "Đã khóa"), ("Lý do khóa", item.LyDoKhoa ?? "Không có"));
                foreach (var booking in bookings) AddRelated(result, "phieu-dat-san", booking.MaPhieu, "Phiếu đặt sân #" + booking.MaPhieu, $"{booking.SanBong?.TenSan ?? "Sân"} · {booking.NgayDat:dd/MM/yyyy} · {booking.TrangThai}", "bi-calendar-check", booking.TrangThai);
                foreach (var review in reviews) AddRelated(result, "danh-gia", review.MaDanhGia, $"Đánh giá {review.SoSao}/5", review.NgayDanhGia.ToString("dd/MM/yyyy"), "bi-star");
                foreach (var ticket in tickets) AddRelated(result, "ho-tro", ticket.MaHoTro, ticket.TieuDe, ticket.TrangThai, "bi-life-preserver", ticket.TrangThai);
                foreach (var notification in notifications) AddRelated(result, "thong-bao", notification.MaThongBao, "Thông báo #" + notification.MaThongBao, notification.NgayGui.ToString("dd/MM/yyyy HH:mm"), "bi-bell", notification.TrangThai ? "Đã đọc" : "Chưa đọc");
                foreach (var log in activityLogs) AddRelated(result, "lich-su", log.MaLichSu, log.HanhDong, $"{log.ThoiGian:dd/MM/yyyy HH:mm} · {log.MoTa ?? ""}", "bi-clock-history");
                if (item.VaiTro != null && !isStaff) AddRelated(result, "vai-tro", item.MaVaiTro, item.VaiTro.TenVaiTro, "Vai trò được gán", "bi-shield-check");
                break;
            }
            case "vai-tro":
            {
                var item = await _db.VaiTros.AsNoTracking().FirstOrDefaultAsync(x => x.MaVaiTro == key);
                if (item == null) break;
                var users = await _db.NguoiDungs.AsNoTracking().Where(x => x.MaVaiTro == key).OrderBy(x => x.HoTen).Take(30).ToListAsync();
                result = NewDetail(id, key, item.TenVaiTro, "Nhóm quyền và danh sách tài khoản đang sử dụng.", "bi-shield-lock", users.Count + " tài khoản");
                AddHighlight(result, "Tài khoản đang gán", users.Count.ToString(), "bi-people");
                AddSection(result, "Thông tin vai trò", "bi-shield-check", ("Tên vai trò", item.TenVaiTro), ("Mã vai trò", "#" + key), ("Tài khoản được gán", users.Count.ToString()));
                foreach (var user in users) AddRelated(result, "nguoi-dung", user.MaNguoiDung, user.HoTen, "@" + user.TenDangNhap + " · " + (user.Email ?? "Chưa có email"), "bi-person-badge", user.TrangThai ? "Hoạt động" : "Đã khóa");
                break;
            }
            case "lich-su":
            {
                var item = await _db.LichSus.AsNoTracking().Include(x => x.NguoiDung).ThenInclude(x => x!.VaiTro).Include(x => x.LoaiThanhToan)
                    .Include(x => x.SanBong).Include(x => x.PhieuDatSan).Include(x => x.HoaDon)
                    .FirstOrDefaultAsync(x => x.MaLichSu == key);
                if (item == null) break;
                if (isStaff && item.MaSan == null && item.MaPhieu == null && item.MaHoaDon == null) return Forbid();
                result = NewDetail(id, key, item.HanhDong, item.NguoiDung?.HoTen ?? "Người dùng", "bi-clock-history", item.ThoiGian.ToString("dd/MM/yyyy HH:mm"));
                AddSection(result, "Dấu vết hoạt động", "bi-shield-check", ("Người thực hiện", item.NguoiDung?.HoTen ?? "—"), ("Tên đăng nhập", item.NguoiDung?.TenDangNhap ?? "—"), ("Hành động", item.HanhDong), ("Thời gian", item.ThoiGian.ToString("dd/MM/yyyy HH:mm:ss")), ("Mô tả", item.MoTa ?? "Không có mô tả"), ("Loại thanh toán", item.LoaiThanhToan?.TenLoaiTT ?? "—"));
                if (item.NguoiDung != null && (!isStaff || item.NguoiDung.VaiTro?.TenVaiTro is not ("Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân" or "Nhân viên" or "Nhân viên thu ngân")))
                    AddRelated(result, "nguoi-dung", item.MaNguoiDung, item.NguoiDung.HoTen, "Tài khoản thực hiện", "bi-person-badge");
                if (item.LoaiThanhToan != null && item.MaLoaiTT.HasValue && !isStaff) AddRelated(result, "loai-thanh-toan", item.MaLoaiTT.Value, item.LoaiThanhToan.TenLoaiTT, "Phương thức liên quan", "bi-credit-card");
                if (item.SanBong != null && item.MaSan.HasValue) AddRelated(result, "san-bong", item.MaSan.Value, item.SanBong.TenSan, "Sân liên quan", "bi-dribbble");
                if (item.MaPhieu.HasValue) AddRelated(result, "phieu-dat-san", item.MaPhieu.Value, "Phiếu đặt sân #" + item.MaPhieu, "Phiếu liên quan đến hoạt động", "bi-calendar-check");
                if (item.MaHoaDon.HasValue) AddRelated(result, "hoa-don", item.MaHoaDon.Value, "Hóa đơn #" + item.MaHoaDon, "Hóa đơn liên quan đến hoạt động", "bi-receipt");
                break;
            }
        }

        return result == null ? NotFound() : Json(result);
    }

    private static AdminRecordDetailsViewModel NewDetail(string moduleId, int key, string title, string subtitle, string icon, string status)
    {
        var tone = status.Contains("hủy", StringComparison.OrdinalIgnoreCase) || status.Contains("khóa", StringComparison.OrdinalIgnoreCase) || status.Contains("ngừng", StringComparison.OrdinalIgnoreCase) || status.Contains("hết hàng", StringComparison.OrdinalIgnoreCase)
            ? "red"
            : status.Contains("chờ", StringComparison.OrdinalIgnoreCase) || status.Contains("chưa thanh toán", StringComparison.OrdinalIgnoreCase) || status.Contains("chưa đọc", StringComparison.OrdinalIgnoreCase)
                ? "amber"
                : status.Contains("đã", StringComparison.OrdinalIgnoreCase) || status.Contains("hoạt động", StringComparison.OrdinalIgnoreCase) || status.Contains("còn hàng", StringComparison.OrdinalIgnoreCase) || status.Contains("đang làm", StringComparison.OrdinalIgnoreCase)
                    ? "green" : "neutral";
        return new AdminRecordDetailsViewModel { ModuleId = moduleId, RecordId = key, Title = title, Subtitle = subtitle, Icon = icon, Status = status, StatusTone = tone };
    }

    private static void AddHighlight(AdminRecordDetailsViewModel model, string label, string value, string icon, string tone = "green")
        => model.Highlights.Add(new AdminRecordDetailHighlight { Label = label, Value = value, Icon = icon, Tone = tone });

    private static void AddSection(AdminRecordDetailsViewModel model, string title, string icon, params (string Label, string Value)[] fields)
    {
        model.Sections.Add(new AdminRecordDetailSection
        {
            Title = title,
            Icon = icon,
            Fields = fields.Select(field => new AdminRecordDetailField { Label = field.Label, Value = string.IsNullOrWhiteSpace(field.Value) ? "—" : field.Value }).ToList()
        });
    }

    private static void AddRelated(AdminRecordDetailsViewModel model, string moduleId, int key, string title, string subtitle, string icon, string badge = "")
    {
        if (model.RelatedItems.Any(item => item.ModuleId == moduleId && item.RecordId == key)) return;
        model.RelatedItems.Add(new AdminRecordRelatedItem { ModuleId = moduleId, RecordId = key, Title = title, Subtitle = subtitle, Icon = icon, Badge = badge });
    }

    private static string? SafeImageUrl(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return null;
        var candidate = imageUrl.Trim();
        if (candidate.StartsWith('/') && !candidate.StartsWith("//", StringComparison.Ordinal)) return candidate;
        return Uri.TryCreate(candidate, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? candidate
            : null;
    }

    private static string DefaultCourtImage(int playerCount) => playerCount switch
    {
        5 => "https://images.unsplash.com/photo-1522778119026-d647f0596c20?auto=format&fit=crop&w=1200&q=80",
        7 => "https://images.unsplash.com/photo-1518604666860-9ed391f76460?auto=format&fit=crop&w=1200&q=80",
        11 => "https://images.unsplash.com/photo-1729843352938-0e10fbf96585?auto=format&fit=crop&w=1200&q=80",
        _ => "https://images.unsplash.com/photo-1522778119026-d647f0596c20?auto=format&fit=crop&w=1200&q=80"
    };
}
