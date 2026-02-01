using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MoviePickerApp.Tests.Infrastructure;

/// <summary>
/// Test authentication handler that accepts any request with a test token.
/// Used for integration tests to bypass real authentication.
/// </summary>
public class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string AuthenticationScheme = "Test";

    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // For SignalR WebSocket connections, the token comes via query string
        string? token = Request.Query["access_token"];
        
        // For regular HTTP requests, check the Authorization header
        if (string.IsNullOrEmpty(token))
        {
            var authHeader = Request.Headers.Authorization.ToString();
            if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("test-token-"))
            {
                token = authHeader;
            }
        }
        
        if (string.IsNullOrEmpty(token) || !token.StartsWith("test-token-"))
        {
            Logger.LogInformation("Test was not authenticated. Failure message: No test token provided");
            return Task.FromResult(AuthenticateResult.Fail("No test token provided"));
        }

        // Extract userId from "test-token-{userId}" format
        var userId = token.Replace("test-token-", "");
        
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, $"TestUser_{userId}"),
            new Claim("sub", userId) // SignalR uses "sub" claim for Context.UserIdentifier
        };

        var identity = new ClaimsIdentity(claims, AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, AuthenticationScheme);

        Logger.LogInformation("Test authentication successful for userId: {UserId}", userId);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
