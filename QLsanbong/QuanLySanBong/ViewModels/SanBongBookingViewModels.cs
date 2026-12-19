namespace QuanLySanBong.ViewModels;

public class SanBongListViewModel
{
    public int? SoNguoi { get; set; }
    public string? DiaDiem { get; set; }
    public List<string> DiaDiemOptions { get; set; } = new();
    public double? ViDoNguoiDung { get; set; }
    public double? KinhDoNguoiDung { get; set; }
    public double BanKinhGanKm { get; set; } = 15;
    public string? FilterWarning { get; set; }
    public List<SanBongCardViewModel> SanBongs { get; set; } = new();
}

public class SanBongCardViewModel
{
    public int MaSan { get; set; }
    public string TenSan { get; set; } = string.Empty;
    public string TenLoaiSan { get; set; } = string.Empty;
    public int SoNguoi { get; set; }
    public string? MoTa { get; set; }
    public string? DiaChi { get; set; }
    public string HinhAnh { get; set; } = string.Empty;
    public decimal? GiaTu { get; set; }
    public double? KhoangCachKm { get; set; }
}

public class SanBongDetailViewModel
{
    public int MaSan { get; set; }
    public string TenSan { get; set; } = string.Empty;
    public string TenLoaiSan { get; set; } = string.Empty;
    public int SoNguoi { get; set; }
    public string? MoTa { get; set; }
    public string? DiaChi { get; set; }
    public double? ViDo { get; set; }
    public double? KinhDo { get; set; }
    public string HinhAnh { get; set; } = string.Empty;
    public DateTime NgayChoi { get; set; }
    public int ThoiLuongPhut { get; set; } = 60;
    public decimal? GiaTu { get; set; }
    public double DiemTrungBinh { get; set; }
    public int SoDanhGia { get; set; }
    public bool CoTheDanhGia { get; set; }
    public List<SanBongSlotViewModel> KhungGios { get; set; } = new();
    public List<SanBongReviewViewModel> DanhGias { get; set; } = new();
}

public class SanBongSlotViewModel
{
    public TimeSpan BatDau { get; set; }
    public TimeSpan KetThuc { get; set; }
    public decimal GiaMoiGio { get; set; }
    public decimal TongTien { get; set; }
    public bool ConTrong { get; set; }
    public bool DaQuaGio { get; set; }
    public bool QuaSatGio { get; set; }
    public bool NgoaiGio { get; set; }
    public List<SanBongDurationOptionViewModel> ThoiLuongOptions { get; set; } = new();
}

public class SanBongDurationOptionViewModel
{
    public int Phut { get; set; }
    public decimal TongTien { get; set; }
    public bool TrongGioHoatDong { get; set; }
    public bool ConTrong { get; set; }
    public string TrangThai { get; set; } = "ngoai-gio";
}

public class SanBongReviewViewModel
{
    public int MaDanhGia { get; set; }
    public int MaNguoiDung { get; set; }
    public bool LaCuaToi { get; set; }
    public string TenNguoiDung { get; set; } = string.Empty;
    public int SoSao { get; set; }
    public string NoiDung { get; set; } = string.Empty;
    public DateTime NgayDanhGia { get; set; }
}

public class SanBongBookingOptionViewModel
{
    public int MaPhieu { get; set; }
    public DateTime NgayDat { get; set; }
}

public class DatSanThanhToanViewModel
{
    public int MaSan { get; set; }
    public string TenSan { get; set; } = string.Empty;
    public string TenLoaiSan { get; set; } = string.Empty;
    public string HinhAnh { get; set; } = string.Empty;
    public DateTime NgayDat { get; set; }
    public TimeSpan GioBatDau { get; set; }
    public TimeSpan GioKetThuc { get; set; }
    public int ThoiLuongPhut => (int)(GioKetThuc - GioBatDau).TotalMinutes;
    public decimal GiaMoiGio { get; set; }
    public decimal TongTien { get; set; }
    public string PhuongThuc { get; set; } = "Tiền mặt";
    public string? LoiLich { get; set; }
    public List<string> PhuongThucs { get; set; } = new();
    public List<DatSanDichVuOptionViewModel> DichVuOptions { get; set; } = new();
    public decimal TongTienDichVu { get; set; }
    public decimal TongThanhToanDuKien => TongTien + TongTienDichVu;
}

public class DatSanDichVuOptionViewModel
{
    public int MaDichVu { get; set; }
    public string TenDichVu { get; set; } = string.Empty;
    public string? DonViTinh { get; set; }
    public decimal DonGia { get; set; }
    public int SoLuongTon { get; set; }
    public int SoLuongChon { get; set; }
}

public class DatSanHoanTatViewModel
{
    public int MaPhieu { get; set; }
    public string TenSan { get; set; } = string.Empty;
    public DateTime NgayDat { get; set; }
    public TimeSpan GioBatDau { get; set; }
    public TimeSpan GioKetThuc { get; set; }
    public decimal TongTien { get; set; }
    public decimal TongTienDichVu { get; set; }
    public string TrangThai { get; set; } = string.Empty;
    public string PhuongThuc { get; set; } = string.Empty;
}

public class ThanhToanHoaDonViewModel
{
    public int MaHoaDon { get; set; }
    public int MaPhieu { get; set; }
    public string TenSan { get; set; } = string.Empty;
    public DateTime NgayDat { get; set; }
    public TimeSpan GioBatDau { get; set; }
    public TimeSpan GioKetThuc { get; set; }
    public decimal TongTienSan { get; set; }
    public decimal TongTienDichVu { get; set; }
    public decimal TongCong { get; set; }
    public string? PhuongThucDaChon { get; set; }
    public string? SePayTransferCode { get; set; }
    public string? SePayQrImageUrl { get; set; }
    public string SePayBankName { get; set; } = string.Empty;
    public string SePayAccountNumber { get; set; } = string.Empty;
    public string SePayAccountHolder { get; set; } = string.Empty;
    public bool SePayReady { get; set; }
    public List<ProfileBookingServiceViewModel> DichVu { get; set; } = new();
}
