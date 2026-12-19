namespace QuanLySanBong.Services;

public static class ShiftNameRules
{
    public static string AlignStandardShiftName(string? currentName, TimeSpan start)
    {
        var name = currentName?.Trim() ?? string.Empty;
        if (!name.StartsWith("ca ", StringComparison.OrdinalIgnoreCase)) return name;

        var normalized = name.ToLowerInvariant();
        if (!normalized.Contains("sáng") && !normalized.Contains("chiều") && !normalized.Contains("tối"))
            return name;

        return start < TimeSpan.FromHours(12)
            ? "Ca sáng"
            : start >= TimeSpan.FromHours(16) ? "Ca tối" : "Ca chiều";
    }
}
