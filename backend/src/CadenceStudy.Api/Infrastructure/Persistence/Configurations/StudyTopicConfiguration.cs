using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class StudyTopicConfiguration : IEntityTypeConfiguration<StudyTopic>
{
    public void Configure(EntityTypeBuilder<StudyTopic> builder)
    {
        builder.ToTable("StudyTopics");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.StudyPlanId)
            .IsRequired();

        builder.Property(t => t.Title)
            .IsRequired()
            .HasMaxLength(StudyTopic.MaxTitleLength);

        builder.Property(t => t.Summary)
            .IsRequired()
            .HasMaxLength(StudyTopic.MaxSummaryLength);

        builder.Property(t => t.OrderIndex)
            .IsRequired();

        builder.Property(t => t.Repetitions)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(t => t.IntervalDays)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(t => t.EaseFactor)
            .IsRequired()
            .HasDefaultValue(StudyTopic.DefaultEaseFactor);

        builder.Property(t => t.NextReviewDate)
            .IsRequired();

        builder.Property(t => t.LastReviewedAt);

        builder.HasIndex(t => t.NextReviewDate);
        builder.HasIndex(t => t.StudyPlanId);
    }
}
