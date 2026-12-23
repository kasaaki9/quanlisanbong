using System.ComponentModel.DataAnnotations;

namespace QuanLySanBong.Models;

public class KeoDau
{
    [Key] public int MaKeo { get; set; }

    public int MaNguoiDang { get; set; }
    public int? MaPhieuDatSan { get; set; }
    public int MaSan { get; set; }

    public DateTime NgayThiDau { get; set; }
    public TimeSpan GioBatDau { get; set; }
    public TimeSpan GioKetThuc { get; set; }

    [Required, StringLength(100)] public string TenDoiChu { get; set; } = string.Empty;
    [Required, StringLength(20)] public string SoDienThoaiLienHe { get; set; } = string.Empty;
    [Required, StringLength(50)] public string TrinhDo { get; set; } = "Trung bình";
    [Required, StringLength(50)] public string TiLeChiaTien { get; set; } = "Chia đôi 50-50";
    [StringLength(500)] public string? MoTa { get; set; }

    [Required, StringLength(30)] public string TrangThai { get; set; } = "Đang tìm đối";

    public int? MaNguoiNhan { get; set; }
    [StringLength(100)] public string? TenDoiKhach { get; set; }
    [StringLength(20)] public string? SoDienThoaiKhach { get; set; }
    [StringLength(300)] public string? GhiChuNhanKeo { get; set; }

    public DateTime NgayTao { get; set; } = DateTime.Now;
    public DateTime? NgayChot { get; set; }

    public NguoiDung? NguoiDang { get; set; }
    public NguoiDung? NguoiNhan { get; set; }
    public SanBong? SanBong { get; set; }
    public PhieuDatSan? PhieuDatSan { get; set; }
}
