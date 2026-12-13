using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace QuanLySanBong.Services;

public sealed class SePayPaymentService(IConfiguration configuration)
{
    private const string TransferCodePrefix = "SPH90";

    public string BankName => configuration["SePay:BankName"]?.Trim() ?? "";
    public string AccountNumber => configuration["SePay:AccountNumber"]?.Trim() ?? "";
    public string AccountHolder => configuration["SePay:AccountHolder"]?.Trim() ?? "";
    public string StoreName => configuration["SePay:StoreName"]?.Trim() ?? "Sân Phủi 90";

    public bool CanCreateQr => !string.IsNullOrWhiteSpace(BankName) && !string.IsNullOrWhiteSpace(AccountNumber);
    public bool IsReady => CanCreateQr && !string.IsNullOrWhiteSpace(configuration["SePay:WebhookApiKey"]);

    public static string CreateTransferCode() =>
        TransferCodePrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(10));

    public string BuildQrImageUrl(decimal amount, string transferCode)
    {
        if (string.IsNullOrWhiteSpace(BankName) || string.IsNullOrWhiteSpace(AccountNumber))
            throw new InvalidOperationException("Chưa cấu hình tài khoản nhận tiền SePay. Hãy cấu hình SePay:BankName và SePay:AccountNumber.");
        if (amount <= 0 || amount != decimal.Truncate(amount))
            throw new InvalidOperationException("Số tiền thanh toán không hợp lệ để tạo mã QR.");

        var query = new Dictionary<string, string>
        {
            ["acc"] = AccountNumber,
            ["bank"] = BankName,
            ["amount"] = decimal.ToInt64(amount).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["des"] = transferCode,
            ["template"] = "compact",
            ["showinfo"] = "true",
            ["fullacc"] = "true",
            ["store"] = StoreName
        };
        if (!string.IsNullOrWhiteSpace(AccountHolder)) query["holder"] = AccountHolder;

        return "https://vietqr.app/img?" + string.Join("&", query.Select(item =>
            $"{Uri.EscapeDataString(item.Key)}={Uri.EscapeDataString(item.Value)}"));
    }

    public bool IsReceivingAccount(string? accountNumber) =>
        !string.IsNullOrWhiteSpace(AccountNumber) &&
        NormalizeAccount(AccountNumber) == NormalizeAccount(accountNumber);

    public bool VerifyWebhookAuthorization(string? authorizationHeader)
    {
        var apiKey = configuration["SePay:WebhookApiKey"]?.Trim();
        const string scheme = "Apikey ";
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(authorizationHeader) ||
            !authorizationHeader.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            return false;

        var expected = Encoding.UTF8.GetBytes(apiKey);
        var actual = Encoding.UTF8.GetBytes(authorizationHeader[scheme.Length..].Trim());
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    public static string? FindTransferCode(string? code, string? content)
    {
        var normalized = Regex.Replace($"{code} {content}".ToUpperInvariant(), "[^A-Z0-9]", "");
        var match = Regex.Match(normalized, $"{TransferCodePrefix}[A-F0-9]{{20}}");
        return match.Success ? match.Value : null;
    }

    private static string NormalizeAccount(string? value) =>
        Regex.Replace(value ?? "", "[^A-Z0-9]", "", RegexOptions.IgnoreCase).ToUpperInvariant();
}

public sealed class SePayWebhookPayload
{
    [System.Text.Json.Serialization.JsonPropertyName("id")] public long Id { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("accountNumber")] public string? AccountNumber { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("code")] public string? Code { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("content")] public string? Content { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("transferType")] public string? TransferType { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("transferAmount")] public decimal TransferAmount { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("referenceCode")] public string? ReferenceCode { get; set; }
}
