using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class ReviewLogConfiguration : IEntityTypeConfiguration<ReviewLog>
{
    public void Configure(EntityTypeBuilder<ReviewLog> builder)
    {
        builder.ToTable("ReviewLogs");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.StudyTopicId)
            .IsRequired();

        builder.Property(r => r.QualityScore)
            .IsRequired();

        builder.Property(r => r.ReviewedAt)
            .IsRequired();

        builder.Property(r => r.PreviousIntervalDays)
            .IsRequired();

        builder.Property(r => r.NewIntervalDays)
            .IsRequired();

        builder.Property(r => r.PreviousEaseFactor)
            .IsRequired();

        builder.Property(r => r.NewEaseFactor)
            .IsRequired();

        builder.HasOne<StudyTopic>()
            .WithMany()
            .HasForeignKey(r => r.StudyTopicId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.StudyTopicId);
    }
}
