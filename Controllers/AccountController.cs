using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wigo.Models;
using Wigo.ViewModels;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace Wigo.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<User> _userManager;
    private readonly SignInManager<User> _signInManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public AccountController(UserManager<User> userManager, SignInManager<User> signInManager, RoleManager<IdentityRole> roleManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _roleManager = roleManager;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string returnUrl = "/")
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, string returnUrl = "/")
    {
        if (!ModelState.IsValid)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);

        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);
            return RedirectToAction("Index", "Home");
        }

        if (result.IsNotAllowed)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản chưa được kích hoạt hoặc chưa được phép đăng nhập.");
        }
        else if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản của bạn tạm thời bị khóa.");
        }
        else
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không chính xác.");
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(model);
    }

    [Route("Account/Logout")]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register()
    {
        return View(new RegisterViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = new User
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            if (!await _roleManager.RoleExistsAsync(model.Role))
            {
                await _roleManager.CreateAsync(new IdentityRole(model.Role));
            }

            await _userManager.AddToRoleAsync(user, model.Role);
            await _signInManager.SignInAsync(user, isPersistent: false);
            return RedirectToAction("Index", "Expenses");
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError(string.Empty, error.Description);

        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult MemberLogin()
    {
        return View(new MemberLoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MemberLogin(MemberLoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        // Chuẩn hóa số điện thoại (xóa khoảng trắng và dấu gạch)
        var cleanPhone = model.PhoneNumber?.Replace(" ", "").Replace("-", "").Trim();

        var existingUser = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == cleanPhone || u.PhoneNumber == model.PhoneNumber);

        if (existingUser != null)
        {
            if (!string.IsNullOrEmpty(model.FullName) && string.IsNullOrEmpty(existingUser.FullName))
            {
                existingUser.FullName = model.FullName;
                await _userManager.UpdateAsync(existingUser);
            }
            if (!await _userManager.IsInRoleAsync(existingUser, "Member"))
                await _userManager.AddToRoleAsync(existingUser, "Member");
            // Đăng nhập hợp lệ thông qua SignInManager của ASP.NET Core Identity
            await _signInManager.SignInAsync(existingUser, isPersistent: false);
            return RedirectToAction("Create", "Expenses");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(model.FullName))
            {
                model.IsNewUser = true;
                ModelState.AddModelError("FullName", "Vui lòng cho WIGO biết tên của bạn để tiếp tục.");
                return View(model);
            }
            else
            {
                var newUser = new User
                {
                    UserName = cleanPhone,
                    PhoneNumber = cleanPhone,
                    FullName = model.FullName,
                    EmailConfirmed = true
                };

                var result = await _userManager.CreateAsync(newUser, Guid.NewGuid().ToString() + "Aa1@");

                if (result.Succeeded)
                {
                    await _userManager.AddToRoleAsync(newUser, "Member");
                    await _signInManager.SignInAsync(newUser, isPersistent: false);
                    return RedirectToAction("Create", "Expenses");
                }
                await _userManager.AddToRoleAsync(newUser, "Member");

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }
        }
    }
    private async Task SignInMemberAsync(string phone, string name)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, name),
            new Claim(ClaimTypes.MobilePhone, phone),
            new Claim(ClaimTypes.Role, "ProjectMember")
        };

        var claimsIdentity = new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme);
        await HttpContext.SignInAsync(IdentityConstants.ApplicationScheme, new ClaimsPrincipal(claimsIdentity));
    }


}