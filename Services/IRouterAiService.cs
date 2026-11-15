namespace Wigo.Services;

public record OcrExtractionResult(
    bool Success,
    bool IsFallback,
    string? MerchantName,
    string? TransactionDate,
    decimal? TotalAmount,
    string? SuggestedDescription,
    string? SuggestedType,
    string? Message
);

public interface IRouterAiService
{
    Task<OcrExtractionResult> ExtractReceiptAsync(IFormFile file);
    Task<string> AskWigoAsync(string userMessage, string? imageBase64 = null, int? projectId = null);
}