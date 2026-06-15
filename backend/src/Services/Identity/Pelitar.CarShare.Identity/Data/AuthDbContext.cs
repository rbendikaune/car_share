using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Pelitar.CarShare.Identity.Data;

/// <summary>
/// Identity store + OpenIddict store (registered via UseOpenIddict in the
/// options). Owns the <c>identity</c> database (database-per-service).
/// </summary>
public sealed class AuthDbContext(DbContextOptions<AuthDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options);
