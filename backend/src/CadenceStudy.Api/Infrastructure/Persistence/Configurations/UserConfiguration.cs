using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.OidcIssuer)
            .IsRequired()
            .HasMaxLength(User.MaxOidcIssuerLength);

        builder.Property(u => u.OidcSubject)
            .IsRequired()
            .HasMaxLength(User.MaxOidcSubjectLength);

        builder.Property(u => u.Email)
            .IsRequired()
            .HasMaxLength(User.MaxEmailLength);

        builder.Property(u => u.EmailVerified)
            .IsRequired();

        builder.Property(u => u.DisplayName)
            .IsRequired()
            .HasMaxLength(User.MaxDisplayNameLength);

        builder.Property(u => u.Role)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(UserRole.Learner);

        builder.Property(u => u.IsBlocked)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(u => u.BlockedAt);

        builder.Property(u => u.BlockedReason)
            .HasMaxLength(User.MaxBlockedReasonLength);

        builder.Property(u => u.SessionVersion)
            .IsRequired()
            .HasDefaultValue(1);

        builder.Property(u => u.CustomDailyTokenLimit);
        builder.Property(u => u.CustomDailyAiRequestLimit);
        builder.Property(u => u.CustomMaxConcurrentAiCalls);

        builder.Property(u => u.CreatedAt)
            .IsRequired();

        builder.Property(u => u.LastLoginAt)
            .IsRequired();

        builder.HasIndex(u => new { u.OidcIssuer, u.OidcSubject })
            .IsUnique();

        builder.HasIndex(u => u.Email);
    }
}
