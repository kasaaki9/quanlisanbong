using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Models;

namespace QuanLySanBong.Data;

public static class DevelopmentDataSeeder
{
    private const string Marker = "[Dữ liệu mẫu]";

    private sealed record BookingPlan(
        int CustomerIndex, int CourtIndex, int DayOffset, int StartHour,
        string Status, bool Paid, int ServiceIndex);

    public static async Task SeedAsync(AppDbContext db)
    {
        var customerRole = await db.VaiTros.FirstOrDefaultAsync(x =>
            x.TenVaiTro == "Khách hàng" || x.TenVaiTro == "KhachHang");
        if (customerRole == null)
        {
            customerRole = new VaiTro { TenVaiTro = "Khách hàng" };
            db.VaiTros.Add(customerRole);
        }

        var staffRole = await db.VaiTros.FirstOrDefaultAsync(x =>
            x.TenVaiTro == "Nhân viên" || x.TenVaiTro == "Nhân viên thu ngân");
        if (staffRole == null)
        {
            staffRole = new VaiTro { TenVaiTro = "Nhân viên" };
            db.VaiTros.Add(staffRole);
        }

        await db.SaveChangesAsync();

        var markedCourtDescriptions = await db.SanBongs
            .Where(court => court.MoTa != null && court.MoTa.StartsWith(Marker))
            .ToListAsync();
        foreach (var court in markedCourtDescriptions)
            court.MoTa = court.MoTa![Marker.Length..].TrimStart();
        if (markedCourtDescriptions.Count > 0)
            await db.SaveChangesAsync();

        var markedReviews = await db.DanhGias
            .Where(review => review.NoiDung != null && review.NoiDung.StartsWith(Marker))
            .ToListAsync();
        foreach (var review in markedReviews)
            review.NoiDung = review.NoiDung![Marker.Length..].TrimStart();
        if (markedReviews.Count > 0)
            await db.SaveChangesAsync();
        var courtSamples = new[]
        {
            (Players: 5, Code: "A2", Lat: 10.7781, Lng: 106.7018),
            (Players: 5, Code: "A3", Lat: 10.7790, Lng: 106.7030),
            (Players: 7, Code: "B2", Lat: 10.7770, Lng: 106.7024),
            (Players: 7, Code: "B3", Lat: 10.7800, Lng: 106.7040),
            (Players: 11, Code: "C2", Lat: 10.7810, Lng: 106.7050),
            (Players: 11, Code: "C3", Lat: 10.7820, Lng: 106.7060)
        };

        foreach (var sample in courtSamples)
        {
            var fieldName = $"Sân {sample.Players} người ({sample.Code})";
            if (await db.SanBongs.AnyAsync(x => x.TenSan == fieldName)) continue;

            var fieldType = await db.LoaiSans.FirstOrDefaultAsync(x => x.SoLuongToiDa == sample.Players);
            if (fieldType == null) continue;

            var image = sample.Players switch
            {
                5 => "https://images.unsplash.com/photo-1522778119026-d647f0596c20?auto=format&fit=crop&w=1200&q=80",
                7 => "https://images.unsplash.com/photo-1518604666860-9ed391f76460?auto=format&fit=crop&w=1200&q=80",
                _ => "https://images.unsplash.com/photo-1729843352938-0e10fbf96585?auto=format&fit=crop&w=1200&q=80"
            };

            db.SanBongs.Add(new SanBong
            {
                TenSan = fieldName,
                MaLoaiSan = fieldType.MaLoaiSan,
                MoTa = "Sân cỏ nhân tạo, có đèn chiếu sáng buổi tối.",
                HinhAnh = image,
                DiaChi = "Quận 1, Thành phố Hồ Chí Minh",
                ViDo = sample.Lat,
                KinhDo = sample.Lng,
                TrangThai = "Hoạt động"
            });
        }

        await db.SaveChangesAsync();

        var allCourtsForCleanup = await db.SanBongs.OrderBy(c => c.MaSan).ToListAsync();
        var courtsUpdated = false;
        for (var idx = 0; idx < allCourtsForCleanup.Count; idx++)
        {
            var court = allCourtsForCleanup[idx];
            var normalizedName = System.Text.RegularExpressions.Regex.Replace(court.TenSan.Trim(), @"(?<=\S)\(", " (");
            if (normalizedName.StartsWith("sân ", StringComparison.Ordinal))
                normalizedName = "Sân " + normalizedName[4..];
            if (normalizedName != court.TenSan)
            {
                court.TenSan = normalizedName;
                courtsUpdated = true;
            }

            if (string.IsNullOrWhiteSpace(court.DiaChi))
            {
                court.DiaChi = "Quận 1, Thành phố Hồ Chí Minh";
                courtsUpdated = true;
            }

            var desc = court.MoTa?.Trim() ?? string.Empty;
            if (desc is "sân như cái ghế" or "đẹp" or "okokoko" or "dc rồi")
            {
                court.MoTa = "Sân cỏ nhân tạo tiêu chuẩn, có đèn chiếu sáng buổi tối và khu vực nghỉ ngơi thoáng mát.";
                courtsUpdated = true;
            }

            if (!court.ViDo.HasValue || !court.KinhDo.HasValue)
            {
                var addr = court.DiaChi ?? string.Empty;
                if (addr.Contains("Hồ Chí Minh", StringComparison.OrdinalIgnoreCase) ||
                    addr.Contains("TP.HCM", StringComparison.OrdinalIgnoreCase))
                {
                    court.ViDo = 10.7765 + (idx % 10) * 0.0008;
                    court.KinhDo = 106.7005 + (idx % 10) * 0.0008;
                    courtsUpdated = true;
                }
            }
        }
        if (courtsUpdated)
            await db.SaveChangesAsync();

        var fields = await db.SanBongs.Include(x => x.BangGias).ToListAsync();
        foreach (var field in fields)
        {
            var players = await db.LoaiSans.Where(x => x.MaLoaiSan == field.MaLoaiSan)
                .Select(x => x.SoLuongToiDa).FirstOrDefaultAsync();
            var prices = players switch
            {
                5 => new[] { 160000m, 220000m, 300000m },
                7 => new[] { 280000m, 350000m, 450000m },
                _ => new[] { 550000m, 700000m, 900000m }
            };
            var bands = new[] { (Start: 6, End: 15), (Start: 15, End: 18), (Start: 18, End: 23) };

            for (var i = 0; i < bands.Length; i++)
            {
                var band = bands[i];
                if (field.BangGias.Any(x => x.GioBatDau == TimeSpan.FromHours(band.Start) &&
                                            x.GioKetThuc == TimeSpan.FromHours(band.End)))
                    continue;

                db.BangGias.Add(new BangGia
                {
                    MaSan = field.MaSan,
                    GioBatDau = TimeSpan.FromHours(band.Start),
                    GioKetThuc = TimeSpan.FromHours(band.End),
                    GiaTien = prices[i],
                    LoaiNgay = "Tất cả"
                });
            }
        }

        var serviceSamples = new[]
        {
            (Name: "Nước suối", Price: 10000m, Unit: "chai", Stock: 120),
            (Name: "Nước điện giải", Price: 18000m, Unit: "chai", Stock: 80),
            (Name: "Thuê bóng", Price: 30000m, Unit: "trận", Stock: 20),
            (Name: "Thuê giày", Price: 50000m, Unit: "đôi", Stock: 24),
            (Name: "Áo bib", Price: 20000m, Unit: "bộ", Stock: 40),
            (Name: "Trọng tài", Price: 150000m, Unit: "trận", Stock: 10)
        };

        foreach (var sample in serviceSamples)
        {
            if (await db.DichVus.AnyAsync(x => x.TenDichVu == sample.Name)) continue;
            db.DichVus.Add(new DichVu
            {
                TenDichVu = sample.Name,
                DonGia = sample.Price,
                DonViTinh = sample.Unit,
                SoLuongTon = sample.Stock
            });
        }

        foreach (var method in new[] { "Tiền mặt", "Chuyển khoản", "Thẻ", "Ví điện tử" })
        {
            if (!await db.LoaiThanhToans.AnyAsync(x => x.TenLoaiTT == method))
                db.LoaiThanhToans.Add(new LoaiThanhToan { TenLoaiTT = method });
        }

        await db.SaveChangesAsync();

        var customerSeeds = new[]
        {
            (Username: "khach01", Name: "Nguyễn Minh Anh", Email: "khach01@example.com", Phone: "0912345601"),
            (Username: "khach02", Name: "Trần Quốc Bảo", Email: "khach02@example.com", Phone: "0912345602"),
            (Username: "khach03", Name: "Lê Hoàng Nam", Email: "khach03@example.com", Phone: "0912345603"),
            (Username: "khach04", Name: "Phạm Thu Hà", Email: "khach04@example.com", Phone: "0912345604"),
            (Username: "khach05", Name: "Đỗ Minh Khang", Email: "khach05@example.com", Phone: "0912345605"),
            (Username: "khach06", Name: "Võ Gia Huy", Email: "khach06@example.com", Phone: "0912345606"),
            (Username: "khach07", Name: "Bùi Thanh Tâm", Email: "khach07@example.com", Phone: "0912345607"),
            (Username: "khach08", Name: "Đặng Ngọc Linh", Email: "khach08@example.com", Phone: "0912345608")
        };
        var staffSeeds = new[]
        {
            (Username: "nhanvien01", Name: "Nguyễn Văn Hùng", Email: "nhanvien01@example.com", Phone: "0923456701", Title: "Quản lý ca"),
            (Username: "nhanvien02", Name: "Trần Thị Mai", Email: "nhanvien02@example.com", Phone: "0923456702", Title: "Nhân viên sân"),
            (Username: "nhanvien03", Name: "Lê Quốc Việt", Email: "nhanvien03@example.com", Phone: "0923456703", Title: "Thu ngân"),
            (Username: "nhanvien04", Name: "Phạm Đức Long", Email: "nhanvien04@example.com", Phone: "0923456704", Title: "Nhân viên sân")
        };

        var legacyDemoAccounts = await db.NguoiDungs
            .Where(account => account.TenDangNhap.StartsWith("demo.khach") ||
                              account.TenDangNhap.StartsWith("demo.nhanvien"))
            .ToListAsync();
        foreach (var account in legacyDemoAccounts)
        {
            account.TenDangNhap = account.TenDangNhap["demo.".Length..];
            if (account.Email?.StartsWith("demo.", StringComparison.OrdinalIgnoreCase) == true)
                account.Email = account.Email["demo.".Length..];
        }

        var legacyDemoCustomers = await db.KhachHangs
            .Where(customer => customer.Email != null && customer.Email.StartsWith("demo.khach"))
            .ToListAsync();
        foreach (var customer in legacyDemoCustomers)
            customer.Email = customer.Email!["demo.".Length..];

        var legacyDemoEmployees = await db.NhanViens
            .Where(employee => employee.Email != null && employee.Email.StartsWith("demo.nhanvien"))
            .ToListAsync();
        foreach (var employee in legacyDemoEmployees)
            employee.Email = employee.Email!["demo.".Length..];

        if (legacyDemoAccounts.Count + legacyDemoCustomers.Count + legacyDemoEmployees.Count > 0)
            await db.SaveChangesAsync();
        var hasher = new PasswordHasher<NguoiDung>();
        var customerAccounts = new List<NguoiDung>();
        foreach (var sample in customerSeeds)
        {
            var account = await db.NguoiDungs.FirstOrDefaultAsync(x => x.TenDangNhap == sample.Username);
            if (account == null)
            {
                account = new NguoiDung
                {
                    TenDangNhap = sample.Username,
                    HoTen = sample.Name,
                    Email = sample.Email,
                    SoDienThoai = sample.Phone,
                    MaVaiTro = customerRole.MaVaiTro,
                    TrangThai = true
                };
                account.MatKhau = hasher.HashPassword(account, "Demo@123");
                db.NguoiDungs.Add(account);
            }
            customerAccounts.Add(account);
        }

        var staffAccounts = new List<NguoiDung>();
        foreach (var sample in staffSeeds)
        {
            var account = await db.NguoiDungs.FirstOrDefaultAsync(x => x.TenDangNhap == sample.Username);
            if (account == null)
            {
                account = new NguoiDung
                {
                    TenDangNhap = sample.Username,
                    HoTen = sample.Name,
                    Email = sample.Email,
                    SoDienThoai = sample.Phone,
                    MaVaiTro = staffRole.MaVaiTro,
                    TrangThai = true
                };
                account.MatKhau = hasher.HashPassword(account, "Demo@123");
                db.NguoiDungs.Add(account);
            }
            staffAccounts.Add(account);
        }

        await db.SaveChangesAsync();

        var customers = new List<KhachHang>();
        for (var i = 0; i < customerSeeds.Length; i++)
        {
            var sample = customerSeeds[i];
            var profile = await db.KhachHangs.FirstOrDefaultAsync(x => x.Email == sample.Email);
            if (profile == null)
            {
                profile = new KhachHang
                {
                    HoTen = sample.Name,
                    Email = sample.Email,
                    SoDienThoai = sample.Phone,
                    DiaChi = i % 2 == 0 ? "Quận 1, Thành phố Hồ Chí Minh" : "Quận 3, Thành phố Hồ Chí Minh",
                    NgayTao = DateTime.Today.AddDays(-30 - i * 3),
                    TrangThai = true
                };
                db.KhachHangs.Add(profile);
            }
            customers.Add(profile);
        }

        var employees = new List<NhanVien>();
        for (var i = 0; i < staffSeeds.Length; i++)
        {
            var sample = staffSeeds[i];
            var account = staffAccounts[i];
            var profile = await db.NhanViens.FirstOrDefaultAsync(x => x.MaNguoiDung == account.MaNguoiDung);
            if (profile == null)
            {
                profile = new NhanVien
                {
                    HoTen = sample.Name,
                    Email = sample.Email,
                    SoDienThoai = sample.Phone,
                    ChucVu = sample.Title,
                    TrangThai = true,
                    MaNguoiDung = account.MaNguoiDung
                };
                db.NhanViens.Add(profile);
            }
            employees.Add(profile);
        }

        await db.SaveChangesAsync();

        var shiftNames = new[] { "Ca sáng", "Ca chiều", "Ca tối" };
        var shiftsByEmployee = new Dictionary<int, List<CaLamViec>>();
        foreach (var employee in employees)
        {
            var employeeShifts = new List<CaLamViec>();
            for (var i = 0; i < shiftNames.Length; i++)
            {
                var shift = await db.CaLamViecs.FirstOrDefaultAsync(x =>
                    x.MaNhanVien == employee.MaNhanVien && x.TenCa == shiftNames[i]);
                if (shift == null)
                {
                    var hours = i switch
                    {
                        0 => (Start: 6, End: 12),
                        1 => (Start: 12, End: 18),
                        _ => (Start: 18, End: 23)
                    };
                    shift = new CaLamViec
                    {
                        MaNhanVien = employee.MaNhanVien,
                        TenCa = shiftNames[i],
                        ThoiGianBatDau = TimeSpan.FromHours(hours.Start),
                        ThoiGianKetThuc = TimeSpan.FromHours(hours.End)
                    };
                    db.CaLamViecs.Add(shift);
                }
                employeeShifts.Add(shift);
            }
            shiftsByEmployee[employee.MaNhanVien] = employeeShifts;
        }

        await db.SaveChangesAsync();

        var existingSchedules = await db.LichLams.ToListAsync();
        for (var dayOffset = -7; dayOffset <= 13; dayOffset++)
        {
            var date = DateTime.Today.AddDays(dayOffset);
            for (var employeeIndex = 0; employeeIndex < employees.Count; employeeIndex++)
            {
                var employee = employees[employeeIndex];
                var employeeShifts = shiftsByEmployee[employee.MaNhanVien];
                var shift = employeeShifts[(dayOffset + 7 + employeeIndex) % employeeShifts.Count];
                if (existingSchedules.Any(x => x.MaNhanVien == employee.MaNhanVien &&
                                               x.MaCa == shift.MaCa &&
                                               x.NgayLam.Date == date.Date))
                    continue;

                var schedule = new LichLam
                {
                    MaNhanVien = employee.MaNhanVien,
                    MaCa = shift.MaCa,
                    NgayLam = date,
                    TrangThai = true
                };
                db.LichLams.Add(schedule);
                existingSchedules.Add(schedule);
            }
        }

        await db.SaveChangesAsync();

        var schedulesMissingAttendance = await db.LichLams
            .Include(schedule => schedule.CaLamViec)
            .Where(schedule => !db.ChamCongs.Any(attendance => attendance.MaLich == schedule.MaLich))
            .ToListAsync();
        foreach (var schedule in schedulesMissingAttendance)
        {
            if (schedule.CaLamViec == null) continue;
            db.ChamCongs.Add(new ChamCong
            {
                MaLich = schedule.MaLich,
                NgayLamDuKien = schedule.NgayLam.Date,
                GioBatDauDuKien = schedule.CaLamViec.ThoiGianBatDau,
                GioKetThucDuKien = schedule.CaLamViec.ThoiGianKetThuc,
                NgayTao = DateTimeOffset.UtcNow
            });
        }
        if (schedulesMissingAttendance.Count > 0)
            await db.SaveChangesAsync();

        var demoCourtCodes = courtSamples.Select(x => $"Sân {x.Players} người ({x.Code})").ToList();
        var demoCourts = await db.SanBongs.Include(x => x.BangGias)
            .Where(x => demoCourtCodes.Contains(x.TenSan)).OrderBy(x => x.TenSan).ToListAsync();
        var services = await db.DichVus.OrderBy(x => x.MaDichVu).ToListAsync();

        var createdBookings = new List<(PhieuDatSan Booking, BookingPlan Plan)>();
        var bookingPlans = new[]
        {
            new BookingPlan(0, 0, -24, 6, "Đã hoàn thành", true, 0),
            new BookingPlan(1, 1, -21, 15, "Đã hoàn thành", true, 1),
            new BookingPlan(2, 2, -18, 18, "Đã hoàn thành", true, 2),
            new BookingPlan(3, 3, -15, 20, "Đã hoàn thành", true, 3),
            new BookingPlan(4, 4, -12, 9, "Đã hoàn thành", false, 4),
            new BookingPlan(5, 5, -9, 18, "Đã hoàn thành", true, 5),
            new BookingPlan(6, 0, -5, 6, "Đã xác nhận", false, 1),
            new BookingPlan(7, 1, -3, 15, "Đã xác nhận", false, 2),
            new BookingPlan(0, 2, -1, 18, "Đã xác nhận", false, 3),
            new BookingPlan(1, 3, 1, 18, "Chờ xác nhận", false, 4),
            new BookingPlan(2, 4, 2, 15, "Chờ xác nhận", false, 0),
            new BookingPlan(3, 5, 3, 20, "Chờ xác nhận", false, 5),
            new BookingPlan(4, 0, -7, 20, "Đã hủy", false, -1),
            new BookingPlan(5, 1, -6, 9, "Đã hủy", false, -1)
        };

        var alreadySeededBookings = await db.PhieuDatSans.AnyAsync(x =>
            x.GhiChu != null && x.GhiChu.StartsWith(Marker));
        if (!alreadySeededBookings && demoCourts.Count == 6 && customers.Count == customerSeeds.Length &&
            employees.Count == staffSeeds.Length && services.Count > 0)
        {
            foreach (var plan in bookingPlans)
            {
                var field = demoCourts[plan.CourtIndex];
                var date = DateTime.Today.AddDays(plan.DayOffset);
                var start = TimeSpan.FromHours(plan.StartHour);
                var end = start.Add(TimeSpan.FromMinutes(90));
                var conflict = await db.PhieuDatSans.AnyAsync(x =>
                    x.MaSan == field.MaSan && x.NgayDat == date &&
                    !x.TrangThai.Contains("hủy") &&
                    x.GioBatDau < end && x.GioKetThuc > start);
                if (conflict) continue;

                var rate = field.BangGias.FirstOrDefault(x =>
                    x.GioBatDau <= start && x.GioKetThuc >= end);
                if (rate == null) continue;

                var customerIndex = plan.CustomerIndex % customers.Count;
                var booking = new PhieuDatSan
                {
                    MaKhachHang = customers[customerIndex].MaKhachHang,
                    MaNguoiDungDat = customerAccounts[customerIndex].MaNguoiDung,
                    MaSan = field.MaSan,
                    NgayDat = date,
                    GioBatDau = start,
                    GioKetThuc = end,
                    TongTienSan = decimal.Round(rate.GiaTien * 1.5m, 0),
                    TrangThai = plan.Status,
                    GhiChu = $"{Marker} Phiếu dùng để minh họa giao diện quản lý.",
                    NgayTao = DateTime.Now.AddMinutes(-plan.CustomerIndex * 13)
                };

                if (plan.ServiceIndex >= 0 && plan.ServiceIndex < services.Count)
                {
                    var service = services[plan.ServiceIndex];
                    if (service.SoLuongTon > 0)
                    {
                        booking.DichVuDatSans.Add(new PhieuDatSanDichVu
                        {
                            MaDichVu = service.MaDichVu,
                            TenDichVu = service.TenDichVu,
                            DonViTinh = service.DonViTinh,
                            SoLuong = 1,
                            DonGia = service.DonGia
                        });
                        service.SoLuongTon--;
                    }
                }

                db.PhieuDatSans.Add(booking);
                createdBookings.Add((booking, plan));
            }

            await db.SaveChangesAsync();

            var paymentMethods = new[] { "Tiền mặt", "Chuyển khoản", "Thẻ", "Ví điện tử" };
            foreach (var item in createdBookings.Where(x =>
                         x.Plan.Status is "Đã xác nhận" or "Đã hoàn thành"))
            {
                var booking = item.Booking;
                var customerIndex = item.Plan.CustomerIndex % customers.Count;
                var serviceTotal = booking.DichVuDatSans.Sum(x => x.SoLuong * x.DonGia);
                var paid = item.Plan.Status == "Đã hoàn thành" && item.Plan.Paid;
                var method = paid ? paymentMethods[customerIndex % paymentMethods.Length] : null;
                var invoice = new HoaDon
                {
                    MaPhieu = booking.MaPhieu,
                    MaNhanVienLap = employees[customerIndex % employees.Count].MaNhanVien,
                    NgayLap = item.Plan.DayOffset < 0
                        ? booking.NgayDat.Add(booking.GioKetThuc)
                        : DateTime.Now,
                    TongTienSan = booking.TongTienSan,
                    TongTienDichVu = serviceTotal,
                    TongCong = booking.TongTienSan + serviceTotal,
                    PhuongThucThanhToan = method,
                    TrangThai = paid
                };

                foreach (var serviceLine in booking.DichVuDatSans)
                    invoice.ChiTietHoaDons.Add(new ChiTietHoaDon
                    {
                        MaDichVu = serviceLine.MaDichVu,
                        SoLuong = serviceLine.SoLuong,
                        DonGia = serviceLine.DonGia,
                        ThanhTien = serviceLine.SoLuong * serviceLine.DonGia
                    });

                db.HoaDons.Add(invoice);
            }

            await db.SaveChangesAsync();

            var completedBookings = createdBookings.Where(x => x.Plan.Status == "Đã hoàn thành").ToList();
            var reviewTexts = new[]
            {
                "Sân sạch, mặt cỏ tốt và đèn sáng.",
                "Nhân viên hỗ trợ nhiệt tình, đặt sân nhanh.",
                "Khung giờ buổi tối rất tiện cho đội mình.",
                "Dịch vụ thuê bóng đầy đủ, sẽ quay lại."
            };
            for (var i = 0; i < Math.Min(4, completedBookings.Count); i++)
            {
                var booking = completedBookings[i].Booking;
                if (await db.DanhGias.AnyAsync(x => x.MaPhieu == booking.MaPhieu))
                    continue;
                db.DanhGias.Add(new DanhGia
                {
                    MaPhieu = booking.MaPhieu,
                    MaSan = booking.MaSan,
                    MaNguoiDung = booking.MaNguoiDungDat!.Value,
                    SoSao = i == 2 ? 4 : 5,
                    NoiDung = reviewTexts[i],
                    NgayDanhGia = booking.NgayDat.AddDays(1),
                    TrangThai = "Đã duyệt"
                });
            }

            var notificationTexts = new[]
            {
                "Lịch đặt sân của bạn đã được cập nhật.",
                "Ưu đãi thuê bóng áp dụng trong tuần này.",
                "Hóa đơn đã sẵn sàng để kiểm tra.",
                "Nhớ đến sân trước giờ đá 15 phút nhé."
            };
            foreach (var (account, index) in customerAccounts.Select((account, index) => (account, index)))
            {
                if (await db.ThongBaos.AnyAsync(x => x.MaNguoiDung == account.MaNguoiDung &&
                                                      x.NoiDung.StartsWith(Marker)))
                    continue;
                db.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = account.MaNguoiDung,
                    NoiDung = $"{Marker} {notificationTexts[index % notificationTexts.Length]}",
                    NgayGui = DateTime.Now.AddDays(-index),
                    TrangThai = index % 2 == 0
                });
            }

