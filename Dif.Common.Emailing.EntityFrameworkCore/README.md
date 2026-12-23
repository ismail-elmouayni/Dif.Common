# Dif.Common.Emailing.EntityFrameworkCore

Stores the SMTP override of `Dif.Common.Emailing` in the EF Core context of the host (PostgreSQL).

1. Call `modelBuilder.ApplyEmailing()` in `OnModelCreating` and create the migration in the host.
2. Call `.AddEntityFrameworkStore<TContext>()` on the result of `AddEmailing`.

The table keeps one row (check constraint) and uses `xmin` to detect concurrent saves. The password column only holds the value returned by `IEmailSecretProtector`.
