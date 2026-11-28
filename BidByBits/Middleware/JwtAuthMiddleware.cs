using System.Linq;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace BidByBits.Middleware;

public class JwtAuthMiddleware
{
    private readonly RequestDelegate _next;

    public JwtAuthMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        // Try Authorization header first (Bearer token from API-style calls)
        var authHeader = context.Request.Headers["Authorization"].ToString();
        string? userId = null;
        string? displayName = null;
        string? email = null;

        if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authHeader.Substring(7);
            // Try to validate JWT and extract claims
            try
            {
                var tokenHandler = new JwtSecurityTokenHandler();
                var jwt = tokenHandler.ReadJwtToken(token);
                userId = jwt.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier || c.Type == "userId")?.Value;
                displayName = jwt.Claims.FirstOrDefault(c => c.Type == "displayName" || c.Type == ClaimTypes.GivenName)?.Value;
                email = jwt.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
            }
            catch { /* token invalid, fall through to cookie */ }
        }

        // Fall back to X-User-Id header (set by JS)
        if (userId == null && context.Request.Headers.TryGetValue("X-User-Id", out var userIdHeader))
        {
            userId = userIdHeader;
        }

        // Fall back to cookie
        if (userId == null && context.Request.Cookies.TryGetValue("bidbybits_userid", out var cookieUserId))
        {
            userId = cookieUserId;
        }
        if (displayName == null && context.Request.Cookies.TryGetValue("bidbybits_displayname", out var cookieName))
        {
            displayName = cookieName;
        }

        // Set up User principal if we have a user ID
        if (!string.IsNullOrEmpty(userId) && int.TryParse(userId, out var id))
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, id.ToString()),
            };
            if (!string.IsNullOrEmpty(displayName))
                claims.Add(new Claim(ClaimTypes.GivenName, displayName));
            if (!string.IsNullOrEmpty(email))
                claims.Add(new Claim(ClaimTypes.Email, email));

            context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "JwtAuth"));
        }

        await _next(context);
    }
}

public static class JwtAuthMiddlewareExtensions
{
    public static IApplicationBuilder UseJwtAuth(this IApplicationBuilder app)
        => app.UseMiddleware<JwtAuthMiddleware>();
}
