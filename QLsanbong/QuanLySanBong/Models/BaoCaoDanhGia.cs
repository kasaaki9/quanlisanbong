using System.ComponentModel.DataAnnotations;

namespace QuanLySanBong.Models;

public class BaoCaoDanhGia
{
    [Key] public int MaBaoCao { get; set; }
    public int MaDanhGia { get; set; }
    public int MaNguoiDung { get; set; }
    [Required, StringLength(300)] public string LyDo { get; set; } = string.Empty;
    public DateTime NgayBaoCao { get; set; } = DateTime.Now;

    public DanhGia? DanhGia { get; set; }
    public NguoiDung? NguoiDung { get; set; }
}
