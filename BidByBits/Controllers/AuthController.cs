using BidByBits.Data.Models.Dtos;
using BidByBits.Data.Resources;
using BidByBits.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace BidByBits.Controllers;

public class AuthController : Controller
{
    private readonly IAuthService _authService;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public AuthController(IAuthService authService, IStringLocalizer<SharedResource> localizer)
    {
        _authService = authService;
        _localizer = localizer;
    }

    // GET: /Auth/Login (Razor view)
    [HttpGet("Auth/Login")]
    public IActionResult Login() => View();

    // POST: /Auth/Login
    [HttpPost("Auth/Login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginRequestDto request)
    {
        if (!ModelState.IsValid)
            return View(request);

        var result = await _authService.LoginAsync(request);

        if (!result.Success)
        {
            TempData["Error"] = result.Error;
            return View(request);
        }

        // Set session-based auth for MVC pages
        HttpContext.Session.SetString("UserId", result.Data.UserId.ToString());
        HttpContext.Session.SetString("Email", result.Data.Email);
        HttpContext.Session.SetString("DisplayName", result.Data.DisplayName);

        TempData["Success"] = _localizer["Msg_LoggedIn"].Value;
        return RedirectToAction("Index", "Home");
    }

    // GET: /Auth/Register (Razor view)
    [HttpGet("Auth/Register")]
    public IActionResult Register() => View();

    // POST: /Auth/Register
    [HttpPost("Auth/Register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterRequestDto request)
    {
        if (!ModelState.IsValid)
            return View(request);

        var result = await _authService.RegisterAsync(request);

        if (!result.Success)
        {
            TempData["Error"] = result.Error;
            return View(request);
        }

        // Auto-login after registration
        HttpContext.Session.SetString("UserId", result.Data.UserId.ToString());
        HttpContext.Session.SetString("Email", result.Data.Email);
        HttpContext.Session.SetString("DisplayName", result.Data.DisplayName);

        TempData["Success"] = _localizer["Msg_AccountCreated"].Value;
        return RedirectToAction("Index", "Home");
    }

    // GET: /Auth/ForgotPassword
    [HttpGet("Auth/ForgotPassword")]
    public IActionResult ForgotPassword() => View();

    // POST: /Auth/Logout
    [HttpPost("Auth/Logout")]
    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        TempData["Success"] = _localizer["Msg_LoggedOut"].Value;
        return RedirectToAction("Index", "Home");
    }
}
