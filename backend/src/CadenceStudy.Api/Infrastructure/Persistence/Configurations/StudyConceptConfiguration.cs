using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class StudyConceptConfiguration : IEntityTypeConfiguration<StudyConcept>
{
    public void Configure(EntityTypeBuilder<StudyConcept> builder)
    {
        builder.ToTable("StudyConcepts");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.StudyPlanId)
            .IsRequired();

        builder.Property(c => c.Title)
            .IsRequired()
            .HasMaxLength(StudyConcept.MaxTitleLength);

        builder.Property(c => c.Description)
            .IsRequired()
            .HasMaxLength(StudyConcept.MaxDescriptionLength);

        builder.Property(c => c.OrderIndex)
            .IsRequired();

        builder.Property(c => c.EstimatedMinutes)
            .IsRequired()
            .HasDefaultValue(StudyConcept.DefaultEstimatedMinutes);

        builder.Property(c => c.MasteryProbability)
            .IsRequired()
            .HasDefaultValue(StudyConcept.DefaultInitialMastery);

        builder.Property(c => c.IsMastered)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(c => c.MasteredAt);

        builder.Property(c => c.Repetitions)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(c => c.IntervalDays)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(c => c.EaseFactor)
            .IsRequired()
            .HasDefaultValue(StudyConcept.DefaultEaseFactor);

        builder.Property(c => c.NextReviewDate);
        builder.Property(c => c.LastReviewedAt);

        builder.HasOne<StudyPlan>()
            .WithMany()
            .HasForeignKey(c => c.StudyPlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.Prerequisites)
            .WithOne()
            .HasForeignKey(p => p.ConceptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(c => c.StudyPlanId);
        builder.HasIndex(c => c.NextReviewDate);
    }
}
