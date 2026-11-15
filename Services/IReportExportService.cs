using Wigo.Models.Enums;

namespace Wigo.Services;

public interface IReportExportService
{
    Task<byte[]> GenerateExcelReportAsync(int? projectId, ExpenseStatus? status, string? type);
    Task<byte[]> GeneratePdfReportAsync(int? projectId, bool onlyRecorded = false);
}