using System.Text.RegularExpressions;
using QuanLySanBong.Models;

namespace QuanLySanBong.Services;

public static partial class CourtDataRules
{
    private static readonly int[] SupportedCapacities = [5, 7, 11];

    public static string? ValidateType(LoaiSan type)
    {
        if (!SupportedCapacities.Contains(type.SoLuongToiDa))
            return "Số người tối đa phải là 5, 7 hoặc 11 để khớp với các loại sân trên website.";

        var namedCapacity = CapacityInNameRegex().Match(type.TenLoaiSan ?? string.Empty);
        if (namedCapacity.Success && int.TryParse(namedCapacity.Value, out var capacity) && capacity != type.SoLuongToiDa)
            return $"Tên loại sân ghi {capacity} người nhưng sức chứa đang là {type.SoLuongToiDa}. Hai giá trị phải khớp nhau.";

        return null;
    }

    public static string? ValidateCourt(SanBong court)
    {
        if (court.TrangThai == "Hoạt động" && string.IsNullOrWhiteSpace(court.DiaChi))
            return "Sân đang hoạt động cần có địa chỉ để khách tìm theo khu vực.";
        if (IsPlaceholderName(court.TenSan))
            return "Hãy thay tên thử nghiệm bằng tên sân thật trước khi lưu.";
        return null;
    }

    public static bool IsPlaceholderName(string? name) =>
        string.Equals(name?.Trim(), "Sân ok", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name?.Trim(), "Sân mẹo", StringComparison.OrdinalIgnoreCase);

    public static string StandardName(int capacity, int courtId) => $"Sân {capacity} người (#{courtId})";

    [GeneratedRegex("(?<!\\d)(11|7|5)(?!\\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CapacityInNameRegex();
}
