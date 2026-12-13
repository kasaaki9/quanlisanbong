using System.ComponentModel.DataAnnotations;

namespace QuanLySanBong.ViewModels;

public class ChamCongPageViewModel
{
    public bool IsStaff { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public List<ChamCongRowViewModel> Rows { get; set; } = new();
    public int WaitingOvertimeCount => Rows.Count(row => row.OvertimeStatus == "Pending");
    public int WorkingCount => Rows.Count(row => row.StatusCode is "Working" or "MissingCheckout");
    public int AbsentCount => Rows.Count(row => row.StatusCode == "Absent");
}

public class ChamCongRowViewModel
{
    public int ScheduleId { get; set; }
    public int? AttendanceId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string ShiftName { get; set; } = string.Empty;
    public DateTime ShiftDate { get; set; }
    public TimeSpan ExpectedStart { get; set; }
    public TimeSpan ExpectedEnd { get; set; }
    public DateTimeOffset ExpectedStartAt { get; set; }
    public DateTimeOffset ExpectedEndAt { get; set; }
    public DateTimeOffset? ClockIn { get; set; }
    public DateTimeOffset? ClockOut { get; set; }
    public int MinutesLate { get; set; }
    public int OvertimeRequested { get; set; }
    public int? OvertimeApproved { get; set; }
    public string OvertimeStatus { get; set; } = "None";
    public string? OvertimeReason { get; set; }
    public string? ManagerNote { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public bool ScheduleActive { get; set; }
    public bool MarkedAbsent { get; set; }
    public bool CanManagerRollCall { get; set; }
    public string? RollCallNote { get; set; }
    public string? RollCallBy { get; set; }
    public bool CanClockIn { get; set; }
    public bool CanClockOut { get; set; }
    public string? CorrectionNote { get; set; }
    public string? ClockInLocal => ClockIn?.ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-ddTHH:mm");
    public string? ClockOutLocal => ClockOut?.ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-ddTHH:mm");
}

public class DiemDanhViewModel
{
    [Range(1, int.MaxValue)] public int ScheduleId { get; set; }
    [Required, RegularExpression("^(present|late|absent)$")] public string Result { get; set; } = "present";
    [Range(0, 720)] public int LateMinutes { get; set; }
    [StringLength(500)] public string? Note { get; set; }
}

public class ChamCongManualViewModel
{
    [Range(1, int.MaxValue)] public int ScheduleId { get; set; }
    public string? ClockInLocal { get; set; }
    public string? ClockOutLocal { get; set; }
    [Required, StringLength(500, MinimumLength = 5)]
    public string Reason { get; set; } = string.Empty;
}

public class DuyetTangCaViewModel
{
    [Range(1, int.MaxValue)] public int AttendanceId { get; set; }
    [Range(0, int.MaxValue)] public int ApprovedMinutes { get; set; }
}

public class TuChoiTangCaViewModel
{
    [Range(1, int.MaxValue)] public int AttendanceId { get; set; }
    [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = string.Empty;
}
