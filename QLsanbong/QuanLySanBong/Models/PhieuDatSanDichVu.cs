using System.ComponentModel.DataAnnotations;

namespace QuanLySanBong.Models;

public class PhieuDatSanDichVu
{
    [Key] public int MaChiTietDatDichVu { get; set; }
    public int MaPhieu { get; set; }
    public int MaDichVu { get; set; }
    [Required, StringLength(100)] public string TenDichVu { get; set; } = string.Empty;
    [StringLength(20)] public string? DonViTinh { get; set; }
    public int SoLuong { get; set; }
    public decimal DonGia { get; set; }

    public PhieuDatSan? PhieuDatSan { get; set; }
    public DichVu? DichVu { get; set; }
}
