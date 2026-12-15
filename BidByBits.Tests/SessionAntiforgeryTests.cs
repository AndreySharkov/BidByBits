using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BidByBits.Tests;

/// <summary>
/// Covers the cookie-session MVC flow end to end: register → session login →
/// antiforgery-protected form POST. The API tests authenticate with JWT only,
/// so this flow (session bridge + [Authorize] + antiforgery) had no coverage.
/// </summary>
public class SessionAntiforgeryTests : IClassFixture<BidByBitsWebApplicationFactory>
{
    private readonly BidByBitsWebApplicationFactory _factory;

    public SessionAntiforgeryTests(BidByBitsWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SessionLogin_ThenAntiforgeryFormPost_RendersValidationNot400()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        var email = $"session_{Guid.NewGuid():N}@example.com";

        // 1) Register a user
        var registerPayload = new { DisplayName = "Session User", Email = email, Password = "TestPass1234", Role = "Buyer" };
        var regResponse = await client.PostAsync("/api/auth/register", new StringContent(
            JsonSerializer.Serialize(registerPayload), Encoding.UTF8, "application/json"));
        regResponse.StatusCode.Should().Be(HttpStatusCode.OK, "registration must succeed");

        // 2) GET the login page and pull the antiforgery token out of the form
        var loginPage = await client.GetStringAsync("/Auth/Login");
        var loginToken = ExtractAntiForgeryToken(loginPage);
        loginToken.Should().NotBeNullOrEmpty("the login form must carry an antiforgery token");

        // 3) Session login (establishes the server-side session cookie)
        var loginContent = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = "TestPass1234",
            ["__RequestVerificationToken"] = loginToken,
        });
        var loginResponse = await client.PostAsync("/Auth/Login", loginContent);
        loginResponse.StatusCode.Should().Be(HttpStatusCode.Redirect, "login must redirect on success");

        // 4) The session cookie must authorize MVC pages ([Authorize] via the session bridge)
        var editResponse = await client.GetAsync("/UserProfile/Edit");
        editResponse.StatusCode.Should().Be(HttpStatusCode.OK, "a logged-in session user must reach the Edit page");
        var editPage = await editResponse.Content.ReadAsStringAsync();
        editPage.Should().Contain("Session User", "the Edit page must render the logged-in user's data");

        // 5) POST the antiforgery-protected Update with an invalid (empty) DisplayName.
        //    Expect a re-rendered Edit view (200) with the localized error — not 400.
        var updateContent = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["DisplayName"] = "",
            ["Email"] = $"ok_{Guid.NewGuid():N}@example.com",
            ["__RequestVerificationToken"] = ExtractAntiForgeryToken(editPage),
        });
        var updateResponse = await client.PostAsync("/UserProfile/Update", updateContent);
        var body = await updateResponse.Content.ReadAsStringAsync();
        // Razor HTML-encodes non-ASCII as numeric entities (&#x41F; for "П");
        // decode like a browser would before asserting on the rendered text.
        var decodedBody = WebUtility.HtmlDecode(body);

        updateResponse.StatusCode.Should()
            .Be(HttpStatusCode.OK, $"the antiforgery-protected Update must re-render Edit, got {updateResponse.StatusCode}");
        decodedBody.Should().Contain("Показваното име е задължително", "the localized required-name error must be shown");
        decodedBody.Should().NotContain("The DisplayName field is required.", "framework-default (non-localized) messages must not leak");
    }

    private static string ExtractAntiForgeryToken(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        return match.Success ? match.Groups[1].Value : string.Empty;
    }
}
