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

    public ExpensesController(IExpenseService expenseService)
    {
        _expenseService = expenseService;
    }
    [HttpGet]
    public async Task<IActionResult> Index(int? projectId, ExpenseStatus? status, string? type)
    {
        var vm = await _expenseService.GetExpensesAsync(projectId, status, type);
        ViewData["CurrentType"] = type;
        ViewData["CurrentStatus"] = status;
        ViewData["CurrentProjectId"] = projectId;
        return View(vm);
    }
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var projects = await _expenseService.GetProjectsForDropdownAsync();
        ViewData["Projects"] = projects;
        return View(new ExpenseCreateViewModel());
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

        if (await _expenseService.CreateExpenseAsync(model))
        {
            // Trả về trang Create để nộp tiếp chứng từ khác
            return RedirectToAction(nameof(Create));
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int? id)
    {
        var vm = await _expenseService.GetExpenseDetailsAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpGet]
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
    public async Task<IActionResult> Delete(int id)
    {
        if (await _expenseService.DeleteExpenseAsync(id)) return RedirectToAction(nameof(Index));
        return NotFound();
    }

    [HttpGet]
    public async Task<IActionResult> Review(int? id)
    {
        var vm = await _expenseService.GetExpenseForReviewAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, ExpenseReviewViewModel model)
    {
        if (id != model.Id) return NotFound();

        if (!ModelState.IsValid) return View(model);

        if (await _expenseService.UpdateExpenseStatusAsync(id, model)) return RedirectToAction(nameof(Index));
        return View(model);
    }
}