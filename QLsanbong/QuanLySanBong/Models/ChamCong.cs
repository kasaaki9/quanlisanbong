using System.ComponentModel.DataAnnotations;

namespace QuanLySanBong.Models;

public class ChamCong
{
    public const string OvertimeNone = "None";
    public const string OvertimePending = "Pending";
    public const string OvertimeApproved = "Approved";
    public const string OvertimeRejected = "Rejected";

    [Key] public int MaChamCong { get; set; }
    public int MaLich { get; set; }
    public DateTime NgayLamDuKien { get; set; }
    public TimeSpan GioBatDauDuKien { get; set; }
    public TimeSpan GioKetThucDuKien { get; set; }
    public DateTimeOffset? GioVao { get; set; }
    public DateTimeOffset? GioRa { get; set; }
    public int PhutTangCaYeuCau { get; set; }
    public int? PhutTangCaDuyet { get; set; }
    [Required, StringLength(20)] public string TrangThaiTangCa { get; set; } = OvertimeNone;
    [StringLength(500)] public string? LyDoTangCa { get; set; }
    [StringLength(500)] public string? GhiChuQuanLy { get; set; }
    public int? MaNguoiDuyetTangCa { get; set; }
    public DateTimeOffset? DuyetTangCaLuc { get; set; }
    public bool DiemDanhVang { get; set; }
    public int? MaNguoiDiemDanh { get; set; }
    public DateTimeOffset? DiemDanhLuc { get; set; }
    [StringLength(500)] public string? GhiChuDiemDanh { get; set; }
    public int? MaNguoiChinhSua { get; set; }
    [StringLength(500)] public string? GhiChuChinhSua { get; set; }
    public DateTimeOffset? ChinhSuaLuc { get; set; }
    public DateTimeOffset NgayTao { get; set; } = DateTimeOffset.UtcNow;

    public LichLam? LichLam { get; set; }
    public NguoiDung? NguoiDuyetTangCa { get; set; }
    public NguoiDung? NguoiDiemDanh { get; set; }
    public NguoiDung? NguoiChinhSua { get; set; }
}
