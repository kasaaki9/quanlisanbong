using System.ComponentModel.DataAnnotations;

namespace QuanLySanBong.Models;

public class LichSu
{
    [Key] public int MaLichSu { get; set; }
    public int MaNguoiDung { get; set; }
    public int? MaLoaiTT { get; set; }
    public int? MaSan { get; set; }
    public int? MaPhieu { get; set; }
    public int? MaHoaDon { get; set; }
    [Required, StringLength(100)] public string HanhDong { get; set; } = string.Empty;
    public DateTime ThoiGian { get; set; } = DateTime.Now;
    [StringLength(500)] public string? MoTa { get; set; }

    public NguoiDung? NguoiDung { get; set; }
    public LoaiThanhToan? LoaiThanhToan { get; set; }
    public SanBong? SanBong { get; set; }
    public PhieuDatSan? PhieuDatSan { get; set; }
    public HoaDon? HoaDon { get; set; }
}
