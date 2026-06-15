using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Pelitar.CarShare.Infrastructure.Auth;
using Pelitar.CarShare.Infrastructure.Hosting;
using Pelitar.CarShare.Infrastructure.Telemetry;

var builder = WebApplication.CreateBuilder(args);

builder.AddPlatformTelemetry("bff");
builder.UseMkcertDevelopmentCertificate();

var authority = builder.Configuration["Authentication:Authority"]!;
var spaOrigin = builder.Configuration["Spa:Origin"] ?? "https://localhost:3000";

// CORS so the Nuxt SPA can call the BFF with its session cookie.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(spaOrigin)
    .AllowCredentials()
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = "smart";
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    // Picks bearer for the mobile app (Authorization header) and cookie for the web SPA.
    .AddPolicyScheme("smart", "Cookie or Bearer", options =>
    {
        options.ForwardDefaultSelector = context =>
        {
            var authorization = context.Request.Headers.Authorization.ToString();
            return authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? JwtBearerDefaults.AuthenticationScheme
                : CookieAuthenticationDefaults.AuthenticationScheme;
        };
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.Name = "carshare.bff";
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.HttpOnly = true;
        // API/BFF calls get 401 instead of an OIDC redirect the SPA can't follow.
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/bff"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
    })
    .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
    {
        options.Authority = authority;
        options.ClientId = "web-bff";
        options.ClientSecret = "web-bff-secret";   // dev only
        options.ResponseType = "code";
        options.UsePkce = true;
        options.SaveTokens = true;
        options.GetClaimsFromUserInfoEndpoint = true;
        options.RequireHttpsMetadata = builder.Configuration.GetValue("Authentication:RequireHttpsMetadata", true);
        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "name";
        options.TokenValidationParameters.RoleClaimType = "role";

        options.Scope.Clear();
        foreach (var scope in new[] { "openid", "profile", "email", "roles", "offline_access", "fleet", "fleetcapacity" })
            options.Scope.Add(scope);
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.Authority = authority;
        options.RequireHttpsMetadata = builder.Configuration.GetValue("Authentication:RequireHttpsMetadata", true);
        options.MapInboundClaims = false;
        options.TokenValidationParameters.ValidateAudience = false;
        options.TokenValidationParameters.NameClaimType = "name";
        options.TokenValidationParameters.RoleClaimType = "role";
    });

builder.Services.AddAuthorization();

// Token-relay typed clients to the downstream services.
builder.Services.AddTokenRelay();
builder.Services.AddHttpClient("fleet", c => c.BaseAddress = new Uri(builder.Configuration["Services:Fleet"]!))
    .AddHttpMessageHandler<TokenRelayHandler>();
builder.Services.AddHttpClient("fleetcapacity", c => c.BaseAddress = new Uri(builder.Configuration["Services:FleetCapacity"]!))
    .AddHttpMessageHandler<TokenRelayHandler>();

var app = builder.Build();

app.UsePlatformRequestId();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// ---- Auth surface for the SPA ------------------------------------------------
app.MapGet("/login", (string? returnUrl) =>
    Results.Challenge(new AuthenticationProperties { RedirectUri = returnUrl ?? "/" },
        [OpenIdConnectDefaults.AuthenticationScheme]));

app.MapPost("/logout", () =>
    Results.SignOut(new AuthenticationProperties { RedirectUri = "/" },
        [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]));

app.MapGet("/bff/user", (ClaimsPrincipal user) =>
{
    if (user.Identity?.IsAuthenticated != true)
        return Results.Unauthorized();

    return Results.Ok(new
    {
        name = user.Identity!.Name,
        email = user.FindFirstValue("email"),
        roles = user.FindAll("role").Select(c => c.Value),
    });
});

// ---- Aggregation: one button press → fan-out to two services, one request id --
app.MapGet("/api/overview", async (IHttpClientFactory factory, CancellationToken ct) =>
{
    var fleet = factory.CreateClient("fleet");
    var capacity = factory.CreateClient("fleetcapacity");

    var vehicles = await fleet.GetFromJsonAsync<List<VehicleDto>>("/vehicles", ct) ?? [];
    var byLedger = vehicles
        .GroupBy(v => new { v.HubId, v.Category })
        .Select(g => g.Key)
        .ToList();

    var availability = new List<object>();
    foreach (var ledger in byLedger)
    {
        var result = await capacity.GetFromJsonAsync<AvailabilityDto>(
            $"/ledgers/{ledger.HubId}/{ledger.Category}/available", ct);
        if (result is not null)
            availability.Add(result);
    }

    return Results.Ok(new { vehicleCount = vehicles.Count, vehicles, availability });
}).RequireAuthorization();

app.MapPost("/api/vehicles", async (IHttpClientFactory factory, RegisterVehicleDto request, CancellationToken ct) =>
{
    var fleet = factory.CreateClient("fleet");
    var response = await fleet.PostAsJsonAsync("/vehicles", request, ct);
    return Results.Stream(await response.Content.ReadAsStreamAsync(ct), response.Content.Headers.ContentType?.ToString());
}).RequireAuthorization();

app.MapGet("/", () => Results.Ok(new { service = "bff", status = "ok" }));

app.Run();

internal sealed record VehicleDto(Guid Id, string HubId, string Category, string RegistrationPlate, string Status);
internal sealed record AvailabilityDto(string HubId, string Category, Guid LedgerId, int Available, DateTimeOffset AsOf);
internal sealed record RegisterVehicleDto(string HubId, string Category, string RegistrationPlate);
