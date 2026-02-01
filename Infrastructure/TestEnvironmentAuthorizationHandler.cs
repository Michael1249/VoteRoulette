using Microsoft.AspNetCore.Authorization;

namespace MoviePickerApp.Infrastructure;

/// <summary>
/// Authorization handler that always succeeds in Test environment.
/// Allows integration tests to run without authentication while keeping production secure.
/// </summary>
public class TestEnvironmentAuthorizationHandler : IAuthorizationHandler
{
    private readonly IWebHostEnvironment _environment;

    public TestEnvironmentAuthorizationHandler(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public Task HandleAsync(AuthorizationHandlerContext context)
    {
        // In Test environment, automatically succeed all requirements
        if (_environment.EnvironmentName == "Test")
        {
            foreach (var requirement in context.PendingRequirements.ToList())
            {
                context.Succeed(requirement);
            }
        }

        return Task.CompletedTask;
    }
}
