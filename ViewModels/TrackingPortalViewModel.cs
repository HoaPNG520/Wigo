using System;
using System.Collections.Generic;
using Wigo.Models.Enums;

namespace Wigo.ViewModels;

public class TrackingPortalViewModel
{
    public string Token { get; set; } = string.Empty;
    public bool TokenFound { get; set; }
    public string? ErrorMessage { get; set; }

    // Thông tin dự án
    public string ProjectName { get; set; } = string.Empty;
    public string? ProjectDescription { get; set; }
    public decimal ProjectBudget { get; set; }

    // Thêm 3 thuộc tính mới này cho trang Tổng quan
    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }
    public List<ExpenseItemViewModel> RecentTransactions { get; set; } = new();

    // Giao dịch cụ thể được gắn với Token
    public PublicExpenseViewModel? Expense { get; set; }

    // Danh sách toàn bộ giao dịch công khai của dự án
    public List<PublicExpenseViewModel> Expenses { get; set; } = new();
}

public class PublicExpenseViewModel
{
    public int Id { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "VNĐ";

    public ExpenseStatus Status { get; set; }

    public DateTime CreatedDate { get; set; }
    public string? ReceiptUrl { get; set; }

    // Helpers cho View
    // public string CreatedDateFormatted { get; set; } = string.Empty;
    // public string StatusLabel { get; set; } = string.Empty;
    public string CreatedDateFormatted => CreatedDate.ToString("dd/MM/yyyy");

    public string StatusLabel => Status switch
    {
        ExpenseStatus.Pending => "Chờ duyệt",
        ExpenseStatus.NeedsMore => "Cần bổ sung",
        ExpenseStatus.Recorded => "Đã ghi nhận",
        ExpenseStatus.Rejected => "Từ chối",
        _ => "Không xác định"
    };
}