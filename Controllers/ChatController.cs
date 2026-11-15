using Microsoft.AspNetCore.Mvc;
using Wigo.Services;

namespace Wigo.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ChatController : ControllerBase
{
    private readonly IRouterAiService _aiService;

    public ChatController(IRouterAiService aiService)
    {
        _aiService = aiService;
    }

    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message) && string.IsNullOrWhiteSpace(request.ImageBase64))
            return BadRequest(new { error = "Yêu cầu không được để trống." });

        try
        {
            var reply = await _aiService.AskWigoAsync(request.Message, request.ImageBase64);
            return Ok(new { reply });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { reply = "Sự cố kết nối router.AI: " + ex.Message });
        }
    }
}

public class ChatRequest
{
    public string Message { get; set; } = string.Empty;
    public string? ImageBase64 { get; set; }
}