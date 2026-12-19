using System.ComponentModel.DataAnnotations;

namespace QuanLySanBong.Models;

public class DanhGia
{
    [Key] public int MaDanhGia { get; set; }
    public int? MaPhieu { get; set; }
    public int MaSan { get; set; }
    public int MaNguoiDung { get; set; }
    public int SoSao { get; set; }
    [StringLength(500)] public string? NoiDung { get; set; }
    public DateTime NgayDanhGia { get; set; } = DateTime.Now;
    [Required, StringLength(20)] public string TrangThai { get; set; } = "Chờ duyệt";
    [StringLength(500)] public string? LyDoAn { get; set; }

    public PhieuDatSan? PhieuDatSan { get; set; }
    public SanBong? SanBong { get; set; }
    public NguoiDung? NguoiDung { get; set; }
    public ICollection<BaoCaoDanhGia> BaoCaos { get; set; } = new List<BaoCaoDanhGia>();
}
