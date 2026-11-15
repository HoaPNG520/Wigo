using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wigo.Data;
using Wigo.Models.Enums;

namespace Wigo.Services;

public class RouterAiService : IRouterAiService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly WigoDbContext _context;

    public RouterAiService(IHttpClientFactory httpClientFactory, IConfiguration config, WigoDbContext context)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
        _context = context;
    }

    public async Task<OcrExtractionResult> ExtractReceiptAsync(IFormFile file)
    {
        var apiKey = NormalizeApiKey(_config["RouterAi:ApiKey"]);
        var baseUrl = (_config["RouterAi:BaseUrl"] ?? "https://api.therouter.ai/v1").TrimEnd('/');
        var model = _config["RouterAi:VisionModel"] ?? "google/gemini-2.5-flash";

        if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "YOUR_ROUTER_AI_API_KEY" || !file.ContentType.StartsWith("image/"))
        {
            return new OcrExtractionResult(
                Success: true,
                IsFallback: true,
                MerchantName: null,
                TransactionDate: DateTime.Now.ToString("yyyy-MM-dd"),
                TotalAmount: null,
                SuggestedDescription: Path.GetFileNameWithoutExtension(file.FileName),
                SuggestedType: "chi",
                Message: "Chế độ nhập thủ công: vui lòng kiểm tra và điền thông tin chứng từ."
            );
        }

        try
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var dataUrl = $"data:{file.ContentType};base64,{Convert.ToBase64String(ms.ToArray())}";

            var systemPrompt = """
                You are a Vietnamese financial receipt & bank-transfer OCR extractor for WIGO.
                Extract fields and return ONLY valid JSON with these exact keys:
                {
                  "merchantName": "string or null",
                  "transactionDate": "YYYY-MM-DD or null",
                  "totalAmount": number (positive integer in VND, e.g. 125000, or null),
                  "suggestedDescription": "short Vietnamese summary of items/transfer purpose",
                  "suggestedType": "chi" or "thu"
                }
                Do not include markdown code fences.
                """;

            var payload = new
            {
                model,
                temperature = 0.1,
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new
                    {
                        role = "user",
                        content = new object[]
                        {
                            new { type = "text", text = "Trích xuất thông tin hóa đơn / biên lai chuyển khoản này sang JSON." },
                            new { type = "image_url", image_url = new { url = dataUrl } }
                        }
                    }
                }
            };

            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            var response = await client.PostAsync(
                $"{baseUrl}/chat/completions",
                new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            );

            if (!response.IsSuccessStatusCode)
            {
                return new OcrExtractionResult(true, true, null, null, null, null, "chi",
                    $"Không thể gọi router.AI ({(int)response.StatusCode}), chuyển sang nhập thủ công.");
            }

            var rawJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(rawJson);
            var content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "{}";
            content = content.Replace("```json", "").Replace("```", "").Trim();

            using var extracted = JsonDocument.Parse(content);
            var root = extracted.RootElement;

            string? merchant = root.TryGetProperty("merchantName", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
            string? txDate = root.TryGetProperty("transactionDate", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
            decimal? amount = root.TryGetProperty("totalAmount", out var a) && a.ValueKind == JsonValueKind.Number ? a.GetDecimal() : null;
            string? desc = root.TryGetProperty("suggestedDescription", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
            string? txType = root.TryGetProperty("suggestedType", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : "chi";

            return new OcrExtractionResult(true, false, merchant, txDate, amount, desc, txType, "Đã trích xuất dữ liệu từ chứng từ.");
        }
        catch
        {
            return new OcrExtractionResult(true, true, null, null, null, null, "chi",
                "Lỗi đọc chứng từ tự động, vui lòng kiểm tra và nhập thủ công.");
        }
    }

    public async Task<string> AskWigoAsync(string userMessage, string? imageBase64 = null, int? projectId = null)
    {
        var project = projectId.HasValue
            ? await _context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId.Value)
            : await _context.Projects.AsNoTracking().FirstOrDefaultAsync();

        var query = _context.Expenses.AsNoTracking().AsQueryable();
        if (project != null)
            query = query.Where(e => e.ProjectId == project.Id);

        var expenses = await query.OrderByDescending(e => e.CreatedDate).Take(30).ToListAsync();
        var recorded = expenses.Where(e => e.Status == ExpenseStatus.Recorded).ToList();

        var totalIncome = recorded.Where(e => e.Amount > 0).Sum(e => e.Amount);
        var totalExpense = recorded.Where(e => e.Amount < 0).Sum(e => Math.Abs(e.Amount));
        var balance = totalIncome - totalExpense;
        var pendingCount = expenses.Count(e => e.Status == ExpenseStatus.Pending);

        var recentLines = string.Join("\n", expenses.Take(10).Select(e =>
            $"- [UII-{e.Id:D4}] {e.CreatedDate:dd/MM}: {e.Description} | {(e.Amount >= 0 ? "+" : "-")}{Math.Abs(e.Amount):N0}đ | Trạng thái: {e.Status}"));

        var contextSummary = $"""
            Dự án: {project?.Name ?? "WIGO"} (Ngân sách mục tiêu: {project?.Budget ?? 0:N0} VNĐ)
            - Tổng thu đã ghi nhận: {totalIncome:N0} VNĐ
            - Tổng chi đã ghi nhận: {totalExpense:N0} VNĐ
            - Tồn quỹ thực tế: {balance:N0} VNĐ
            - Giao dịch đang chờ duyệt: {pendingCount}
            10 giao dịch gần nhất:
            {(string.IsNullOrEmpty(recentLines) ? "Chưa có giao dịch nào." : recentLines)}
            """;

        var apiKey = NormalizeApiKey(_config["RouterAi:ApiKey"]);
        var baseUrl = (_config["RouterAi:BaseUrl"] ?? "https://api.therouter.ai/v1").TrimEnd('/');
        var model = !string.IsNullOrEmpty(imageBase64)
            ? (_config["RouterAi:VisionModel"] ?? "google/gemini-2.5-flash")
            : (_config["RouterAi:ChatModel"] ?? "google/gemini-2.5-flash");

        if (string.IsNullOrWhiteSpace(apiKey) || apiKey == "YOUR_ROUTER_AI_API_KEY")
        {
            return $"Số liệu thực tế từ sổ quỹ:\n• Tổng thu: {totalIncome:N0} ₫\n• Tổng chi: {totalExpense:N0} ₫\n• Tồn quỹ: {balance:N0} ₫\n• Chờ duyệt: {pendingCount} giao dịch.\n\n(Thêm RouterAi:ApiKey vào appsettings.json để bật phân tích AI hội thoại).";
        }

        var systemPrompt = $"Bạn là Trợ lý WIGO, chuyên viên quản lý tài chính dự án minh bạch. Dựa vào số liệu sau đây để trả lời câu hỏi ngắn gọn, chính xác bằng tiếng Việt.\n\n[SỐ LIỆU HỆ THỐNG]:\n{contextSummary}";

        object[] messages = !string.IsNullOrEmpty(imageBase64)
            ? [
                new { role = "system", content = systemPrompt },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = string.IsNullOrWhiteSpace(userMessage) ? "Hãy phân tích và trích xuất thông tin tài chính từ hình ảnh chứng từ này." : userMessage },
                        new { type = "image_url", image_url = new { url = imageBase64 } }
                    }
                }
              ]
            : [
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userMessage }
              ];

        var payload = new { model, messages, temperature = 0.2, max_tokens = 512 };

        var client = _httpClientFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var response = await client.PostAsync(
            $"{baseUrl}/chat/completions",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        );

        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            throw new Exception($"router.AI Error {(int)response.StatusCode}: {err}");
        }

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);
        return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "Không có phản hồi.";
    }
    private static string NormalizeApiKey(string? rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey)) return string.Empty;
        var cleaned = rawKey.Trim().Trim('"', '\'');
        if (cleaned.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned["Bearer ".Length..].Trim();
        return cleaned;
    }
}