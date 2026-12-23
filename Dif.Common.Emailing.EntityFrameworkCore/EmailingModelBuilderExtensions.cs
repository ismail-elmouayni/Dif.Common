namespace Dif.Common.Emailing.EntityFrameworkCore;

using Microsoft.EntityFrameworkCore;

public static class EmailingModelBuilderExtensions
{
    /// <summary>Maps the <c>EmailServerOverrides</c> table. Call it in <c>OnModelCreating</c> of the host context.</summary>
    public static ModelBuilder ApplyEmailing(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        return modelBuilder.ApplyConfiguration(new EmailServerOverrideConfiguration());
    }
}
