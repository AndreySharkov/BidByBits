using BidByBits.Data.Models.Dtos;

namespace BidByBits.Services.Auth;

public interface IAuthService
{
    Task<(bool Success, string? Error, AuthResponseDto? Data)> RegisterAsync(RegisterRequestDto request);
    Task<(bool Success, string? Error, AuthResponseDto? Data)> LoginAsync(LoginRequestDto request);
}
