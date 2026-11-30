namespace QuanLySanBong.ViewModels
{
    public class ProfileViewModel
    {
        public string HoTen { get; set; } = string.Empty;
        public string TenDangNhap { get; set; } = string.Empty;
        public string Email { get; set; } = "Chưa cập nhật";
        public string SoDienThoai { get; set; } = "Chưa cập nhật";
        public string TenVaiTro { get; set; } = "Khách hàng";
        public bool HienThiDatSan { get; set; }
        public List<ProfileBookingViewModel> DatSans { get; set; } = new();
    }

    public class ProfileBookingViewModel
    {
        public int MaPhieu { get; set; }
        public string TenSan { get; set; } = string.Empty;
        public DateTime NgayDat { get; set; }
        public TimeSpan GioBatDau { get; set; }
        public TimeSpan GioKetThuc { get; set; }
        public decimal TongTienSan { get; set; }
        public string TrangThai { get; set; } = string.Empty;
        public int? MaHoaDon { get; set; }
        public decimal TongCong { get; set; }
        public bool HoaDonDaThanhToan { get; set; }
        public string? PhuongThucThanhToan { get; set; }
        public List<ProfileBookingServiceViewModel> DichVu { get; set; } = new();
    }

    public class ProfileBookingServiceViewModel
    {
        public string TenDichVu { get; set; } = string.Empty;
        public string? DonViTinh { get; set; }
        public int SoLuong { get; set; }
        public decimal DonGia { get; set; }
        public decimal ThanhTien { get; set; }
    }
}
