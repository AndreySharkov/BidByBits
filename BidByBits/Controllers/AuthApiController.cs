using BidByBits.Data.Models.Dtos;
using BidByBits.Services.Auth;
using Microsoft.AspNetCore.Mvc;

namespace BidByBits.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthApiController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthApiController(IAuthService authService)
    {
        _authService = authService;
    }

    // POST: /api/auth/register
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequestDto request)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { error = "Validation failed.", details = GetModelErrors() });

        var result = await _authService.RegisterAsync(request);

        if (!result.Success)
            return BadRequest(new { error = result.Error });

        return Ok(result.Data);
    }

    // POST: /api/auth/login
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { error = "Validation failed.", details = GetModelErrors() });

        var result = await _authService.LoginAsync(request);

        if (!result.Success)
            return Unauthorized(new { error = result.Error });

        return Ok(result.Data);
    }

    private Dictionary<string, string[]> GetModelErrors()
        => ModelState.Where(ms => ms.Value.Errors.Count > 0)
                     .ToDictionary(
                         kvp => kvp.Key,
                         kvp => kvp.Value.Errors.Select(e => e.ErrorMessage).ToArray());
}
