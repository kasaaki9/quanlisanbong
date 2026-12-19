using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using QuanLySanBong.Data;
using QuanLySanBong.Utilities;

namespace QuanLySanBong.Controllers;

[Route("Support")]
public class SupportController : Controller
{
    private readonly AppDbContext _db;
    private readonly IHttpClientFactory _clients;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SupportController> _logger;

    public SupportController(AppDbContext db, IHttpClientFactory clients, IConfiguration configuration, ILogger<SupportController> logger)
    {
        _db = db;
        _clients = clients;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("Ask")]
    [EnableRateLimiting("support-chat")]
    public async Task<IActionResult> Ask([FromBody] SupportChatRequest? request, CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Message) || request.Message.Length > 1000)
            return BadRequest(new { reply = "Bạn nhập câu hỏi tối đa 1.000 ký tự nhé." });

        var context = await BuildPublicContext(cancellationToken);
        var messages = BuildMessages(request, context);

        var cloudApiKey = _configuration["CloudAI:ApiKey"]?.Trim();
        if (!string.IsNullOrWhiteSpace(cloudApiKey))
        {
            var cloudReply = await TryAskCloudAiAsync(cloudApiKey, messages, cancellationToken);
            if (!string.IsNullOrWhiteSpace(cloudReply))
                return Ok(new { reply = cloudReply, mode = "cloud-ai" });
            return Ok(new { reply = BuildFallbackReply(request.Message, context), mode = "faq-cloud-fallback" });
        }

        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                model = _configuration["Ollama:Model"] ?? "gemma3:4b",
                messages,
                think = false,
                stream = false,
                options = new { num_predict = 120 }
            });

            using var client = _clients.CreateClient("Ollama");
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));
            using var response = await client.PostAsync(
                "api/chat",
                new StringContent(payload, Encoding.UTF8, "application/json"),
                timeoutCts.Token);

            if ((int)response.StatusCode == 404)
            {
                _logger.LogWarning("Ollama model {Model} was not found.", _configuration["Ollama:Model"] ?? "gemma3:4b");
                return Ok(new { reply = BuildFallbackReply(request.Message, context), mode = "faq-model-missing" });
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Local Ollama support request failed with HTTP {StatusCode}.", (int)response.StatusCode);
                return Ok(new { reply = BuildFallbackReply(request.Message, context), mode = "faq-ollama-error" });
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var reply = ExtractOllamaReply(json.RootElement);
            return Ok(new { reply = string.IsNullOrWhiteSpace(reply) ? BuildFallbackReply(request.Message, context) : reply, mode = "ai" });
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Could not connect to local Ollama at {OllamaUrl}.", _configuration["Ollama:BaseUrl"] ?? "http://localhost:11434");
            return Ok(new { reply = BuildFallbackReply(request.Message, context), mode = "faq-ollama-unavailable" });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Local Ollama support request timed out.");
            return Ok(new { reply = BuildFallbackReply(request.Message, context), mode = "faq-ollama-timeout" });
        }
        catch (JsonException)
        {
            _logger.LogWarning("Local Ollama support response could not be parsed.");
            return Ok(new { reply = BuildFallbackReply(request.Message, context), mode = "faq-ollama-error" });
        }
    }

    private async Task<string?> TryAskCloudAiAsync(string apiKey, List<object> messages, CancellationToken cancellationToken)
    {
        var baseUrl = (_configuration["CloudAI:BaseUrl"] ?? "https://generativelanguage.googleapis.com/v1beta/openai/").TrimEnd('/') + "/";
        var model = _configuration["CloudAI:Model"] ?? "gemini-3.5-flash-lite";
        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                model,
                messages,
                max_tokens = 250,
                temperature = 0.4
            });

            using var client = _clients.CreateClient("CloudAI");
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, baseUrl + "chat/completions");
            httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            httpRequest.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(12));
            using var response = await client.SendAsync(httpRequest, timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Cloud AI support request failed with HTTP {StatusCode}.", (int)response.StatusCode);
                return null;
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeoutCts.Token));
            return ExtractOpenAiReply(json.RootElement);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            _logger.LogWarning(ex, "Cloud AI support request failed.");
            return null;
        }
    }

    private static List<object> BuildMessages(SupportChatRequest request, string context)
    {
        var messages = new List<object>
        {
            new
            {
                role = "system",
                content = "Bạn là trợ lý hỗ trợ khách hàng của Sân Phủi 90. " +
                    "Luôn trả lời bằng tiếng Việt có dấu, tự nhiên, thân thiện, ngắn gọn tối đa 3 câu. " +
                    "Nếu khách chỉ chào, chào lại thân thiện và hỏi họ cần hỗ trợ tìm sân, xem giá hay đặt lịch. " +
                    "Quy định đặt sân: đặt trước tối thiểu 1 tiếng, tối đa 7 ngày; giờ mở cửa 06:00–23:00 (giờ vàng 18:00–23:00); hỗ trợ dời lịch miễn phí nếu báo trước 4 tiếng. " +
                    "Không bịa thông tin; nếu dữ liệu thiếu, nói rõ và hướng dẫn liên hệ hotline 0909 123 456.\n\n" +
                    "DỮ LIỆU SÂN VÀ GIÁ:\n" + context
            }
        };
        messages.AddRange((request.History ?? new())
            .Where(turn => (turn.Role == "user" || turn.Role == "assistant") && !string.IsNullOrWhiteSpace(turn.Content))
            .TakeLast(8)
            .Select(turn => (object)new
            {
                role = turn.Role,
                content = turn.Content.Length > 1000 ? turn.Content[..1000] : turn.Content
            }));
        messages.Add(new { role = "user", content = request.Message });
        return messages;
    }

    private async Task<string> BuildPublicContext(CancellationToken cancellationToken)
    {
        var courts = await _db.SanBongs.AsNoTracking().Include(x => x.LoaiSan).Include(x => x.BangGias)
            .Where(x => x.TrangThai == "Hoạt động")
            .OrderBy(x => x.TenSan).Take(30).ToListAsync(cancellationToken);
        if (courts.Count == 0) return "Chưa có sân được đăng trên hệ thống.";
        return string.Join("\n", courts.Select(court =>
        {
            var prices = court.BangGias.Count == 0 ? "chưa có giá niêm yết" : string.Join(", ", court.BangGias
                .OrderBy(price => price.GioBatDau)
                .Select(price => $"{price.GioBatDau:hh\\:mm}-{price.GioKetThuc:hh\\:mm}: {MoneyFormat.Vnd(price.GiaTien)}đ ({price.LoaiNgay ?? "mọi ngày"})"));
            return $"{court.TenSan}; loại {court.LoaiSan?.TenLoaiSan ?? "chưa phân loại"}; địa chỉ {court.DiaChi ?? "chưa cập nhật"}; giá {prices}.";
        }));
    }

    private static string BuildFallbackReply(string message, string context)
    {
        var question = message.Trim().ToLowerInvariant();
        if (question is "hi" or "hello" or "hey" or "alo" or "chào" or "xin chào" or "chao" or "xin chao"
            || question.StartsWith("chào ") || question.StartsWith("xin chào") || question.StartsWith("hello ") || question.StartsWith("hi "))
            return "Chào bạn! Mình là trợ lý Sân Phủi 90. Bạn muốn tìm sân (5/7/11 người), xem bảng giá hay hỏi cách đặt sân?";
        if (question.Contains("giá") || question.Contains("bao nhiêu") || question.Contains("chi phí"))
            return "Thông tin sân và giá hiện có:\n" + context + "\nBạn mở mục Đặt sân để chọn ngày và giờ phù hợp nhé.";
        if (question.Contains("hủy") || question.Contains("đổi lịch") || question.Contains("quy định") || question.Contains("chính sách"))
            return "Bạn cần đặt trước tối thiểu 1 tiếng và tối đa 7 ngày; hỗ trợ dời lịch miễn phí nếu báo trước ít nhất 4 tiếng qua hotline 0909 123 456.";
        if (question.Contains("giờ") || question.Contains("mở cửa") || question.Contains("đóng cửa"))
            return "Sân Phủi 90 mở cửa từ 06:00 đến 23:00 mỗi ngày (giờ vàng 18:00 – 23:00), thời lượng đá linh hoạt từ 30 đến 90 phút.";
        if (question.Contains("đặt") || question.Contains("booking") || question.Contains("thanh toán"))
            return "Bạn vào mục Đặt sân, chọn sân, ngày chơi (tối đa 7 ngày), thời lượng và khung giờ còn trống rồi gửi phiếu. Bạn thanh toán sau khi trận đấu hoàn tất nhé.";
        if (question.Contains("địa điểm") || question.Contains("địa chỉ") || question.Contains("khu vực"))
            return "Bạn vào trang Đặt sân và chọn tỉnh/thành hoặc bấm 'Dùng vị trí của tôi' để tìm sân gần bạn nhất.";
        if (question.Contains("đánh giá") || question.Contains("bình luận"))
            return "Bạn mở chi tiết sân để xem đánh giá. Sau khi hoàn thành lượt chơi, bạn có thể gửi đánh giá ngay trên trang sân.";
        return "Mình có thể hỗ trợ tìm sân, xem giá, giờ mở cửa, quy định đặt/hủy lịch và hướng dẫn đặt sân. Bạn hỏi cụ thể hơn nhé; nếu cần gặp nhân viên, gọi 0909 123 456.";
    }

    private static string ExtractOllamaReply(JsonElement root)
    {
        return root.TryGetProperty("message", out var message) &&
            message.TryGetProperty("content", out var content)
                ? content.GetString()?.Trim() ?? ""
                : "";
    }

    private static string? ExtractOpenAiReply(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
            return null;
        var first = choices[0];
        if (first.TryGetProperty("message", out var message) &&
            message.TryGetProperty("content", out var content))
            return content.GetString()?.Trim();
        return null;
    }
}

public class SupportChatRequest
{
    public string Message { get; set; } = "";
    public List<SupportChatTurn>? History { get; set; }
}

public class SupportChatTurn
{
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
}
