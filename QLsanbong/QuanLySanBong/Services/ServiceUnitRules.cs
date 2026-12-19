namespace QuanLySanBong.Services;

public static class ServiceUnitRules
{
    public static string Infer(string? serviceName)
    {
        var name = serviceName?.Trim() ?? string.Empty;
        if (name.Contains("nước", StringComparison.OrdinalIgnoreCase)) return "chai";
        if (name.Contains("giày", StringComparison.OrdinalIgnoreCase)) return "đôi";
        if (name.Contains("áo", StringComparison.OrdinalIgnoreCase) || name.Contains("bib", StringComparison.OrdinalIgnoreCase)) return "bộ";
        if (name.Contains("bóng", StringComparison.OrdinalIgnoreCase) || name.Contains("trọng tài", StringComparison.OrdinalIgnoreCase)) return "trận";
        return "lượt";
    }
}
