namespace Dif.Common.Auth.TestHost;

using Dif.Common.Auth.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

#region snippet-context
public sealed class SampleContext(DbContextOptions<SampleContext> options) : IdentityDbContext<AuthUser, IdentityRole<Guid>, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.UseOpenIddict();
    }
}
#endregion
