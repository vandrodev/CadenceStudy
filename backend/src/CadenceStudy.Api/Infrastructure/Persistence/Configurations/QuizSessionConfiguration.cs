using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class QuizSessionConfiguration : IEntityTypeConfiguration<QuizSession>
{
    public void Configure(EntityTypeBuilder<QuizSession> builder)
    {
        builder.ToTable("QuizSessions");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.UserId)
            .IsRequired();

        builder.Property(s => s.StudyConceptId)
            .IsRequired();

        builder.Property(s => s.ConceptLessonId)
            .IsRequired();

        builder.Property(s => s.LessonVersion)
            .IsRequired();

        builder.Property(s => s.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(QuizSessionStatus.InProgress);

        builder.Property(s => s.CreatedAt)
            .IsRequired();

        builder.Property(s => s.CompletedAt);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<StudyConcept>()
            .WithMany()
            .HasForeignKey(s => s.StudyConceptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ConceptLesson>()
            .WithMany()
            .HasForeignKey(s => s.ConceptLessonId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(s => s.Questions)
            .WithOne()
            .HasForeignKey(q => q.QuizSessionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.UserId, s.StudyConceptId, s.Status });
    }
}
