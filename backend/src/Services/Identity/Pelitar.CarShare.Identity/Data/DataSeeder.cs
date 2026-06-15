using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Pelitar.CarShare.Identity.Data;

/// <summary>
/// Dev-time bootstrap: applies migrations, seeds an admin role + user, the API
/// scopes, and the two OIDC clients (web BFF + mobile app). Idempotent.
/// </summary>
public sealed class DataSeeder(IServiceProvider services) : IHostedService
{
    public const string WebBffClientId = "web-bff";
    public const string WebBffClientSecret = "web-bff-secret";   // dev only
    public const string MobileClientId = "mobile-app";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        await sp.GetRequiredService<AuthDbContext>().Database.MigrateAsync(cancellationToken);

        await SeedUserAsync(sp);
        await SeedScopesAsync(sp, cancellationToken);
        await SeedClientsAsync(sp, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static async Task SeedUserAsync(IServiceProvider sp)
    {
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roleManager.RoleExistsAsync("admin"))
            await roleManager.CreateAsync(new IdentityRole<Guid>("admin"));

        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        const string email = "admin@pelitar.local";
        if (await userManager.FindByEmailAsync(email) is null)
        {
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "Pelitar Admin",
            };
            await userManager.CreateAsync(user, "Passw0rd!");
            await userManager.AddToRoleAsync(user, "admin");
        }
    }

    private static async Task SeedScopesAsync(IServiceProvider sp, CancellationToken ct)
    {
        var scopeManager = sp.GetRequiredService<IOpenIddictScopeManager>();

        foreach (var (name, display) in new[] { ("fleet", "Fleet API"), ("fleetcapacity", "Fleet Capacity API") })
        {
            if (await scopeManager.FindByNameAsync(name, ct) is null)
            {
                await scopeManager.CreateAsync(new OpenIddictScopeDescriptor
                {
                    Name = name,
                    DisplayName = display,
                    Resources = { $"{name}-api" },
                }, ct);
            }
        }
    }

    private static async Task SeedClientsAsync(IServiceProvider sp, CancellationToken ct)
    {
        var manager = sp.GetRequiredService<IOpenIddictApplicationManager>();

        if (await manager.FindByClientIdAsync(WebBffClientId, ct) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = WebBffClientId,
                ClientSecret = WebBffClientSecret,
                ClientType = ClientTypes.Confidential,
                ConsentType = ConsentTypes.Implicit,
                DisplayName = "Car Share Web BFF",
                RedirectUris = { new Uri("https://localhost:7000/signin-oidc") },
                PostLogoutRedirectUris = { new Uri("https://localhost:7000/signout-callback-oidc") },
                Permissions =
                {
                    Permissions.Endpoints.Authorization,
                    Permissions.Endpoints.Token,
                    Permissions.Endpoints.EndSession,
                    Permissions.GrantTypes.AuthorizationCode,
                    Permissions.GrantTypes.RefreshToken,
                    Permissions.ResponseTypes.Code,
                    Permissions.Scopes.Email,
                    Permissions.Scopes.Profile,
                    Permissions.Scopes.Roles,
                    Permissions.Prefixes.Scope + "fleet",
                    Permissions.Prefixes.Scope + "fleetcapacity",
                },
            }, ct);
        }

        if (await manager.FindByClientIdAsync(MobileClientId, ct) is null)
        {
            await manager.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = MobileClientId,
                ClientType = ClientTypes.Public,
                ConsentType = ConsentTypes.Implicit,
                DisplayName = "Car Share Mobile App",
                RedirectUris =
                {
                    new Uri("pelitarcarshare://callback"),
                    new Uri("http://localhost:8081/callback"),
                },
                PostLogoutRedirectUris = { new Uri("pelitarcarshare://logout") },
                Permissions =
                {
                    Permissions.Endpoints.Authorization,
                    Permissions.Endpoints.Token,
                    Permissions.Endpoints.EndSession,
                    Permissions.GrantTypes.AuthorizationCode,
                    Permissions.GrantTypes.RefreshToken,
                    Permissions.ResponseTypes.Code,
                    Permissions.Scopes.Email,
                    Permissions.Scopes.Profile,
                    Permissions.Scopes.Roles,
                    Permissions.Prefixes.Scope + "fleet",
                    Permissions.Prefixes.Scope + "fleetcapacity",
                },
                Requirements = { Requirements.Features.ProofKeyForCodeExchange },
            }, ct);
        }
    }
}
