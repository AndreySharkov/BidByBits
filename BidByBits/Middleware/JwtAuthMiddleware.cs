using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace BidByBits.Middleware;

/// <summary>
/// Bridges the JWT Bearer authentication result into the MVC pipeline so that
/// [Authorize] and User claims work for API-style calls made with an
/// Authorization: Bearer header.
///
/// Security notes:
/// - The token is validated by the JwtBearer handler (signature, issuer,
///   audience, lifetime). Nothing is accepted without a valid signature.
/// - There is deliberately NO fallback to client-supplied identity headers
///   (X-User-Id) or cookies: those are attacker-controlled and would allow
///   full account impersonation.
/// </summary>
public class JwtAuthMiddleware
{
    private readonly RequestDelegate _next;

    public JwtAuthMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        // Only attempt the JWT flow when there is actually a bearer token and
        // the request is not already authenticated (e.g. by the session cookie).
        var hasBearer = context.Request.Headers.Authorization
            .ToString()
            .StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);

        if (hasBearer)
        {
            if (context.User.Identity?.IsAuthenticated != true)
            {
                var result = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
                if (result.Succeeded)
                {
                    context.User = result.Principal!;
                }
                else
                {
                    // Invalid/expired token: make sure no identity leaks through.
                    context.User = new ClaimsPrincipal(new ClaimsIdentity());
                }
            }
        }
        else if (context.User.Identity?.IsAuthenticated != true)
        {
            // Bridge the server-side session into the MVC pipeline so that
            // [Authorize] works for cookie-authenticated users. The session is
            // written by AuthController on login and stored server-side, so it
            // cannot be forged the way the removed X-User-Id header /
            // bidbybits_userid cookie fallbacks could.
            var sessionUserId = context.Session.GetString("UserId");
            if (!string.IsNullOrEmpty(sessionUserId))
            {
                var claims = new List<Claim>
                {
                    new(ClaimTypes.NameIdentifier, sessionUserId),
                };
                var displayName = context.Session.GetString("DisplayName");
                if (!string.IsNullOrEmpty(displayName))
                    claims.Add(new Claim(ClaimTypes.GivenName, displayName));
                var email = context.Session.GetString("Email");
                if (!string.IsNullOrEmpty(email))
                    claims.Add(new Claim(ClaimTypes.Email, email));

                context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Session"));
            }
        }

        await _next(context);
    }
}

public static class JwtAuthMiddlewareExtensions
{
    public static IApplicationBuilder UseJwtAuth(this IApplicationBuilder app)
        => app.UseMiddleware<JwtAuthMiddleware>();
}
