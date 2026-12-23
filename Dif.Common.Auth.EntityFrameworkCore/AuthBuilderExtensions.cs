namespace Dif.Common.Auth.EntityFrameworkCore;

using Dif.Common.Auth.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

public static class AuthBuilderExtensions
{
    /// <summary>
    /// Stores the accounts and the OAuth data in the context of the host, which owns the migrations. The context calls
    /// <c>builder.UseOpenIddict()</c> last in <c>OnModelCreating</c>.
    /// </summary>
    public static AuthBuilder AddEntityFrameworkStores<TContext>(this AuthBuilder builder)
        where TContext : IdentityDbContext<AuthUser, IdentityRole<Guid>, Guid>
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.RemoveAll<IUserStore<AuthUser>>();
        builder.Services.RemoveAll<IRoleStore<IdentityRole<Guid>>>();
        builder.Identity.AddEntityFrameworkStores<TContext>();
        builder.OpenIddict.AddCore(options => options.UseEntityFrameworkCore().UseDbContext<TContext>());
        return builder;
    }
}
