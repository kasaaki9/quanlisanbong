using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Models;
using QuanLySanBong.Services;
using QuanLySanBong.ViewModels;

namespace QuanLySanBong.Controllers;

[Authorize]
public class ChamCongController : Controller
{
    private static readonly TimeSpan EarliestClockIn = TimeSpan.FromHours(2);
    private static readonly TimeZoneInfo VietnamTimeZone = FindVietnamTimeZone();
    private readonly AppDbContext _db;

    public ChamCongController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(DateTime? tuNgay, DateTime? denNgay)
    {
        if (!IsManager() && !IsStaff()) return Forbid();

        var today = VietnamNow().Date;
        var from = (tuNgay ?? today.AddDays(-7)).Date;
        var to = (denNgay ?? today.AddDays(14)).Date;
        if (to < from || (to - from).TotalDays > 90)
        {
            TempData["AdminError"] = "Khoảng ngày xem tối đa là 90 ngày.";
            from = today.AddDays(-7);
            to = today.AddDays(14);
        }

        var isStaff = !IsManager();
        IQueryable<LichLam> scheduleQuery = _db.LichLams.AsNoTracking()
            .Include(x => x.NhanVien)
            .Include(x => x.CaLamViec)
            .Include(x => x.ChamCong).ThenInclude(x => x!.NguoiDiemDanh)
            .Where(x => x.NgayLam >= from && x.NgayLam < to.AddDays(1));

        if (isStaff)
        {
            var employee = await GetCurrentEmployeeAsync();
            if (employee == null || !employee.TrangThai) return Forbid();
            scheduleQuery = scheduleQuery.Where(x => x.MaNhanVien == employee.MaNhanVien);
        }

        var schedules = await scheduleQuery
            .OrderByDescending(x => x.NgayLam)
            .ThenBy(x => x.CaLamViec == null ? TimeSpan.Zero : x.CaLamViec.ThoiGianBatDau)
            .ToListAsync();

        var model = new ChamCongPageViewModel
        {
            IsStaff = isStaff,
            FromDate = from,
            ToDate = to,
            Rows = schedules.Select(BuildRow).ToList()
        };

        if (isStaff)
        {
            await SetStaffSidebarAsync();
            ViewBag.ActiveModule = "cham-cong";
            ViewData["Title"] = "Chấm công của tôi";
            return View("NhanVien", model);
        }

        await SetAdminSidebarAsync();
        ViewBag.ActiveModule = "cham-cong";
        ViewData["Title"] = "Chấm công nhân viên";
        return View("Admin", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VaoCa(int id)
    {
        if (!IsStaff()) return Forbid();
        var (account, employee) = await GetCurrentStaffContextAsync();
        if (account == null || employee == null || !account.TrangThai || !employee.TrangThai) return Forbid();

        var schedule = await _db.LichLams
            .Include(x => x.CaLamViec)
            .Include(x => x.ChamCong)
            .FirstOrDefaultAsync(x => x.MaLich == id && x.MaNhanVien == employee.MaNhanVien);
        if (schedule == null || !schedule.TrangThai || schedule.CaLamViec == null)
            return AttendanceError("Không tìm thấy ca làm đang hoạt động.");

        var attendance = schedule.ChamCong;
        if (attendance?.DiemDanhVang == true)
            return AttendanceError("Quản lý đã điểm danh ca này là vắng. Hãy liên hệ quản lý để điều chỉnh nếu thông tin chưa đúng.");
        if (attendance?.GioVao != null)
            return AttendanceError("Ca này đã được chấm giờ vào rồi.");

        var row = BuildRow(schedule);
        var now = DateTimeOffset.UtcNow;
        if (now < row.ExpectedStartAt.Subtract(EarliestClockIn))
            return AttendanceError("Chưa đến giờ được chấm vào ca. Bạn có thể chấm sớm tối đa 2 tiếng.");
        if (now >= row.ExpectedEndAt)
            return AttendanceError("Ca đã kết thúc; không thể chấm giờ vào. Hãy nhờ quản lý ghi nhận điều chỉnh nếu cần.");

        var hasAnotherOpenShift = await _db.ChamCongs.AnyAsync(x =>
            x.LichLam != null && x.LichLam.MaNhanVien == employee.MaNhanVien && x.LichLam.TrangThai &&
            x.MaLich != id && x.GioVao != null && x.GioRa == null);
        if (hasAnotherOpenShift)
            return AttendanceError("Bạn còn ca khác chưa chấm giờ ra. Hãy báo quản lý kiểm tra trước khi vào ca mới.");

        if (attendance == null)
        {
            attendance = CreateAttendance(schedule);
            schedule.ChamCong = attendance;
            _db.ChamCongs.Add(attendance);
        }
        attendance.GioVao = now;
        attendance.NgayTao = attendance.NgayTao == default ? now : attendance.NgayTao;
        _db.LichSus.Add(ActivityLogService.Create(account.MaNguoiDung, "Chấm công vào ca",
            $"Nhân viên {employee.HoTen} chấm vào ca #{schedule.MaLich} lúc {VietnamNow():dd/MM/yyyy HH:mm} (giờ Việt Nam)."));

        try
        {
            await _db.SaveChangesAsync();
            TempData["AttendanceSuccess"] = "Đã ghi nhận giờ vào ca.";
        }
        catch (DbUpdateException)
        {
            TempData["AttendanceError"] = "Ca này vừa được cập nhật ở nơi khác. Tải lại trang để xem giờ chấm công mới nhất.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DiemDanh(DiemDanhViewModel model)
    {
        if (!IsManager()) return Forbid();
        if (!ModelState.IsValid)
            return AttendanceError("Thông tin điểm danh không hợp lệ.", admin: true);

        var schedule = await _db.LichLams
            .Include(x => x.CaLamViec)
            .Include(x => x.ChamCong)
            .Include(x => x.NhanVien)
            .FirstOrDefaultAsync(x => x.MaLich == model.ScheduleId);
        if (schedule == null || !schedule.TrangThai || schedule.CaLamViec == null)
            return AttendanceError("Không tìm thấy lịch làm đang hoạt động.", admin: true);

        var attendance = schedule.ChamCong;
        if (attendance?.GioVao != null || attendance?.GioRa != null)
            return AttendanceError("Ca này đã có giờ vào/ra. Dùng chức năng Sửa giờ nếu cần điều chỉnh.", admin: true);

        var row = BuildRow(schedule);
        var now = DateTimeOffset.UtcNow;
        if (now < row.ExpectedStartAt)
            return AttendanceError("Chưa đến giờ điểm danh ca này.", admin: true);

        DateTimeOffset? clockIn = null;
        if (model.Result == "present")
        {
            clockIn = row.ExpectedStartAt;
        }
        else if (model.Result == "late")
        {
            if (model.LateMinutes <= 0)
                return AttendanceError("Nhập số phút đi trễ lớn hơn 0.", admin: true);

            var lateArrival = row.ExpectedStartAt.AddMinutes(model.LateMinutes);
            if (lateArrival > now || lateArrival >= row.ExpectedEndAt)
                return AttendanceError("Số phút đi trễ không hợp lệ với giờ hiện tại hoặc đã vượt giờ kết thúc ca.", admin: true);
            clockIn = lateArrival;
        }
        else if (model.Result != "absent")
        {
            return AttendanceError("Hãy chọn có mặt, đi trễ hoặc vắng mặt.", admin: true);
        }

        if (clockIn.HasValue)
        {
            var hasAnotherOpenShift = await _db.ChamCongs.AnyAsync(x =>
                x.MaLich != schedule.MaLich && x.LichLam != null &&
                x.LichLam.MaNhanVien == schedule.MaNhanVien && x.LichLam.TrangThai &&
                x.GioVao != null && x.GioRa == null);
            if (hasAnotherOpenShift)
                return AttendanceError("Nhân viên còn ca khác chưa chấm giờ ra. Hãy xử lý ca đó trước khi điểm danh có mặt ca mới.", admin: true);
        }

        attendance ??= CreateAttendance(schedule);
        attendance.GioVao = clockIn;
        attendance.DiemDanhVang = model.Result == "absent";
        attendance.MaNguoiDiemDanh = CurrentAccountId();
        attendance.DiemDanhLuc = now;
        attendance.GhiChuDiemDanh = Limit(model.Note?.Trim(), 500);
        if (attendance.DiemDanhVang)
        {
            ClearOvertime(attendance);
        }
        if (schedule.ChamCong == null)
            _db.ChamCongs.Add(attendance);

        var resultText = model.Result switch
        {
            "present" => "có mặt đúng giờ",
            "late" => $"đi trễ {model.LateMinutes} phút",
            _ => "vắng mặt"
        };
        var noteText = string.IsNullOrWhiteSpace(model.Note) ? "" : $" Ghi chú: {model.Note.Trim()}";
        var actorId = CurrentAccountId();
        _db.LichSus.Add(ActivityLogService.Create(actorId, "Điểm danh nhân viên",
            $"Quản lý điểm danh {schedule.NhanVien?.HoTen ?? "nhân viên"} {resultText} cho lịch #{schedule.MaLich}.{noteText}"));

        try
        {
            await _db.SaveChangesAsync();
            TempData["AdminSuccess"] = model.Result switch
            {
                "present" => "Đã điểm danh có mặt đúng giờ. Trạng thái ca chuyển sang đang làm.",
                "late" => $"Đã ghi nhận đi trễ {model.LateMinutes} phút. Trạng thái ca chuyển sang đang làm.",
                _ => "Đã ghi nhận nhân viên vắng mặt."
            };
        }
        catch (DbUpdateException)
        {
            TempData["AdminError"] = "Điểm danh chưa lưu được vì lịch vừa được cập nhật. Tải lại trang và thử lại.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TanCa(int id, string? lyDoTangCa)
    {
        if (!IsStaff()) return Forbid();
        var (account, employee) = await GetCurrentStaffContextAsync();
        if (account == null || employee == null || !account.TrangThai || !employee.TrangThai) return Forbid();

        var schedule = await _db.LichLams
            .Include(x => x.CaLamViec)
            .Include(x => x.ChamCong)
            .FirstOrDefaultAsync(x => x.MaLich == id && x.MaNhanVien == employee.MaNhanVien);
        if (schedule?.ChamCong?.GioVao == null)
            return AttendanceError("Bạn cần chấm giờ vào trước khi tan ca.");
        if (schedule.ChamCong.GioRa != null)
            return AttendanceError("Ca này đã có giờ tan ca.");

        var now = DateTimeOffset.UtcNow;
        if (now < schedule.ChamCong.GioVao.Value)
            return AttendanceError("Giờ tan ca không thể trước giờ vào ca.");

        var row = BuildRow(schedule);
        var overtimeMinutes = Math.Max(0, (int)Math.Ceiling((now - row.ExpectedEndAt).TotalMinutes));
        schedule.ChamCong.GioRa = now;
        schedule.ChamCong.PhutTangCaYeuCau = overtimeMinutes;
        schedule.ChamCong.PhutTangCaDuyet = null;
        schedule.ChamCong.TrangThaiTangCa = overtimeMinutes > 0 ? ChamCong.OvertimePending : ChamCong.OvertimeNone;
        schedule.ChamCong.LyDoTangCa = overtimeMinutes > 0
            ? Limit(lyDoTangCa?.Trim(), 500) ?? "Chưa ghi lý do; chờ quản lý kiểm tra."
            : null;
        schedule.ChamCong.GhiChuQuanLy = null;
        schedule.ChamCong.MaNguoiDuyetTangCa = null;
        schedule.ChamCong.DuyetTangCaLuc = null;

        var message = overtimeMinutes > 0
            ? $"Nhân viên {employee.HoTen} chấm tan ca lúc {VietnamNow():dd/MM/yyyy HH:mm}; phát sinh {overtimeMinutes} phút tăng ca chờ duyệt."
            : $"Nhân viên {employee.HoTen} chấm tan ca lúc {VietnamNow():dd/MM/yyyy HH:mm}.";
        _db.LichSus.Add(ActivityLogService.Create(account.MaNguoiDung, "Chấm công tan ca", message));
        await _db.SaveChangesAsync();
        TempData["AttendanceSuccess"] = overtimeMinutes > 0
            ? $"Đã ghi nhận giờ tan ca. {overtimeMinutes} phút tăng ca đang chờ quản lý duyệt."
            : "Đã ghi nhận giờ tan ca.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DuyetTangCa(DuyetTangCaViewModel model)
    {
        if (!IsManager()) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["AdminError"] = "Số phút tăng ca duyệt không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var attendance = await _db.ChamCongs
            .Include(x => x.LichLam).ThenInclude(x => x!.NhanVien).ThenInclude(x => x!.NguoiDung)
            .FirstOrDefaultAsync(x => x.MaChamCong == model.AttendanceId);
        if (attendance?.GioRa == null || attendance.TrangThaiTangCa != ChamCong.OvertimePending)
        {
            TempData["AdminError"] = "Yêu cầu này không còn ở trạng thái chờ duyệt.";
            return RedirectToAction(nameof(Index));
        }
        if (model.ApprovedMinutes > attendance.PhutTangCaYeuCau)
        {
            TempData["AdminError"] = "Số phút duyệt không được vượt quá thời gian nhân viên đã chấm.";
            return RedirectToAction(nameof(Index));
        }

        var actorId = CurrentAccountId();
        attendance.TrangThaiTangCa = ChamCong.OvertimeApproved;
        attendance.PhutTangCaDuyet = model.ApprovedMinutes;
        attendance.MaNguoiDuyetTangCa = actorId;
        attendance.DuyetTangCaLuc = DateTimeOffset.UtcNow;
        attendance.GhiChuQuanLy = $"Đã duyệt {model.ApprovedMinutes} phút trên {attendance.PhutTangCaYeuCau} phút yêu cầu.";
        AddOvertimeNotification(attendance, $"Quản lý đã duyệt {model.ApprovedMinutes} phút tăng ca cho ca ngày {attendance.NgayLamDuKien:dd/MM/yyyy}.");
        _db.LichSus.Add(ActivityLogService.Create(actorId, "Duyệt tăng ca",
            $"Duyệt {model.ApprovedMinutes}/{attendance.PhutTangCaYeuCau} phút tăng ca cho lịch #{attendance.MaLich}."));
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = "Đã duyệt tăng ca và báo cho nhân viên.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TuChoiTangCa(TuChoiTangCaViewModel model)
    {
        if (!IsManager()) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["AdminError"] = "Vui lòng ghi lý do từ chối tăng ca (ít nhất 5 ký tự).";
            return RedirectToAction(nameof(Index));
        }

        var attendance = await _db.ChamCongs
            .Include(x => x.LichLam).ThenInclude(x => x!.NhanVien).ThenInclude(x => x!.NguoiDung)
            .FirstOrDefaultAsync(x => x.MaChamCong == model.AttendanceId);
        if (attendance?.GioRa == null || attendance.TrangThaiTangCa != ChamCong.OvertimePending)
        {
            TempData["AdminError"] = "Yêu cầu này không còn ở trạng thái chờ duyệt.";
            return RedirectToAction(nameof(Index));
        }

        var actorId = CurrentAccountId();
        var reason = model.Reason.Trim();
        attendance.TrangThaiTangCa = ChamCong.OvertimeRejected;
        attendance.PhutTangCaDuyet = 0;
        attendance.MaNguoiDuyetTangCa = actorId;
        attendance.DuyetTangCaLuc = DateTimeOffset.UtcNow;
        attendance.GhiChuQuanLy = Limit(reason, 500);
        AddOvertimeNotification(attendance, $"Yêu cầu tăng ca ngày {attendance.NgayLamDuKien:dd/MM/yyyy} chưa được duyệt. Lý do: {reason}");
        _db.LichSus.Add(ActivityLogService.Create(actorId, "Từ chối tăng ca",
            $"Từ chối yêu cầu tăng ca của lịch #{attendance.MaLich}. Lý do: {reason}"));
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = "Đã từ chối yêu cầu và báo cho nhân viên.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GhiNhanThuCong(ChamCongManualViewModel model)
    {
        if (!IsManager()) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["AdminError"] = "Vui lòng nhập lý do điều chỉnh chấm công (ít nhất 5 ký tự).";
            return RedirectToAction(nameof(Index));
        }

        var schedule = await _db.LichLams.Include(x => x.CaLamViec).Include(x => x.ChamCong)
            .Include(x => x.NhanVien).FirstOrDefaultAsync(x => x.MaLich == model.ScheduleId);
        if (schedule == null || schedule.CaLamViec == null || !schedule.TrangThai)
            return AttendanceError("Không thể chỉnh công cho ca không tồn tại hoặc đã hủy.", admin: true);
        if (!TryParseVietnamClock(model.ClockInLocal, out var clockIn) ||
            !TryParseVietnamClock(model.ClockOutLocal, out var clockOut))
            return AttendanceError("Ngày giờ điều chỉnh không hợp lệ.", admin: true);
        if (clockOut.HasValue && !clockIn.HasValue)
            return AttendanceError("Không thể nhập giờ ra nếu chưa có giờ vào.", admin: true);
        if (clockIn > DateTimeOffset.UtcNow.AddMinutes(2) || clockOut > DateTimeOffset.UtcNow.AddMinutes(2))
            return AttendanceError("Không thể ghi nhận thời gian trong tương lai.", admin: true);
        if (clockIn.HasValue && clockOut.HasValue && clockOut.Value < clockIn.Value)
            return AttendanceError("Giờ ra phải sau giờ vào.", admin: true);
        if (clockIn.HasValue && clockOut.HasValue && (clockOut.Value - clockIn.Value).TotalHours > 24)
            return AttendanceError("Một bản ghi chấm công không thể dài hơn 24 giờ; hãy kiểm tra lại thời gian.", admin: true);

        var attendance = schedule.ChamCong ?? CreateAttendance(schedule);
        var oldIn = attendance.GioVao?.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm") ?? "chưa có";
        var oldOut = attendance.GioRa?.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm") ?? "chưa có";
        attendance.GioVao = clockIn;
        attendance.GioRa = clockOut;
        if (clockIn.HasValue) attendance.DiemDanhVang = false;
        attendance.MaNguoiChinhSua = CurrentAccountId();
        attendance.GhiChuChinhSua = model.Reason.Trim();
        attendance.ChinhSuaLuc = DateTimeOffset.UtcNow;

        RecalculateOvertime(attendance);
        if (schedule.ChamCong == null) _db.ChamCongs.Add(attendance);

        var newIn = clockIn?.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm") ?? "chưa có";
        var newOut = clockOut?.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm") ?? "chưa có";
        _db.LichSus.Add(ActivityLogService.Create(CurrentAccountId(), "Điều chỉnh chấm công",
            $"Điều chỉnh ca #{schedule.MaLich} của {schedule.NhanVien?.HoTen ?? "nhân viên"}: {oldIn}/{oldOut} thành {newIn}/{newOut}. Lý do: {model.Reason.Trim()}"));
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = "Đã lưu điều chỉnh. Nếu có tăng ca, yêu cầu được đưa về trạng thái chờ duyệt lại.";
        return RedirectToAction(nameof(Index));
    }

    private IActionResult AttendanceError(string message, bool admin = false)
    {
        TempData[admin ? "AdminError" : "AttendanceError"] = message;
        return RedirectToAction(nameof(Index));
    }

    private ChamCongRowViewModel BuildRow(LichLam schedule)
    {
        var attendance = schedule.ChamCong;
        var date = attendance?.NgayLamDuKien ?? schedule.NgayLam;
        var start = attendance?.GioBatDauDuKien ?? schedule.CaLamViec?.ThoiGianBatDau ?? TimeSpan.Zero;
        var end = attendance?.GioKetThucDuKien ?? schedule.CaLamViec?.ThoiGianKetThuc ?? TimeSpan.Zero;
        var startAt = VietnamScheduleTime(date, start);
        var endAt = VietnamScheduleTime(date, end);
        if (end <= start) endAt = endAt.AddDays(1);

        var now = DateTimeOffset.UtcNow;
        var late = attendance?.GioVao is { } inAt && inAt > startAt
            ? (int)Math.Ceiling((inAt - startAt).TotalMinutes)
            : 0;
        var (code, label) = GetAttendanceStatus(schedule.TrangThai, attendance, startAt, endAt, now, late);

        return new ChamCongRowViewModel
        {
            ScheduleId = schedule.MaLich,
            AttendanceId = attendance?.MaChamCong,
            EmployeeName = schedule.NhanVien?.HoTen ?? "Nhân viên",
            ShiftName = schedule.CaLamViec?.TenCa ?? "Ca làm",
            ShiftDate = date,
            ExpectedStart = start,
            ExpectedEnd = end,
            ExpectedStartAt = startAt,
            ExpectedEndAt = endAt,
            ClockIn = attendance?.GioVao,
            ClockOut = attendance?.GioRa,
            MinutesLate = late,
            OvertimeRequested = attendance?.PhutTangCaYeuCau ?? 0,
            OvertimeApproved = attendance?.PhutTangCaDuyet,
            OvertimeStatus = attendance?.TrangThaiTangCa ?? ChamCong.OvertimeNone,
            OvertimeReason = attendance?.LyDoTangCa,
            ManagerNote = attendance?.GhiChuQuanLy,
            StatusCode = code,
            StatusLabel = label,
            ScheduleActive = schedule.TrangThai,
            MarkedAbsent = attendance?.DiemDanhVang == true,
            CanManagerRollCall = schedule.TrangThai && attendance?.GioVao == null && now >= startAt,
            RollCallNote = attendance?.GhiChuDiemDanh,
            RollCallBy = attendance?.NguoiDiemDanh?.HoTen,
            CanClockIn = schedule.TrangThai && attendance?.DiemDanhVang != true && attendance?.GioVao == null && now >= startAt.Subtract(EarliestClockIn) && now < endAt,
            CanClockOut = attendance?.GioVao != null && attendance.GioRa == null,
            CorrectionNote = attendance?.GhiChuChinhSua
        };
    }

    private static (string Code, string Label) GetAttendanceStatus(bool active, ChamCong? attendance,
        DateTimeOffset start, DateTimeOffset end, DateTimeOffset now, int late)
    {
        if (!active) return ("Cancelled", "Ca đã hủy");
        if (attendance?.DiemDanhVang == true) return ("Absent", "Vắng mặt · đã điểm danh");
        if (attendance?.GioVao == null)
        {
            if (now < start) return ("Upcoming", "Sắp đến ca");
            if (now < end) return ("NotClockedIn", "Chờ điểm danh");
            return ("Absent", "Vắng · chưa chấm công");
        }
        if (attendance.GioRa == null)
        {
            if (now > end) return ("MissingCheckout", "Quá giờ · chưa chấm ra");
            return late > 0 ? ("Working", $"Đang làm · trễ {late} phút") : ("Working", "Đang trong ca");
        }
        if (attendance.GioRa < end) return ("LeftEarly", "Đã tan ca sớm");
        return ("Complete", late > 0 ? $"Hoàn thành · trễ {late} phút" : "Hoàn thành");
    }

    private static ChamCong CreateAttendance(LichLam schedule)
    {
        if (schedule.CaLamViec == null) throw new InvalidOperationException("Lịch làm chưa được gắn ca làm việc.");
        return new ChamCong
        {
            MaLich = schedule.MaLich,
            NgayLamDuKien = schedule.NgayLam.Date,
            GioBatDauDuKien = schedule.CaLamViec.ThoiGianBatDau,
            GioKetThucDuKien = schedule.CaLamViec.ThoiGianKetThuc,
            NgayTao = DateTimeOffset.UtcNow
        };
    }

    private static void RecalculateOvertime(ChamCong attendance)
    {
        if (attendance.GioRa == null)
        {
            ClearOvertime(attendance);
            return;
        }

        var expectedEnd = VietnamScheduleTime(attendance.NgayLamDuKien, attendance.GioKetThucDuKien);
        if (attendance.GioKetThucDuKien <= attendance.GioBatDauDuKien) expectedEnd = expectedEnd.AddDays(1);
        var requested = Math.Max(0, (int)Math.Ceiling((attendance.GioRa.Value - expectedEnd).TotalMinutes));
        attendance.PhutTangCaYeuCau = requested;
        attendance.PhutTangCaDuyet = null;
        attendance.MaNguoiDuyetTangCa = null;
        attendance.DuyetTangCaLuc = null;
        attendance.GhiChuQuanLy = null;
        attendance.TrangThaiTangCa = requested > 0 ? ChamCong.OvertimePending : ChamCong.OvertimeNone;
        if (requested == 0) attendance.LyDoTangCa = null;
        else if (string.IsNullOrWhiteSpace(attendance.LyDoTangCa)) attendance.LyDoTangCa = "Giờ công được quản lý điều chỉnh; vui lòng kiểm tra ghi chú điều chỉnh.";
    }

    private static void ClearOvertime(ChamCong attendance)
    {
        attendance.PhutTangCaYeuCau = 0;
        attendance.PhutTangCaDuyet = null;
        attendance.TrangThaiTangCa = ChamCong.OvertimeNone;
        attendance.LyDoTangCa = null;
        attendance.GhiChuQuanLy = null;
        attendance.MaNguoiDuyetTangCa = null;
        attendance.DuyetTangCaLuc = null;
    }

    private void AddOvertimeNotification(ChamCong attendance, string message)
    {
        var account = attendance.LichLam?.NhanVien?.NguoiDung;
        if (account is { TrangThai: true })
            _db.ThongBaos.Add(new ThongBao { MaNguoiDung = account.MaNguoiDung, NoiDung = Limit(message, 500)!, NgayGui = DateTime.Now });
    }

    private async Task<(NguoiDung? Account, NhanVien? Employee)> GetCurrentStaffContextAsync()
    {
        var accountId = CurrentAccountId();
        if (accountId <= 0) return (null, null);
        var account = await _db.NguoiDungs.FirstOrDefaultAsync(x => x.MaNguoiDung == accountId);
        if (account == null || !account.TrangThai) return (null, null);
        var employee = await EmployeeAccountLinkService.FindForAccountAsync(_db, account, tracking: true);
        return (account, employee);
    }

    private async Task<NhanVien?> GetCurrentEmployeeAsync()
    {
        var accountId = CurrentAccountId();
        var account = await _db.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(x => x.MaNguoiDung == accountId && x.TrangThai);
        return account == null ? null : await EmployeeAccountLinkService.FindForAccountAsync(_db, account);
    }

    private async Task SetStaffSidebarAsync()
    {
        ViewBag.FieldCount = await _db.SanBongs.CountAsync();
        ViewBag.PriceCount = await _db.BangGias.CountAsync();
        ViewBag.CustomerCount = await _db.KhachHangs.CountAsync();
        ViewBag.BookingCount = await _db.PhieuDatSans.CountAsync();
        ViewBag.PendingCount = await _db.PhieuDatSans.CountAsync(x => x.TrangThai == "Chờ xác nhận");
        ViewBag.ServiceCount = await _db.DichVus.CountAsync();
        ViewBag.InvoiceCount = await _db.HoaDons.CountAsync();
        ViewBag.InvoiceDetailCount = await _db.ChiTietHoaDons.CountAsync();
        ViewBag.ScheduleCount = await _db.LichLams.CountAsync();
        ViewBag.ReviewCount = await _db.DanhGias.CountAsync();
        ViewBag.NotificationCount = await _db.ThongBaos.CountAsync(x => x.MaNguoiDung == CurrentAccountId());
        ViewBag.SupportCount = await _db.HoTros.CountAsync();
    }

    private async Task SetAdminSidebarAsync()
    {
        ViewBag.FieldTypeCount = await _db.LoaiSans.CountAsync();
        ViewBag.FieldCount = await _db.SanBongs.CountAsync();
        ViewBag.PriceCount = await _db.BangGias.CountAsync();
        ViewBag.CustomerCount = await _db.KhachHangs.CountAsync();
        ViewBag.BookingCount = await _db.PhieuDatSans.CountAsync();
        ViewBag.PendingCount = await _db.PhieuDatSans.CountAsync(x => x.TrangThai == "Chờ xác nhận");
        ViewBag.ServiceCount = await _db.DichVus.CountAsync();
        ViewBag.InvoiceCount = await _db.HoaDons.CountAsync();
        ViewBag.InvoiceDetailCount = await _db.ChiTietHoaDons.CountAsync();
        ViewBag.PaymentTypeCount = await _db.LoaiThanhToans.CountAsync();
        ViewBag.EmployeeCount = await _db.NhanViens.CountAsync();
        ViewBag.ShiftCount = await _db.CaLamViecs.CountAsync();
        ViewBag.ScheduleCount = await _db.LichLams.CountAsync();
        ViewBag.ReviewCount = await _db.DanhGias.CountAsync();
        ViewBag.NotificationCount = await _db.ThongBaos.CountAsync();
        ViewBag.SupportCount = await _db.HoTros.CountAsync();
        ViewBag.UserCount = await _db.NguoiDungs.CountAsync();
        ViewBag.RoleCount = await _db.VaiTros.CountAsync();
        ViewBag.LogCount = await _db.LichSus.CountAsync();
    }

    private bool IsStaff() =>
        User.IsInRole("Nhân viên") || User.IsInRole("Nhân viên thu ngân");

    private bool IsManager() =>
        User.IsInRole("Admin") || User.IsInRole("Super Admin") ||
        User.IsInRole("Quản trị viên") || User.IsInRole("Quản lý sân");

    private int CurrentAccountId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    private static DateTimeOffset VietnamNow() => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, VietnamTimeZone);

    private static DateTimeOffset VietnamScheduleTime(DateTime date, TimeSpan time)
    {
        var local = DateTime.SpecifyKind(date.Date.Add(time), DateTimeKind.Unspecified);
        var offset = VietnamTimeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    private static TimeZoneInfo FindVietnamTimeZone()
    {
        foreach (var id in new[] { "SE Asia Standard Time", "Asia/Ho_Chi_Minh" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.CreateCustomTimeZone("Vietnam Standard Time", TimeSpan.FromHours(7), "Vietnam Standard Time", "Vietnam Standard Time");
    }

    private static bool TryParseVietnamClock(string? value, out DateTimeOffset? utcValue)
    {
        utcValue = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!DateTime.TryParseExact(value, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var local))
            return false;
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        utcValue = new DateTimeOffset(local, VietnamTimeZone.GetUtcOffset(local)).ToUniversalTime();
        return true;
    }

    private static string? Limit(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Length <= maxLength ? value : value[..maxLength];
}
