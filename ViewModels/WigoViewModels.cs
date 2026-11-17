using Wigo.Models.Enums;

namespace Wigo.ViewModels;

// View models for the screens ported from the tranbaoanh app.
// Shapes follow lib/demo-types.ts so the Razor views can mirror the React components 1:1.

public class WigoCategory
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public decimal Spent { get; set; }
    public string Color { get; set; } = "#5f31a8";
    public int Percent => Total > 0 ? (int)Math.Round(Spent / Total * 100) : 0;
}

public class WigoFundingSource
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal Spent { get; set; }
}

public record WigoImpact(string Icon, string Value, string Label);

public class WigoProject
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Organization { get; set; } = "Nhóm Nắng Ấm";
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public DateTime CreatedDate { get; set; }
    public decimal Budget { get; set; }
    public decimal Received { get; set; }
    public decimal Spent { get; set; }
    /// <summary>"active" | "preparing" | "archived"</summary>
    public string Status { get; set; } = "active";
    public ProjectStatus RawStatus { get; set; }
    public bool PublicEnabled { get; set; }
    public bool SubmissionsOpen { get; set; }
    public int PendingCount { get; set; }
    public int NeedsMoreCount { get; set; }
    public int UnresolvedCount => PendingCount + NeedsMoreCount;
    public int RecordedCount { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public string? Location { get; set; }
    public string? ImpactNote { get; set; }
    public List<WigoImpact> Impact { get; set; } = new();
    public List<WigoCategory> Categories { get; set; } = new();
    public List<WigoFundingSource> FundingSources { get; set; } = new();

    public bool IsArchived => Status == "archived";
    public string StartText => StartDate?.ToString("dd/MM/yyyy") ?? CreatedDate.ToString("dd/MM/yyyy");
    public string EndText => EndDate?.ToString("dd/MM/yyyy") ?? "—";
    public string Period => $"{StartText} — {EndText}";
    public string ArchivedText => ArchivedAt?.ToString("dd/MM/yyyy") ?? EndText;
    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
}

public record WigoExpenseItem(string Name, int Quantity, decimal UnitPrice)
{
    public decimal Total => Quantity * UnitPrice;
}

public class WigoExpense
{
    public int Id { get; set; }
    public string Code => $"UII-{Id:D4}";
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Submitter { get; set; } = string.Empty;
    public string Payer { get; set; } = string.Empty;
    /// <summary>Always positive (the React app keeps sign in <see cref="IsIncome"/>).</summary>
    public decimal Amount { get; set; }
    public bool IsIncome { get; set; }
    public DateTime TransactionDate { get; set; }
    public DateTime SubmittedAt { get; set; }
    public string Category { get; set; } = string.Empty;
    public string FundingSource { get; set; } = string.Empty;
    public string Vendor { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public ExpenseStatus Status { get; set; }
    /// <summary>transfer | invoice | ecommerce | invoice_pdf</summary>
    public List<string> Evidence { get; set; } = new();
    public List<string> EvidenceUrls { get; set; } = new();
    public List<WigoExpenseItem> Items { get; set; } = new();
    public string? Note { get; set; }
    /// <summary>none | duplicate | budget | category | missing</summary>
    public string Risk { get; set; } = "none";
    public string? TrackingToken { get; set; }

    public string Date => TransactionDate.ToString("dd/MM/yyyy");
    public string ShortDate => TransactionDate.ToString("dd/MM");
    public string Time => TransactionDate.ToString("HH:mm");
    public string SubmittedText => SubmittedAt.ToString("dd/MM/yyyy · HH:mm");
    public bool IsUnresolved => Status == ExpenseStatus.Pending || Status == ExpenseStatus.NeedsMore;
    public string TypeLabel => IsIncome ? "khoản thu" : "khoản chi";
}

public class WigoOrganizationVm
{
    public List<WigoProject> Projects { get; set; } = new();
    public decimal Received { get; set; }
    public decimal Spent { get; set; }
    public int Pending { get; set; }
    public int Recorded { get; set; }
    public int NeedsMore { get; set; }
    public int FundingSourceCount { get; set; }
    public int ProjectsWithPending { get; set; }
    public int OldestPendingDays { get; set; }
    public int? FirstUnresolvedExpenseId { get; set; }
    public int EvidenceCompletePercent { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class WigoProjectPageVm
{
    public WigoProject Project { get; set; } = new();
    public List<WigoExpense> Expenses { get; set; } = new();
    public DateTime UpdatedAt { get; set; }
}

public class WigoExpensePageVm
{
    public WigoProject Project { get; set; } = new();
    public WigoExpense Expense { get; set; } = new();
}

public class WigoMemberBillsVm
{
    public WigoProject Project { get; set; } = new();
    public string MemberName { get; set; } = string.Empty;
    public List<WigoExpense> Expenses { get; set; } = new();
}

public class WigoPublicOrganizationVm
{
    public string OrganizationName { get; set; } = "Nhóm Nắng Ấm";
    public string Slug { get; set; } = "nhomnangam";
    public int Streak { get; set; }
    public string Year { get; set; } = "all";
    public string Source { get; set; } = "all";
    public List<string> Years { get; set; } = new();
    public List<string> Sources { get; set; } = new();
    public List<WigoProject> Projects { get; set; } = new();
    public decimal Received { get; set; }
    public decimal Spent { get; set; }
    public decimal ReceivedFor(WigoProject p) => Source == "all" ? p.Received : p.FundingSources.FirstOrDefault(f => f.Name == Source)?.Amount ?? 0;
    public decimal SpentFor(WigoProject p) => Source == "all" ? p.Spent : p.FundingSources.FirstOrDefault(f => f.Name == Source)?.Spent ?? 0;
}

public class WigoCreateProjectInput
{
    public string Name { get; set; } = string.Empty;
    public decimal Budget { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class WigoEditProjectInput
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
}

public class WigoSubmitInput
{
    public int ProjectId { get; set; }
    public string TransactionType { get; set; } = "chi";
    public string? SubmitterName { get; set; }
    public string? PayerName { get; set; }
    public string? Activity { get; set; }
    public string? Purpose { get; set; }
    public string? Vendor { get; set; }
    public string? TransactionDate { get; set; }
    public string? TransactionTime { get; set; }
    public string? Amount { get; set; }
    public string? InvoiceNumber { get; set; }
    public string? Category { get; set; }
    public string? FundingSource { get; set; }
    public string? ItemsJson { get; set; }
    public List<IFormFile>? TransferFiles { get; set; }
    public List<IFormFile>? InvoiceFiles { get; set; }
}
