using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace QuanLySanBong.ViewModels;

public class CapKeoIndexViewModel
{
    public int? SoNguoi { get; set; }
    public string? TrinhDo { get; set; }
    public string Tab { get; set; } = "open"; // open | matched | mine
    public string? TuKhoa { get; set; }

    public int OpenCount { get; set; }
    public int TodayCount { get; set; }
    public int MatchedCount { get; set; }
    public int? CurrentUserId { get; set; }
    public string? DefaultHostName { get; set; }
    public string? DefaultHostPhone { get; set; }

    public List<KeoDauCardViewModel> Keos { get; set; } = new();
    public List<SelectListItem> SanOptions { get; set; } = new();
    public List<MyBookingOptionViewModel> MyUpcomingBookings { get; set; } = new();
}

public class KeoDauCardViewModel
{
    public int MaKeo { get; set; }
    public int MaNguoiDang { get; set; }
    public int? MaNguoiNhan { get; set; }
    public int? MaPhieuDatSan { get; set; }
    public int MaSan { get; set; }
    public string TenSan { get; set; } = string.Empty;
    public string DiaChiSan { get; set; } = string.Empty;
    public int SoNguoi { get; set; }
    public DateTime NgayThiDau { get; set; }
    public TimeSpan GioBatDau { get; set; }
    public TimeSpan GioKetThuc { get; set; }
    public string TenDoiChu { get; set; } = string.Empty;
    public string TenNguoiDang { get; set; } = string.Empty;
    public string SoDienThoaiLienHe { get; set; } = string.Empty;
    public string TrinhDo { get; set; } = string.Empty;
    public string TiLeChiaTien { get; set; } = string.Empty;
    public string? MoTa { get; set; }
    public string TrangThai { get; set; } = string.Empty;
    public string? TenDoiKhach { get; set; }
    public string? SoDienThoaiKhach { get; set; }
    public string? GhiChuNhanKeo { get; set; }
    public DateTime NgayTao { get; set; }
    public bool DaQuaGio { get; set; }
}

public class MyBookingOptionViewModel
{
    public int MaPhieu { get; set; }
    public int MaSan { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Ngay { get; set; } = string.Empty;
    public string GioBatDau { get; set; } = string.Empty;
    public string GioKetThuc { get; set; } = string.Empty;
}

public class TaoKeoDauRequest
{
    public int? MaPhieuDatSan { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn sân.")]
    public int MaSan { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn ngày thi đấu.")]
    public DateTime NgayThiDau { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn giờ bắt đầu.")]
    public TimeSpan GioBatDau { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn giờ kết thúc.")]
    public TimeSpan GioKetThuc { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập tên đội của bạn."), StringLength(100)]
    public string TenDoiChu { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại liên hệ."), StringLength(20)]
    public string SoDienThoaiLienHe { get; set; } = string.Empty;
    [Required, StringLength(50)]
    public string TrinhDo { get; set; } = "Trung bình";
    [Required, StringLength(50)]
    public string TiLeChiaTien { get; set; } = "Chia đôi 50-50";
    [StringLength(500)]
    public string? MoTa { get; set; }
}

public class NhanKeoRequest
{
    public int MaKeo { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập tên đội của bạn."), StringLength(100)]
    public string TenDoiKhach { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại liên hệ."), StringLength(20)]
    public string SoDienThoaiKhach { get; set; } = string.Empty;
    [StringLength(300)]
    public string? GhiChuNhanKeo { get; set; }
}
