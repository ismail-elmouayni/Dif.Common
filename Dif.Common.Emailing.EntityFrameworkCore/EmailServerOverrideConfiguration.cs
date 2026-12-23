namespace Dif.Common.Emailing.EntityFrameworkCore;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>Single-row SMTP override. The check constraint keeps the table at one row; <c>xmin</c> detects concurrent saves.</summary>
internal sealed class EmailServerOverrideConfiguration : IEntityTypeConfiguration<EmailServerOverride>
{
    public void Configure(EntityTypeBuilder<EmailServerOverride> builder)
    {
        builder.ToTable("EmailServerOverrides", table => table.HasCheckConstraint("CK_EmailServerOverrides_SingleRow", "\"Id\" = 1"));
        builder.HasKey(setting => setting.Id);
        builder.Property(setting => setting.Id).ValueGeneratedNever();
        builder.Property(setting => setting.Host).HasMaxLength(253).IsRequired();
        builder.Property(setting => setting.Port).IsRequired();
        builder.Property(setting => setting.SecureSocket).HasMaxLength(32).IsRequired();
        builder.Property(setting => setting.UserName).HasMaxLength(256);
        builder.Property(setting => setting.ProtectedPassword).HasMaxLength(4096);
        builder.Property(setting => setting.FromAddress).HasMaxLength(256).IsRequired();
        builder.Property(setting => setting.PublicBaseUrl).HasMaxLength(2048).IsRequired();
        builder.Property(setting => setting.UpdatedAt).IsRequired();
        builder.Property(setting => setting.UpdatedBySubject).HasMaxLength(128).IsRequired();
        builder.Property<uint>("xmin").HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
    }
}
