namespace Wigo.ViewModels;

using System.ComponentModel.DataAnnotations;
using Wigo.Models.Enums;

public class ProjectDetailsViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Budget { get; set; }
    public ProjectStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string CreatedDateFormatted { get; set; } = string.Empty;
    public decimal UsedBudget { get; set; }
    public decimal RemainingBudget => Budget - UsedBudget;
    public double ProgressPercent => Budget > 0 ? (double)(UsedBudget / Budget * 100) : 0;
    public List<PublicExpenseViewModel> Expenses { get; set; } = new();
    public string? TrackingToken { get; set; }
    public bool HasTrackingToken => !string.IsNullOrEmpty(TrackingToken);
}

public class PublicExpenseViewModel
{
    public int Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "VNĐ";
    public string StatusLabel { get; set; } = string.Empty;
    public string CreatedDateFormatted { get; set; } = string.Empty;
}