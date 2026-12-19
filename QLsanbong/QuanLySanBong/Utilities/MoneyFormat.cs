using System.Globalization;

namespace QuanLySanBong.Utilities;

public static class MoneyFormat
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    public static string Vnd(decimal amount) => amount.ToString("N0", VietnameseCulture);
}
