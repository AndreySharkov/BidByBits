using BidByBits.Models.Dtos;
using BidByBits.Services.Auth;
using Microsoft.AspNetCore.Mvc;

namespace BidByBits.Controllers;

public class AuthController : Controller
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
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

        // Set cookie-based auth for MVC pages
        HttpContext.Session.SetString("UserId", result.Data.UserId.ToString());
        HttpContext.Session.SetString("Email", result.Data.Email);
        HttpContext.Session.SetString("DisplayName", result.Data.DisplayName);
        HttpContext.Session.SetString("JwtToken", result.Data.Token);

        TempData["Success"] = "Logged in successfully!";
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
        HttpContext.Session.SetString("JwtToken", result.Data.Token);

        TempData["Success"] = "Account created! Welcome to BidByBits.";
        return RedirectToAction("Index", "Home");
    }

    // POST: /Auth/Logout
    [HttpPost("Auth/Logout")]
    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        TempData["Success"] = "Logged out successfully.";
        return RedirectToAction("Index", "Home");
    }
}
