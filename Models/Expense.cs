namespace Wigo.Models;

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Wigo.Models.Enums;

public class Expense
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int ProjectId { get; set; }

    [ForeignKey("ProjectId")]
    public virtual Project Project { get; set; } = null!;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [Column(TypeName = "nchar(3)")]
    public string Currency { get; set; } = "VNĐ";

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(200)]
    public string? ReceiptUrl { get; set; }
    [StringLength(100)]
    public string? DocumentType { get; set; } = "Hóa đơn / biên nhận";

    [Column(TypeName = "nvarchar(MAX)")]
    public string? OcrData { get; set; }

    [Required]
    public ExpenseStatus Status { get; set; }

    [Required]
    public DateTime CreatedDate { get; set; }

    [ForeignKey("CreatedByUserId")]
    public string? CreatedByUserId { get; set; }

    public virtual User? CreatedByUser { get; set; }
}