            var supportCases = new[]
            {
                ("Hỏi về khung giờ đặt sân", "Khách muốn đổi giờ đá sang buổi tối.", "Đang xử lý"),
                ("Hỏi thông tin dịch vụ", "Khách cần thuê bóng và áo bib.", "Đã trả lời"),
                ("Góp ý chất lượng mặt sân", "Đề nghị kiểm tra lưới ở khu vực khung thành.", "Chưa xử lý"),
                ("Hỏi cách thanh toán", "Khách muốn biết các phương thức thanh toán.", "Đã trả lời")
            };
            for (var i = 0; i < supportCases.Length; i++)
            {
                var title = $"{Marker} {supportCases[i].Item1}";
                if (await db.HoTros.AnyAsync(x => x.TieuDe == title)) continue;
                db.HoTros.Add(new HoTro
                {
                    MaNguoiDung = customerAccounts[i].MaNguoiDung,
                    TieuDe = title,
                    NoiDung = supportCases[i].Item2,
                    TrangThai = supportCases[i].Item3,
                    NgayTao = DateTime.Now.AddDays(-i - 1)
                });
            }

            await db.SaveChangesAsync();

            if (!await db.LichSus.AnyAsync(x => x.MoTa != null && x.MoTa.StartsWith(Marker)))
            {
                var staffLogins = staffAccounts.Select(x => x.MaNguoiDung).ToList();
                foreach (var (account, index) in customerAccounts.Select((account, index) => (account, index)).Take(5))
                    db.LichSus.Add(new LichSu
                    {
                        MaNguoiDung = account.MaNguoiDung,
                        HanhDong = "Đăng nhập",
                        ThoiGian = DateTime.Now.AddHours(-index - 1),
                        MoTa = $"{Marker} Lịch sử đăng nhập tài khoản {account.TenDangNhap}."
                    });

                foreach (var (booking, plan) in createdBookings)
                {
                    var customerIndex = plan.CustomerIndex % customers.Count;
                    db.LichSus.Add(new LichSu
                    {
                        MaNguoiDung = customerAccounts[customerIndex].MaNguoiDung,
                        MaSan = booking.MaSan,
                        MaPhieu = booking.MaPhieu,
                        HanhDong = "Đặt sân",
                        ThoiGian = DateTime.Now.AddMinutes(-plan.CustomerIndex * 17),
                        MoTa = $"{Marker} Khách tạo phiếu #{booking.MaPhieu} ở trạng thái {booking.TrangThai}."
                    });

                    if (plan.Status is "Đã xác nhận" or "Đã hoàn thành")
                        db.LichSus.Add(new LichSu
                        {
                            MaNguoiDung = staffLogins[customerIndex % staffLogins.Count],
                            MaSan = booking.MaSan,
                            MaPhieu = booking.MaPhieu,
                            HanhDong = "Xác nhận đặt sân",
                            ThoiGian = DateTime.Now.AddMinutes(-customerIndex * 11),
                            MoTa = $"{Marker} Nhân viên xác nhận phiếu #{booking.MaPhieu}."
                        });
                }

                var paidInvoices = await db.HoaDons.Include(x => x.PhieuDatSan)
                    .Where(x => x.PhieuDatSan != null && x.PhieuDatSan.GhiChu != null &&
                                x.PhieuDatSan.GhiChu.StartsWith(Marker) && x.TrangThai)
                    .ToListAsync();
                var paymentTypeLookup = await db.LoaiThanhToans.ToDictionaryAsync(x => x.TenLoaiTT, x => x.MaLoaiTT);
                foreach (var invoice in paidInvoices)
                {
                    var method = invoice.PhuongThucThanhToan;
                    db.LichSus.Add(new LichSu
                    {
                        MaNguoiDung = invoice.PhieuDatSan!.MaNguoiDungDat ?? staffLogins[0],
                        MaLoaiTT = method != null && paymentTypeLookup.TryGetValue(method, out var typeId) ? typeId : null,
                        MaSan = invoice.PhieuDatSan.MaSan,
                        MaPhieu = invoice.MaPhieu,
                        MaHoaDon = invoice.MaHoaDon,
                        HanhDong = "Thanh toán hóa đơn",
                        ThoiGian = invoice.NgayLap,
                        MoTa = $"{Marker} Ghi nhận thanh toán hóa đơn #{invoice.MaHoaDon}."
                    });
                }

                await db.SaveChangesAsync();
            }
        }
    }
}
