using QuanLySanBong.Models;

namespace QuanLySanBong.Services;

public static class ActivityLogService
{
    public static LichSu Create(
        int userId,
        string action,
        string description,
        int? paymentTypeId = null,
        int? fieldId = null,
        int? bookingId = null,
        int? invoiceId = null)
    {
        return new LichSu
        {
            MaNguoiDung = userId,
            MaLoaiTT = paymentTypeId,
            MaSan = fieldId,
            MaPhieu = bookingId,
            MaHoaDon = invoiceId,
            HanhDong = action.Length <= 100 ? action : action[..100],
            MoTa = description.Length <= 500 ? description : description[..500],
            ThoiGian = DateTime.Now
        };
    }
}
