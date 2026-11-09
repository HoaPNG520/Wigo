namespace Wigo.ViewModels;

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Wigo.Models.Enums;

public class ExpenseCreateViewModel
{
    [Required]
    public int ProjectId { get; set; }

    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Số tiền phải lớn hơn 0.")]
    public decimal Amount { get; set; }

    [Required]
    [StringLength(3)]
    public string Currency { get; set; } = "VNĐ";

    [Required]
    [StringLength(500)]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng chọn loại chứng từ.")]
    public string DocumentType { get; set; } = "Hóa đơn / biên nhận";

    [Required(ErrorMessage = "Vui lòng tải lên ảnh chứng từ.")]
    public IFormFile ReceiptFile { get; set; }

    [Required]
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Pending;
}