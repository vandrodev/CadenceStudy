using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class QuizAttemptConfiguration : IEntityTypeConfiguration<QuizAttempt>
{
    public void Configure(EntityTypeBuilder<QuizAttempt> builder)
    {
        builder.ToTable("QuizAttempts");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.UserId)
            .IsRequired();

        builder.Property(a => a.StudyConceptId)
            .IsRequired();

        builder.Property(a => a.QuizQuestionId)
            .IsRequired();

        builder.Property(a => a.QuizSessionId)
            .IsRequired();

        builder.Property(a => a.QuestionHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(a => a.SelectedOptionIndex);

        builder.Property(a => a.Outcome)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(a => a.ContestedReason)
            .HasMaxLength(QuizAttempt.MaxContestedReasonLength);

        builder.Property(a => a.PreviousMastery)
            .IsRequired();

        builder.Property(a => a.NewMastery)
            .IsRequired();

        builder.Property(a => a.AttemptDate)
            .IsRequired();

        builder.Property(a => a.AttemptedAt)
            .IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<StudyConcept>()
            .WithMany()
            .HasForeignKey(a => a.StudyConceptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ConceptQuizQuestion>()
            .WithMany()
            .HasForeignKey(a => a.QuizQuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<QuizSession>()
            .WithMany()
            .HasForeignKey(a => a.QuizSessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => new { a.QuizSessionId, a.QuizQuestionId })
            .IsUnique();

        builder.HasIndex(a => new { a.StudyConceptId, a.Outcome, a.AttemptDate });
    }
}
