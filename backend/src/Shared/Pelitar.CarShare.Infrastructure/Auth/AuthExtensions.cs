using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pelitar.CarShare.Infrastructure.Auth;

public static class AuthExtensions
{
    /// <summary>
    /// Configures a downstream service as a resource server that validates JWT
    /// access tokens issued by the Identity/OpenIddict authority. Reads
    /// <c>Authentication:Authority</c>, <c>Authentication:Audience</c> and
    /// (dev) <c>Authentication:RequireHttpsMetadata</c>.
    /// </summary>
    public static IServiceCollection AddPlatformAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var authority = configuration["Authentication:Authority"]
            ?? throw new InvalidOperationException("Missing 'Authentication:Authority'.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = configuration["Authentication:Audience"];
                options.RequireHttpsMetadata = configuration.GetValue("Authentication:RequireHttpsMetadata", true);
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = "name";
                options.TokenValidationParameters.RoleClaimType = "role";
                options.TokenValidationParameters.ValidateAudience =
                    !string.IsNullOrEmpty(configuration["Authentication:Audience"]);
            });

        services.AddAuthorization();
        return services;
    }

    /// <summary>
    /// Registers <see cref="TokenRelayHandler"/> (and the HttpContext accessor it
    /// needs). Attach it to a typed client with
    /// <c>.AddHttpMessageHandler&lt;TokenRelayHandler&gt;()</c>.
    /// </summary>
    public static IServiceCollection AddTokenRelay(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<TokenRelayHandler>();
        return services;
    }
}
