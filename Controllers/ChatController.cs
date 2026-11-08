using Microsoft.AspNetCore.Mvc;

namespace Wigo.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ChatController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { error = "Tin nhắn không được để trống." });

        /* 
         * [TÍCH HỢP LLM TẠI ĐÂY] 
         * Bạn có thể sử dụng HttpClient để gọi tới NVIDIA NIM API endpoint 
         * (ví dụ: Nemotron 3 Ultra hoặc DeepSeek V4.1) tại đây bằng chuẩn OpenAI format.
         */

        // Giả lập delay của LLM
        await Task.Delay(800);

        var reply = $"WIGO Assistant: Tôi đã nhận được câu hỏi \"{request.Message}\". Tính năng kết nối với NVIDIA NIM LLM đang sẵn sàng chờ bạn cấu hình backend!";

        return Ok(new { reply });
    }
}

public class ChatRequest
{
    public string Message { get; set; } = string.Empty;
}