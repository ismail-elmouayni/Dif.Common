# Dif.Common.Auth.EntityFrameworkCore

Stores the accounts and OAuth data of `Dif.Common.Auth` in the EF Core context of the host, which owns the migrations. The context inherits `IdentityDbContext<AuthUser, IdentityRole<Guid>, Guid>` and calls `builder.UseOpenIddict()` last in `OnModelCreating`; `AddEntityFrameworkStores<TContext>()` on the result of `AddAuthServer` does the rest. See the README of `Dif.Common.Auth`.
