using Microsoft.AspNetCore.Identity;

namespace Forum.Identity.Api.Auth;

// Development only: the accounts the demo signs in with (the five-reporter demo needs six).
// They all share one known password. Existing accounts are left as they are.
// Settings: Identity:DemoUsers:Emails[], Identity:DemoUsers:Password.
public sealed class DemoUserSeeder(IServiceProvider services, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var section = configuration.GetSection("Identity:DemoUsers");
        var emails = section.GetSection("Emails").Get<string[]>() ?? [];
        if (emails.Length == 0)
        {
            return;
        }

        var password = section["Password"]
            ?? throw new InvalidOperationException("Identity:DemoUsers:Password not configured.");

        await using var scope = services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        foreach (var email in emails)
        {
            if (await userManager.FindByEmailAsync(email) is not null)
            {
                continue;
            }

            var result = await userManager.CreateAsync(new IdentityUser { UserName = email, Email = email }, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Seeding {email} failed: {string.Join(" ", result.Errors.Select(e => e.Description))}"
                );
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
