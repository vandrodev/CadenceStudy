using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class AiUsageLogConfiguration : IEntityTypeConfiguration<AiUsageLog>
{
    public void Configure(EntityTypeBuilder<AiUsageLog> builder)
    {
        builder.ToTable("AiUsageLogs");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.UserId);

        builder.Property(l => l.Operation)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(l => l.Model)
            .IsRequired()
            .HasMaxLength(AiUsageLog.MaxModelLength);

        builder.Property(l => l.InputTokens)
            .IsRequired();

        builder.Property(l => l.OutputTokens)
            .IsRequired();

        builder.Property(l => l.EstimatedCostUsd)
            .IsRequired();

        builder.Property(l => l.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(l => l.UtcDate)
            .IsRequired();

        builder.Property(l => l.CreatedAt)
            .IsRequired();

        builder.Property(l => l.CompletedAt);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(l => new { l.UtcDate, l.Status });
        builder.HasIndex(l => new { l.UserId, l.UtcDate, l.Status });
    }
}
