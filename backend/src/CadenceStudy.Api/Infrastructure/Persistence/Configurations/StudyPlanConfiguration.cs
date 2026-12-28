using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class StudyPlanConfiguration : IEntityTypeConfiguration<StudyPlan>
{
    public void Configure(EntityTypeBuilder<StudyPlan> builder)
    {
        builder.ToTable("StudyPlans");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId);

        builder.Property(p => p.Title)
            .IsRequired()
            .HasMaxLength(StudyPlan.MaxTitleLength);

        builder.Property(p => p.Subject)
            .IsRequired()
            .HasMaxLength(StudyPlan.MaxSubjectLength)
            .HasDefaultValue(string.Empty);

        builder.Property(p => p.Goal)
            .IsRequired()
            .HasMaxLength(StudyPlan.MaxGoalLength)
            .HasDefaultValue(string.Empty);

        builder.Property(p => p.DailyMinutes)
            .IsRequired()
            .HasDefaultValue(StudyPlan.DefaultDailyMinutes);

        builder.Property(p => p.SubjectPrompt)
            .IsRequired()
            .HasMaxLength(StudyPlan.MaxSubjectPromptLength);

        builder.Property(p => p.TargetDeadline)
            .IsRequired();

        builder.Property(p => p.DailyReviewCap)
            .IsRequired()
            .HasDefaultValue(StudyPlan.DefaultDailyReviewCap);

        builder.Property(p => p.CreatedAt)
            .IsRequired();

        builder.Property(p => p.UpdatedAt)
            .IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.UserId);

        builder.HasMany(p => p.Topics)
            .WithOne()
            .HasForeignKey(t => t.StudyPlanId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
