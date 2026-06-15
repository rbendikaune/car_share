using Microsoft.AspNetCore.Identity;

namespace Pelitar.CarShare.Identity.Data;

/// <summary>Platform user. Extend with profile fields owned by Identity (handoff §9).</summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string? FullName { get; set; }
}
