namespace Wigo.ViewModels;

using System.ComponentModel.DataAnnotations;

public class TrackingPortalViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập mã theo dõi.")]
    [StringLength(128, ErrorMessage = "Mã theo dõi không được quá 128 ký tự.")]
    public string Token { get; set; } = string.Empty;

    public string? ProjectName { get; set; }
    public string? ProjectDescription { get; set; }
    public decimal ProjectBudget { get; set; }
    public List<PublicExpenseViewModel> Expenses { get; set; } = new();
    public bool TokenFound { get; set; }
    public string? ErrorMessage { get; set; }
}