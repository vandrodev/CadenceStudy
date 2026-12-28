using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class ConceptReviewLogConfiguration : IEntityTypeConfiguration<ConceptReviewLog>
{
    public void Configure(EntityTypeBuilder<ConceptReviewLog> builder)
    {
        builder.ToTable("ConceptReviewLogs");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.UserId).IsRequired();
        builder.Property(r => r.StudyConceptId).IsRequired();
        builder.Property(r => r.QuizSessionId).IsRequired();
        builder.Property(r => r.MasteryProbability).IsRequired();
        builder.Property(r => r.DerivedQualityScore).IsRequired();
        builder.Property(r => r.IsMasteredAfter).IsRequired();
        builder.Property(r => r.PreviousIntervalDays).IsRequired();
        builder.Property(r => r.NewIntervalDays).IsRequired();
        builder.Property(r => r.PreviousEaseFactor).IsRequired();
        builder.Property(r => r.NewEaseFactor).IsRequired();
        builder.Property(r => r.NextReviewDate).IsRequired();
        builder.Property(r => r.ReviewedAt).IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<StudyConcept>()
            .WithMany()
            .HasForeignKey(r => r.StudyConceptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<QuizSession>()
            .WithMany()
            .HasForeignKey(r => r.QuizSessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(r => r.UserId);
        builder.HasIndex(r => r.StudyConceptId);
        builder.HasIndex(r => r.QuizSessionId).IsUnique();
    }
}
