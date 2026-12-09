using BidByBits.Data;
using BidByBits.Data.Models;
using BidByBits.Data.Models.Dtos;
using BidByBits.Data.Resources;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace BidByBits.Services.Auth;

public class AuthService : IAuthService
{
    private readonly ApplicationDbContext _db;
    private readonly JwtAuthOptions _jwtOptions;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public AuthService(ApplicationDbContext db, IOptions<JwtAuthOptions> jwtOptions, IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _jwtOptions = jwtOptions.Value;
        _localizer = localizer;
    }

    public async Task<(bool Success, string? Error, AuthResponseDto? Data)> RegisterAsync(RegisterRequestDto request)
    {
        // Validate role
        if (!Enum.TryParse<UserRole>(request.Role, ignoreCase: true, out var role))
            return (false, _localizer["Err_InvalidRole"], null);

        // Check if email already exists
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == request.Email.ToLower()))
            return (false, _localizer["Err_EmailRegistered"], null);

        // Hash password
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        // Create user
        var user = new User
        {
            Email = request.Email.Trim().ToLower(),
            PasswordHash = passwordHash,
            DisplayName = request.DisplayName.Trim(),
            Role = role,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            AverageScore = 0
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        // Generate token
        var token = GenerateJwtToken(user);

        var response = new AuthResponseDto
        {
            UserId = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            Role = user.Role.ToString(),
            Token = token,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtOptions.ExpiryMinutes)
        };

        return (true, null, response);
    }

    public async Task<(bool Success, string? Error, AuthResponseDto? Data)> LoginAsync(LoginRequestDto request)
    {
        // Find user by email
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower());
        if (user is null)
            return (false, _localizer["Err_InvalidCredentials"], null);

        // Verify password
        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return (false, _localizer["Err_InvalidCredentials"], null);

        // Check if account is active
        if (!user.IsActive)
            return (false, _localizer["Err_AccountDeactivated"], null);

        // Generate token
        var token = GenerateJwtToken(user);

        var response = new AuthResponseDto
        {
            UserId = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            Role = user.Role.ToString(),
            Token = token,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtOptions.ExpiryMinutes)
        };

        return (true, null, response);
    }

    private string GenerateJwtToken(User user)
    {
        var key = System.Text.Encoding.UTF8.GetBytes(_jwtOptions.SecretKey);
        var securityKey = new SymmetricSecurityKey(key);
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, user.Id.ToString()),
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Email, user.Email),
            new System.Security.Claims.Claim("DisplayName", user.DisplayName),
            new System.Security.Claims.Claim("Role", user.Role.ToString())
        };

        var tokenDescriptor = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtOptions.ExpiryMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
    }
}
