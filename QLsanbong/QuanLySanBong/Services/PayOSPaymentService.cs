using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuanLySanBong.Services;

public sealed record PayOSPaymentLink(int OrderCode, string PaymentLinkId, string CheckoutUrl);

public sealed class PayOSWebhookEnvelope
{
    [JsonPropertyName("code")] public string? Code { get; set; }
    [JsonPropertyName("success")] public bool Success { get; set; }
    [JsonPropertyName("data")] public JsonElement Data { get; set; }
    [JsonPropertyName("signature")] public string? Signature { get; set; }
}

public sealed class PayOSPaymentService
{
    private const string ApiBaseUrl = "https://api-merchant.payos.vn";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public PayOSPaymentService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
    }

    public string BuildPublicUrl(string path, int invoiceId)
    {
        var baseUrl = _configuration["PayOS:PublicBaseUrl"]?.Trim().TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Thiếu PayOS:PublicBaseUrl. Hãy cấu hình URL HTTPS công khai của website (domain hoặc ngrok).");
        return $"{baseUrl}{path}?id={invoiceId}";
    }

    public async Task<PayOSPaymentLink> CreatePaymentLinkAsync(int orderCode, int amount, string description, string buyerName, string returnUrl, string cancelUrl)
    {
        if (amount <= 0) throw new InvalidOperationException("Số tiền hóa đơn phải lớn hơn 0.");
        var clientId = RequiredSetting("ClientId");
        var apiKey = RequiredSetting("ApiKey");
        var checksumKey = RequiredSetting("ChecksumKey");
        var signatureData = $"amount={amount}&cancelUrl={cancelUrl}&description={description}&orderCode={orderCode}&returnUrl={returnUrl}";
        var payload = new
        {
            orderCode,
            amount,
            description,
            buyerName,
            cancelUrl,
            returnUrl,
            signature = CreateHmac(signatureData, checksumKey)
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiBaseUrl}/v2/payment-requests")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("x-client-id", clientId);
        request.Headers.TryAddWithoutValidation("x-api-key", apiKey);
        using var response = await _httpClient.SendAsync(request);
        var responseText = await response.Content.ReadAsStringAsync();
        PayOSResponse<CreateLinkData>? result = null;
        try { result = JsonSerializer.Deserialize<PayOSResponse<CreateLinkData>>(responseText, JsonOptions); }
        catch (JsonException) { }

        if (!response.IsSuccessStatusCode || result?.Code != "00" || result.Data == null)
        {
            var status = (int)response.StatusCode;
            if (status == 401) throw new InvalidOperationException("PayOS từ chối xác thực. Kiểm tra Client ID, API Key và kênh thanh toán.");
            if (status == 429) throw new InvalidOperationException("PayOS đang giới hạn yêu cầu. Chờ một chút rồi thử lại.");
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(result?.Desc)
                ? $"Không tạo được liên kết PayOS (HTTP {status})."
                : $"PayOS chưa tạo được liên kết: {result.Desc}");
        }

        if (result.Data.OrderCode != orderCode ||
            !IsPayOSCheckoutUrl(result.Data.CheckoutUrl) ||
            string.IsNullOrWhiteSpace(result.Data.PaymentLinkId))
            throw new InvalidOperationException("PayOS trả về liên kết thanh toán không hợp lệ.");
        return new PayOSPaymentLink(result.Data.OrderCode, result.Data.PaymentLinkId, result.Data.CheckoutUrl);
    }

    public bool VerifyWebhook(JsonElement data, string? receivedSignature)
    {
        if (string.IsNullOrWhiteSpace(receivedSignature) || data.ValueKind != JsonValueKind.Object) return false;
        string checksumKey;
        try { checksumKey = RequiredSetting("ChecksumKey"); }
        catch (InvalidOperationException) { return false; }

        var fields = data.EnumerateObject()
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => string.Concat(property.Name, "=", CanonicalValue(property.Value)));
        var expectedSignature = CreateHmac(string.Join("&", fields), checksumKey);
        try
        {
            var expectedBytes = Convert.FromHexString(expectedSignature);
            var receivedBytes = Convert.FromHexString(receivedSignature);
            return expectedBytes.Length == receivedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(expectedBytes, receivedBytes);
        }
        catch (FormatException) { return false; }
    }

    public static bool IsPayOSCheckoutUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        uri.Host.Equals("pay.payos.vn", StringComparison.OrdinalIgnoreCase);

    private string RequiredSetting(string name)
    {
        var value = _configuration[string.Concat("PayOS:", name)]?.Trim();
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException(string.Concat("Chưa cấu hình PayOS:", name, ". Hãy đặt bằng biến môi trường; không gửi khóa bí mật trong chat."));
        return value;
    }

    private static string CreateHmac(string value, string key)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }

    private static string CanonicalValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        JsonValueKind.String when value.GetString() is "undefined" or "null" => "",
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.Object or JsonValueKind.Array => SerializeCanonicalJson(value),
        _ => value.GetRawText()
    };

    private static string SerializeCanonicalJson(JsonElement value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            WriteSortedJson(writer, value);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteSortedJson(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in value.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(property.Name);
                WriteSortedJson(writer, property.Value);
            }
            writer.WriteEndObject();
            return;
        }
        if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray()) WriteSortedJson(writer, item);
            writer.WriteEndArray();
            return;
        }
        value.WriteTo(writer);
    }

    private sealed class PayOSResponse<T>
    {
        [JsonPropertyName("code")] public string? Code { get; set; }
        [JsonPropertyName("desc")] public string? Desc { get; set; }
        [JsonPropertyName("data")] public T? Data { get; set; }
    }

    private sealed class CreateLinkData
    {
        [JsonPropertyName("orderCode")] public int OrderCode { get; set; }
        [JsonPropertyName("paymentLinkId")] public string PaymentLinkId { get; set; } = "";
        [JsonPropertyName("checkoutUrl")] public string CheckoutUrl { get; set; } = "";
    }
}
