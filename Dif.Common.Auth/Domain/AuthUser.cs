namespace Dif.Common.Auth.Domain;

using Microsoft.AspNetCore.Identity;

/// <summary>
/// ASP.NET Core Identity credential record (a separate store from the Domain <c>User</c>).
/// </summary>
public sealed class AuthUser : IdentityUser<Guid>
{
    public bool IsDisabled { get; set; }

    public string? DisplayName { get; set; }
}
