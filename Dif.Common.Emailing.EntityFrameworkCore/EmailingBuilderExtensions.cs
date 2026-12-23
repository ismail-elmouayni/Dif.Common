namespace Dif.Common.Emailing.EntityFrameworkCore;

using Dif.Common.Emailing.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

public static class EmailingBuilderExtensions
{
    /// <summary>Stores the SMTP override in <typeparamref name="TContext"/>, whose model must call <c>ApplyEmailing</c>.</summary>
    public static EmailingBuilder AddEntityFrameworkStore<TContext>(this EmailingBuilder builder)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddScoped<IEmailServerOverrideStore, EmailServerOverrideStore<TContext>>();
        return builder;
    }
}
