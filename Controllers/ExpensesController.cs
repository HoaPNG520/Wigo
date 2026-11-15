using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wigo.Models.Enums;
using Wigo.Services;
using Wigo.ViewModels;

namespace Wigo.Controllers;

[Authorize]
public class ExpensesController : Controller
{
    private readonly IExpenseService _expenseService;
    private readonly IRouterAiService _routerAiService;

    public ExpensesController(IExpenseService expenseService, IRouterAiService routerAiService)
    {
        _expenseService = expenseService;
        _routerAiService = routerAiService;
    }

    [HttpGet]
    [Authorize(Roles = "FinanceLead,Admin")]
    public async Task<IActionResult> Index(int? projectId, ExpenseStatus? status, string? type)
    {
        var vm = await _expenseService.GetExpensesAsync(projectId, status, type);
        ViewData["CurrentType"] = type;
        ViewData["CurrentStatus"] = status;
        ViewData["CurrentProjectId"] = projectId;
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> MyExpenses()
    {
        var vm = await _expenseService.GetExpensesAsync(null, null, null);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewData["Projects"] = await _expenseService.GetProjectsForDropdownAsync();
        return View(new ExpenseCreateViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExtractOcr(IFormFile? file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { success = false, message = "Vui lòng chọn ít nhất một chứng từ." });

        var result = await _routerAiService.ExtractReceiptAsync(file);
        return Ok(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ExpenseCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Projects"] = await _expenseService.GetProjectsForDropdownAsync();
            return View(model);
        }

        var (success, errorMessage) = await _expenseService.CreateExpenseWithValidationAsync(model);
        if (!success)
        {
            ModelState.AddModelError(string.Empty, errorMessage ?? "Không thể lưu giao dịch.");
            ViewData["Projects"] = await _expenseService.GetProjectsForDropdownAsync();
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã gửi giao dịch thành công! Chứng từ đang chờ người phụ trách duyệt.";
        return RedirectToAction(nameof(MyExpenses));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int? id)
    {
        var vm = await _expenseService.GetExpenseDetailsAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpGet]
    [Authorize(Roles = "FinanceLead,Admin")]
    public async Task<IActionResult> Edit(int? id)
    {
        var result = await _expenseService.GetExpenseForEditAsync(id);
        if (result == null) return NotFound();
        (ExpenseEditViewModel vm, List<object> projects)? tuple = result;
        if (tuple.HasValue)
        {
            ViewData["Projects"] = tuple.Value.projects;
            return View(tuple.Value.vm);
        }
        return NotFound();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "FinanceLead,Admin")]
    public async Task<IActionResult> Edit(int id, ExpenseEditViewModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            ViewData["Projects"] = await _expenseService.GetProjectsForDropdownAsync();
            return View(model);
        }
        if (await _expenseService.UpdateExpenseAsync(id, model)) return RedirectToAction(nameof(Index));
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "FinanceLead,Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        if (await _expenseService.DeleteExpenseAsync(id)) return RedirectToAction(nameof(Index));
        return NotFound();
    }

    [HttpGet]
    [Authorize(Roles = "FinanceLead,Admin")]
    public async Task<IActionResult> Review(int? id)
    {
        var vm = await _expenseService.GetExpenseForReviewAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "FinanceLead,Admin")]
    public async Task<IActionResult> Review(int id, ExpenseReviewViewModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid) return View(model);
        if (await _expenseService.UpdateExpenseStatusAsync(id, model)) return RedirectToAction(nameof(Index));
        return View(model);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExtractOcrBatch(List<IFormFile>? files)
    {
        if (files == null || files.Count == 0)
            return BadRequest(new { success = false, message = "Vui lòng chọn ít nhất một chứng từ." });

        var results = await _routerAiService.ExtractReceiptBatchAsync(files);
        return Ok(new { success = true, items = results });
    }
}