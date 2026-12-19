using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;


public partial class AdminController
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> KiemDuyetDanhGia(int key, string trangThai)
    {
        if (trangThai is not ("Đã duyệt" or "Ẩn")) return BadRequest();
        var review = await _db.DanhGias.FirstOrDefaultAsync(item => item.MaDanhGia == key);
        if (review == null) return NotFound();
        if (trangThai == "Đã duyệt" && !review.MaPhieu.HasValue)
        {
            TempData["AdminError"] = "Không thể duyệt đánh giá không gắn với phiếu đặt sân hợp lệ. Hãy xóa đánh giá rác này.";
            return RedirectToAction(nameof(Module), new { id = "danh-gia" });
        }
        review.TrangThai = trangThai;
        review.LyDoAn = trangThai == "Ẩn" ? "Được ẩn sau kiểm duyệt quản trị viên." : null;
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = trangThai == "Đã duyệt"
            ? $"Đã duyệt đánh giá #{key}; đánh giá sẽ hiển thị nếu gắn với lượt chơi hợp lệ."
            : $"Đã ẩn đánh giá #{key}.";
        return RedirectToAction(nameof(Module), new { id = "danh-gia" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> XoaDanhGia(int key)
    {
        var review = await _db.DanhGias.Include(x => x.BaoCaos).FirstOrDefaultAsync(item => item.MaDanhGia == key);
        if (review == null) return NotFound();
        if (review.BaoCaos.Count > 0)
            _db.BaoCaoDanhGias.RemoveRange(review.BaoCaos);
        _db.DanhGias.Remove(review);
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = $"Đã xóa đánh giá #{key}.";
        return RedirectToAction(nameof(Module), new { id = "danh-gia" });
    }

    [HttpGet]
[Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> Sua(string id, int key)
    {
        id = id?.ToLowerInvariant() ?? "";
        if (id == "khach-hang") return RejectCustomerManagement();
        if (id == "vai-tro") return RejectRoleEditing();
        if (!CreateEntities.TryGetValue(id, out var config)) return NotFound();
        var entity = await _db.FindAsync(config.Entity, new object?[] { key });
        if (entity == null) return NotFound();
        if (entity is NguoiDung targetAccount && IsProtectedAdminAccount(targetAccount))
            return RejectProtectedAdminAccount();
        if (entity is VaiTro targetRole && IsProtectedRole(targetRole.TenVaiTro))
        {
            TempData["AdminError"] = $"Không thể xóa vai trò cốt lõi \"{targetRole.TenVaiTro}\" của hệ thống.";
            return RedirectToAction(nameof(Module), new { id });
        }
        if (entity is PhieuDatSan targetBooking)
        {
            var hasPaidInvoice = await _db.HoaDons.AnyAsync(h => h.MaPhieu == targetBooking.MaPhieu && h.TrangThai);
            if (hasPaidInvoice || targetBooking.TrangThai is "Đã hoàn thành" or "Đã xác nhận")
            {
                TempData["AdminError"] = "Không thể xóa phiếu đã xác nhận, đã hoàn thành hoặc đã thanh toán để bảo toàn lịch sử đối soát. Hãy dùng chức năng Hủy phiếu nếu cần.";
                return RedirectToAction(nameof(Module), new { id });
            }
        }
        if (entity is PhieuDatSan booking && booking.TrangThai != "Chờ xác nhận")
        {
            TempData["AdminError"] = "Chỉ có thể sửa phiếu khi đang chờ xác nhận.";
            return RedirectToAction(nameof(Module), new { id });
        }
        var model = new AdminCreateViewModel { Id = id, Title = config.Title, IsEdit = true, RecordId = key };
        await FillCreateFields(model);
        foreach (var field in model.Fields)
        {
            var property = config.Entity.GetProperty(field.Name);
            var value = property?.GetValue(entity);
            if (value == null || field.Type == "password" || field.Type == "file") continue;
            field.Value = value switch
            {
                DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                TimeSpan time => time.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString()
            };
        }
        await SetSidebarCounts();
        ViewBag.ActiveModule = id;
        ViewData["Title"] = "S\u1eeda " + config.Title;
        return View("TaoMoi", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
[Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> Sua(string id, int key, IFormCollection form, IFormFile? hinhAnh)
    {
        id = id?.ToLowerInvariant() ?? "";
        if (id == "khach-hang") return RejectCustomerManagement();
        if (id == "vai-tro") return RejectRoleEditing();
        if (!CreateEntities.TryGetValue(id, out var config)) return NotFound();
        var entity = await _db.FindAsync(config.Entity, new object?[] { key });
        if (entity == null) return NotFound();
        if (entity is NguoiDung targetAccount && IsProtectedAdminAccount(targetAccount))
            return RejectProtectedAdminAccount();
        if (entity is VaiTro targetRole && IsProtectedRole(targetRole.TenVaiTro))
        {
            TempData["AdminError"] = $"Không thể xóa vai trò cốt lõi \"{targetRole.TenVaiTro}\" của hệ thống.";
            return RedirectToAction(nameof(Module), new { id });
        }
        if (entity is PhieuDatSan targetBooking)
        {
            var hasPaidInvoice = await _db.HoaDons.AnyAsync(h => h.MaPhieu == targetBooking.MaPhieu && h.TrangThai);
            if (hasPaidInvoice || targetBooking.TrangThai is "Đã hoàn thành" or "Đã xác nhận")
            {
                TempData["AdminError"] = "Không thể xóa phiếu đã xác nhận, đã hoàn thành hoặc đã thanh toán để bảo toàn lịch sử đối soát. Hãy dùng chức năng Hủy phiếu nếu cần.";
                return RedirectToAction(nameof(Module), new { id });
            }
        }
        if (entity is PhieuDatSan booking && booking.TrangThai != "Chờ xác nhận")
        {
            TempData["AdminError"] = "Chỉ có thể sửa phiếu khi đang chờ xác nhận.";
            return RedirectToAction(nameof(Module), new { id });
        }
        if (entity is LichLam scheduledShift && await _db.ChamCongs.AnyAsync(x =>
                x.MaLich == scheduledShift.MaLich && (x.GioVao != null || x.GioRa != null)))
        {
            TempData["AdminError"] = "Ca đã có giờ chấm công nên không thể đổi nhân viên, ngày hoặc giờ ca. Hãy điều chỉnh chấm công ở mục Chấm công.";
            return RedirectToAction(nameof(Module), new { id });
        }
        var previousRoleId = (entity as NguoiDung)?.MaVaiTro;

        var schema = new AdminCreateViewModel { Id = id, Title = config.Title, IsEdit = true, RecordId = key };
        await FillCreateFields(schema);
        var allowed = schema.Fields.Select(field => field.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var property in config.Entity.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!allowed.Contains(property.Name) || property.SetMethod == null || property.PropertyType == typeof(string) && property.Name == "HinhAnh") continue;
            if (entity is DichVu && property.Name == nameof(DichVu.DonViTinh)) continue;
            if (!form.TryGetValue(property.Name, out var raw)) continue;
            if (property.Name == "MatKhau" && string.IsNullOrWhiteSpace(raw)) continue;
            try
            {
                var target = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                object value = target == typeof(string) ? raw.ToString().Trim()
                    : target == typeof(TimeSpan) ? TimeSpan.Parse(raw.ToString(), CultureInfo.InvariantCulture)
                    : target == typeof(DateTime) ? DateTime.Parse(raw.ToString(), CultureInfo.InvariantCulture)
                    : target == typeof(bool) ? raw.ToString().Split(',').Contains("true", StringComparer.OrdinalIgnoreCase)
                    : Convert.ChangeType(raw.ToString(), target, CultureInfo.InvariantCulture)!;
                if (property.Name == "MatKhau" && entity is NguoiDung user)
                    value = new PasswordHasher<NguoiDung>().HashPassword(user, (string)value);
                property.SetValue(entity, value);
            }
            catch (Exception) when (property.PropertyType != typeof(string))
            {
                ModelState.AddModelError(property.Name, "Gi\u00e1 tr\u1ecb kh\u00f4ng h\u1ee3p l\u1ec7.");
            }
        }

        if (entity is SanBong court && hinhAnh is { Length: > 0 })
        {
            var extension = Path.GetExtension(hinhAnh.FileName).ToLowerInvariant();
            if (!new[] { ".jpg", ".jpeg", ".png", ".webp" }.Contains(extension) || hinhAnh.Length > 5 * 1024 * 1024)
                ModelState.AddModelError("hinhAnh", "\u1ea2nh ph\u1ea3i l\u00e0 JPG, PNG ho\u1eb7c WebP v\u00e0 kh\u00f4ng qu\u00e1 5 MB.");
            else
            {
                var folder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "san-bong");
                Directory.CreateDirectory(folder);
                var fileName = $"{Guid.NewGuid():N}{extension}";
                await using var stream = System.IO.File.Create(Path.Combine(folder, fileName));
                await hinhAnh.CopyToAsync(stream);
                court.HinhAnh = "/uploads/san-bong/" + fileName;
            }
        }

        var validation = new List<ValidationResult>();
        if (!Validator.TryValidateObject(entity, new ValidationContext(entity), validation, true))
            foreach (var error in validation) ModelState.AddModelError("", error.ErrorMessage ?? "D\u1eef li\u1ec7u ch\u01b0a h\u1ee3p l\u1ec7.");
        if (entity is LoaiSan editedCourtType && CourtDataRules.ValidateType(editedCourtType) is { } typeError)
            ModelState.AddModelError(nameof(LoaiSan.SoLuongToiDa), typeError);
        if (entity is SanBong editedCourt)
        {
            if (CourtDataRules.ValidateCourt(editedCourt) is { } courtError)
                ModelState.AddModelError(nameof(SanBong.DiaChi), courtError);
            if (!string.Equals(editedCourt.TrangThai, "Hoạt động", StringComparison.OrdinalIgnoreCase))
            {
                var activeFutureBookings = await _db.PhieuDatSans.CountAsync(p =>
                    p.MaSan == editedCourt.MaSan &&
                    p.NgayDat >= BookingAvailabilityService.BusinessToday &&
                    (p.TrangThai == "Chờ xác nhận" || p.TrangThai == "Đã xác nhận"));
                if (activeFutureBookings > 0)
                {
                    ModelState.AddModelError(nameof(SanBong.TrangThai),
                        $"Sân này vẫn còn {activeFutureBookings} phiếu đặt từ hôm nay trở đi đang chờ/đã xác nhận. Hãy hủy hoặc hoàn tất các phiếu đó trước khi tạm ngưng sân.");
                }
            }
        }
        if (entity is PhieuDatSan bookingToValidate)
        {
            var availability = await _availability.CheckAsync(bookingToValidate.MaSan, bookingToValidate.NgayDat,
                bookingToValidate.GioBatDau, bookingToValidate.GioKetThuc, bookingToValidate.MaPhieu);
            if (!availability.IsAvailable || !availability.TotalPrice.HasValue)
                ModelState.AddModelError(string.Empty, availability.Error ?? "Khung giờ không khả dụng.");
            else
                bookingToValidate.TongTienSan = availability.TotalPrice.Value;
        }
        if (entity is LichLam editedSchedule)
        {
            var scheduleError = await ValidateShiftScheduleAsync(editedSchedule, editedSchedule.MaLich);
            if (scheduleError != null) ModelState.AddModelError("", scheduleError);
        }
        if (entity is NhanVien employeeWithAccount && employeeWithAccount.MaNguoiDung.HasValue)
        {
            var linkedRole = await _db.NguoiDungs.Include(account => account.VaiTro)
                .Where(account => account.MaNguoiDung == employeeWithAccount.MaNguoiDung.Value)
                .Select(account => account.VaiTro!.TenVaiTro)
                .FirstOrDefaultAsync();
            if (!EmployeeAccountLinkService.IsStaffRole(linkedRole))
                ModelState.AddModelError("MaNguoiDung", "Chỉ có thể liên kết tài khoản đang có vai trò nhân viên.");
        }
        if (entity is CaLamViec shiftToAlign)
            shiftToAlign.TenCa = ShiftNameRules.AlignStandardShiftName(shiftToAlign.TenCa, shiftToAlign.ThoiGianBatDau);
        if (!ModelState.IsValid)
        {
            foreach (var field in schema.Fields)
                if (field.Type != "password" && form.TryGetValue(field.Name, out var value)) field.Value = value.ToString();
            await SetSidebarCounts();
            ViewBag.ActiveModule = id;
            return View("TaoMoi", schema);
        }

        if (entity is PhieuDatSan bookingToSave)
        {
            await using var bookingTransaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var finalAvailability = await _availability.CheckAsync(bookingToSave.MaSan, bookingToSave.NgayDat,
                bookingToSave.GioBatDau, bookingToSave.GioKetThuc, bookingToSave.MaPhieu);
            if (!finalAvailability.IsAvailable || !finalAvailability.TotalPrice.HasValue)
            {
                TempData["AdminError"] = finalAvailability.Error ?? "Khung giờ vừa được đặt. Phiếu chưa được sửa.";
                return RedirectToAction(nameof(Module), new { id });
            }
            bookingToSave.TongTienSan = finalAvailability.TotalPrice.Value;
            try
            {
                await _db.SaveChangesAsync();
                await bookingTransaction.CommitAsync();
                TempData["AdminSuccess"] = "Đã lưu thay đổi.";
            }
            catch (DbUpdateException)
            {
                TempData["AdminError"] = "Không thể lưu phiếu đặt sân. Hãy kiểm tra dữ liệu liên quan.";
            }
            return RedirectToAction(nameof(Module), new { id });
        }

        if (entity is LichLam savedSchedule)
        {
            var attendance = await _db.ChamCongs.FirstOrDefaultAsync(x => x.MaLich == savedSchedule.MaLich);
            var assignedShift = await _db.CaLamViecs.AsNoTracking().FirstAsync(x => x.MaCa == savedSchedule.MaCa);
            if (attendance == null)
                _db.ChamCongs.Add(CreateScheduleAttendance(savedSchedule, assignedShift));
            else
            {
                attendance.NgayLamDuKien = savedSchedule.NgayLam.Date;
                attendance.GioBatDauDuKien = assignedShift.ThoiGianBatDau;
                attendance.GioKetThucDuKien = assignedShift.ThoiGianKetThuc;
            }
        }

        if (entity is NguoiDung account)
        {
            var newRoleName = await _db.VaiTros.AsNoTracking()
                .Where(role => role.MaVaiTro == account.MaVaiTro)
                .Select(role => role.TenVaiTro)
                .FirstOrDefaultAsync();
            if (EmployeeAccountLinkService.IsStaffRole(newRoleName))
                await EmployeeAccountLinkService.EnsureProfileForAccountAsync(_db, account, newRoleName!);
            else if (previousRoleId.HasValue && previousRoleId.Value != account.MaVaiTro)
            {
                var formerEmployee = await _db.NhanViens
                    .FirstOrDefaultAsync(employee => employee.MaNguoiDung == account.MaNguoiDung);
                if (formerEmployee != null)
                {
                    formerEmployee.MaNguoiDung = null;
                    formerEmployee.TrangThai = false;
                    formerEmployee.LyDoKhoa = "Tài khoản đã được chuyển khỏi vai trò nhân viên.";
                }
            }

            if (previousRoleId.HasValue && previousRoleId.Value != account.MaVaiTro)
            {
                _db.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = account.MaNguoiDung,
                    NgayGui = DateTime.Now,
                    TrangThai = false,
                    NoiDung = EmployeeAccountLinkService.IsStaffRole(newRoleName)
                        ? $"Vai trò tài khoản của bạn đã được đổi thành {newRoleName}. Bạn có thể đăng nhập bằng tài khoản hiện tại để vào trang Nhân viên."
                        : $"Vai trò tài khoản của bạn đã được cập nhật thành {newRoleName ?? "không xác định"}."
                });
            }
        }
        else if (entity is NhanVien employee)
        {
            await EmployeeAccountLinkService.LinkEmployeeToExistingAccountAsync(_db, employee);
            await EmployeeAccountLinkService.SyncAccountFromEmployeeAsync(_db, employee);
        }

        try
        {
            await _db.SaveChangesAsync();
            TempData["AdminSuccess"] = "\u0110\u00e3 l\u01b0u thay \u0111\u1ed5i.";
            return RedirectToAction(nameof(Module), new { id });
        }
        catch (DbUpdateException)
        {
            TempData["AdminError"] = "Kh\u00f4ng l\u01b0u \u0111\u01b0\u1ee3c. H\u00e3y ki\u1ec3m tra d\u1eef li\u1ec7u li\u00ean quan.";
            return RedirectToAction(nameof(Module), new { id });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
[Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> DoiTrangThai(string id, int key, string? lyDoKhoa)
    {
        id = id?.ToLowerInvariant() ?? "";
        if (id == "khach-hang") return RejectCustomerManagement();
        var currentUserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId) ? parsedUserId : 0;
        var reason = lyDoKhoa?.Trim();
        if (reason?.Length > 500)
        {
            TempData["AdminError"] = "Lý do khóa không được vượt quá 500 ký tự.";
            return RedirectToAction(nameof(Module), new { id });
        }

        string tenBanGhi;
        bool dangHoatDong;
        switch (id)
        {
            case "nguoi-dung":
            {
                var account = await _db.NguoiDungs.Include(x => x.NhanVien).FirstOrDefaultAsync(x => x.MaNguoiDung == key);
                if (account == null) return NotFound();
                if (IsProtectedAdminAccount(account)) return RejectProtectedAdminAccount();
                if (account.MaNguoiDung == currentUserId && account.TrangThai)
                {
                    TempData["AdminError"] = "Bạn không thể tự khóa tài khoản đang đăng nhập.";
                    return RedirectToAction(nameof(Module), new { id });
                }
                if (account.TrangThai && string.IsNullOrWhiteSpace(reason))
                {
                    TempData["AdminError"] = "Vui lòng nhập lý do khóa tài khoản.";
                    return RedirectToAction(nameof(Module), new { id });
                }
                account.TrangThai = !account.TrangThai;
                account.LyDoKhoa = account.TrangThai ? null : reason;
                if (account.NhanVien != null)
                {
                    account.NhanVien.TrangThai = account.TrangThai;
                    account.NhanVien.LyDoKhoa = account.LyDoKhoa;
                }
                tenBanGhi = "Tài khoản";
                dangHoatDong = account.TrangThai;
                break;
            }
            case "khach-hang":
            {
                var customer = await _db.KhachHangs.FindAsync(key);
                if (customer == null) return NotFound();
                if (customer.TrangThai && string.IsNullOrWhiteSpace(reason))
                {
                    TempData["AdminError"] = "Vui lòng nhập lý do khóa khách hàng.";
                    return RedirectToAction(nameof(Module), new { id });
                }
                customer.TrangThai = !customer.TrangThai;
                customer.LyDoKhoa = customer.TrangThai ? null : reason;
                tenBanGhi = "Khách hàng";
                dangHoatDong = customer.TrangThai;
                break;
            }
            case "nhan-vien":
            {
                var employee = await _db.NhanViens.Include(x => x.NguoiDung).FirstOrDefaultAsync(x => x.MaNhanVien == key);
                if (employee == null) return NotFound();
                if (employee.TrangThai && string.IsNullOrWhiteSpace(reason))
                {
                    TempData["AdminError"] = "Vui lòng nhập lý do khóa nhân viên.";
                    return RedirectToAction(nameof(Module), new { id });
                }
                employee.TrangThai = !employee.TrangThai;
                employee.LyDoKhoa = employee.TrangThai ? null : reason;
                if (employee.NguoiDung != null)
                {
                    employee.NguoiDung.TrangThai = employee.TrangThai;
                    employee.NguoiDung.LyDoKhoa = employee.LyDoKhoa;
                }
                tenBanGhi = "Nhân viên";
                dangHoatDong = employee.TrangThai;
                break;
            }
            default:
                return NotFound();
        }

        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = $"Đã {(dangHoatDong ? "mở khóa" : "khóa")} {tenBanGhi.ToLowerInvariant()}.";
        return RedirectToAction(nameof(Module), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
[Authorize(Roles = "Admin,Super Admin,Quản trị viên,Quản lý sân")]
    public async Task<IActionResult> Xoa(string id, int key)
    {
        id = id?.ToLowerInvariant() ?? "";
        if (id == "khach-hang") return RejectCustomerManagement();
        if (!CreateEntities.TryGetValue(id, out var config)) return NotFound();
        var entity = await _db.FindAsync(config.Entity, new object?[] { key });
        if (entity == null) return NotFound();
        if (entity is NguoiDung targetAccount && IsProtectedAdminAccount(targetAccount))
            return RejectProtectedAdminAccount();
        if (entity is VaiTro targetRole && IsProtectedRole(targetRole.TenVaiTro))
        {
            TempData["AdminError"] = $"Không thể xóa vai trò cốt lõi \"{targetRole.TenVaiTro}\" của hệ thống.";
            return RedirectToAction(nameof(Module), new { id });
        }
        if (entity is PhieuDatSan targetBooking)
        {
            var hasPaidInvoice = await _db.HoaDons.AnyAsync(h => h.MaPhieu == targetBooking.MaPhieu && h.TrangThai);
            if (hasPaidInvoice || targetBooking.TrangThai is "Đã hoàn thành" or "Đã xác nhận")
            {
                TempData["AdminError"] = "Không thể xóa phiếu đã xác nhận, đã hoàn thành hoặc đã thanh toán để bảo toàn lịch sử đối soát. Hãy dùng chức năng Hủy phiếu nếu cần.";
                return RedirectToAction(nameof(Module), new { id });
            }
        }
        if (id == "lich-lam" && entity is LichLam schedule)
        {
            if (await _db.ChamCongs.AnyAsync(x => x.MaLich == schedule.MaLich && (x.GioVao != null || x.GioRa != null)))
            {
                TempData["AdminError"] = "Lịch đã có giờ chấm công nên không thể hủy để giữ nguyên lịch sử. Hãy ghi nhận điều chỉnh nếu ca bị nhập nhầm.";
                return RedirectToAction(nameof(Module), new { id });
            }
            schedule.TrangThai = false;
            await _db.SaveChangesAsync();
            TempData["AdminSuccess"] = "Đã hủy lịch làm. Lịch sử chấm công vẫn được giữ lại.";
            return RedirectToAction(nameof(Module), new { id });
        }
        _db.Remove(entity);
        try
        {
            await _db.SaveChangesAsync();
            TempData["AdminSuccess"] = "\u0110\u00e3 x\u00f3a b\u1ea3n ghi.";
        }
        catch (DbUpdateException)
        {
            TempData["AdminError"] = "B\u1ea3n ghi \u0111ang \u0111\u01b0\u1ee3c s\u1eed d\u1ee5ng n\u00ean kh\u00f4ng th\u1ec3 x\u00f3a.";
        }
        return RedirectToAction(nameof(Module), new { id });
    }

    private static bool IsProtectedAdminAccount(NguoiDung account) =>
        string.Equals(account.TenDangNhap, "admin", StringComparison.OrdinalIgnoreCase);

    private static bool IsProtectedRole(string? roleName) =>
        roleName is "Admin" or "Super Admin" or "Quản trị viên" or "Quản lý sân" or "Nhân viên" or "Nhân viên thu ngân" or "Khách hàng";

    private IActionResult RejectProtectedAdminAccount()
    {
        TempData["AdminError"] = "Tài khoản admin hệ thống chỉ được xem chi tiết, không thể sửa, xóa hoặc khóa.";
        return RedirectToAction(nameof(Module), new { id = "nguoi-dung" });
    }
}
