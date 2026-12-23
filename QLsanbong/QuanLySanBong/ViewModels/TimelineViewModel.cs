namespace QuanLySanBong.ViewModels;

public class TimelinePageViewModel
{
    public DateTime NgayChon { get; set; }
    public DateTime NgayToiThieu { get; set; }
    public DateTime NgayToiDa { get; set; }
    public int? SoNguoi { get; set; }
    public string? DiaDiem { get; set; }
    public List<string> DiaDiemOptions { get; set; } = new();
    public int ThoiLuongMacDinh { get; set; } = 60;
    public bool IsAdminView { get; set; }
    public bool IsStaff { get; set; }
    public bool CanStaffOperate { get; set; }

    public List<TimeSpan> TimeSlots { get; set; } = new();
    public List<TimelineCourtRowViewModel> Courts { get; set; } = new();

    public int TotalActiveCourts { get; set; }
    public int TotalBookingsInDay { get; set; }
    public int PendingBookingsInDay { get; set; }
    public int AvailableSlotCount { get; set; }
    public int OccupancyPercent { get; set; }
}

public class TimelineCourtRowViewModel
{
    public int MaSan { get; set; }
    public string TenSan { get; set; } = string.Empty;
    public string TenLoaiSan { get; set; } = string.Empty;
    public int SoNguoi { get; set; }
    public string DiaChi { get; set; } = string.Empty;
    public decimal? GiaTu { get; set; }
    public List<TimelineCellViewModel> Cells { get; set; } = new();
}

public class TimelineCellViewModel
{
    public TimeSpan BatDau { get; set; }
    public TimeSpan KetThuc { get; set; }
    /// <summary>
    /// available | pending | confirmed | completed | past | too-soon | closed
    /// </summary>
    public string State { get; set; } = "closed";
    public int ColSpan { get; set; } = 1;
    public bool HiddenBySpan { get; set; }

    // Available slot pricing
    public decimal? GiaGio { get; set; }
    public List<TimelineDurationOption> DurationOptions { get; set; } = new();

    // Booking info (when State is pending / confirmed / completed)
    public int? MaPhieu { get; set; }
    public string? TenKhachHang { get; set; }
    public string? SoDienThoaiKhach { get; set; }
    public TimeSpan? BookingStart { get; set; }
    public TimeSpan? BookingEnd { get; set; }
    public decimal? TongTienSan { get; set; }
    public string? TrangThaiPhieu { get; set; }
    public string? GhiChu { get; set; }
    public bool DaThanhToan { get; set; }
}

public class TimelineDurationOption
{
    public int Phut { get; set; }
    public string GioKetThuc { get; set; } = string.Empty;
    public decimal TongTien { get; set; }
    public bool KhaDung { get; set; }
}
