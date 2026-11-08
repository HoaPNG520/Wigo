using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Wigo.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ChatController : ControllerBase
{
    private readonly HttpClient _httpClient;
    private readonly string _nvidiaApiKey;

    public ChatController(IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _httpClient = httpClientFactory.CreateClient();
        _nvidiaApiKey = config["NvidiaNim:ApiKey"]
            ?? throw new ArgumentNullException("Thiếu NvidiaNim:ApiKey trong appsettings.json");
    }

    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message) && string.IsNullOrWhiteSpace(request.ImageBase64))
            return BadRequest(new { error = "Yêu cầu không được để trống." });

        try
        {
            // Trong thực tế, bạn sẽ gọi model Embedding (như nemotron-3.5-embed-1b) tại đây để lấy vector và query DB.
            string retrievedContext = "Dự án Trung thu cho em 2026 hiện có ngân sách 50,000,000đ. Đã chi được duyệt 125,120đ và có 2 khoản đang chờ duyệt.";

            var reply = await GetChatCompletionAsync(request.Message, retrievedContext, request.ImageBase64);

            return Ok(new { reply });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { reply = "Sự cố kết nối NVIDIA NIM: " + ex.Message });
        }
    }

    private async Task<string> GetChatCompletionAsync(string userMessage, string context, string? imageBase64)
    {
        var systemPrompt = $"Bạn là Trợ lý WIGO, chuyên viên quản lý tài chính dự án minh bạch. Dựa vào số liệu sau đây để trả lời câu hỏi của người dùng một cách ngắn gọn, chuyên nghiệp và thân thiện bằng tiếng Việt. Nếu thông tin không có trong số liệu, hãy nói là bạn chưa có dữ liệu.\n\n[SỐ LIỆU HỆ THỐNG]: {context}";

        object[] messages;

        if (!string.IsNullOrEmpty(imageBase64))
        {
            // Multimodal payload cho LLaMA 3.2 90B Vision
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = string.IsNullOrWhiteSpace(userMessage) ? "Hãy phân tích và trích xuất thông tin tài chính từ hình ảnh chứng từ này." : userMessage },
                        new { type = "image_url", image_url = new { url = imageBase64 } }
                    }
                }
            };
        }
        else
        {
            // Text-only payload sử dụng cùng model Vision
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userMessage }
            };
        }

        var requestBody = new
        {
            model = "meta/llama-3.2-90b-vision-instruct",
            messages = messages,
            temperature = 0.2,
            max_tokens = 512
        };

        var requestMessage = new HttpRequestMessage(HttpMethod.Post, "https://integrate.api.nvidia.com/v1/chat/completions");
        requestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _nvidiaApiKey);
        requestMessage.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

        var response = await _httpClient.SendAsync(requestMessage);

        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            throw new Exception($"NVIDIA API Error {response.StatusCode}: {err}");
        }

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);

        return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "Không có phản hồi.";
    }
}

public class ChatRequest
{
    public string Message { get; set; } = string.Empty;
    public string? ImageBase64 { get; set; }
}