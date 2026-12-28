using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class ConceptQuizQuestionConfiguration : IEntityTypeConfiguration<ConceptQuizQuestion>
{
    public void Configure(EntityTypeBuilder<ConceptQuizQuestion> builder)
    {
        builder.ToTable("QuizQuestions");

        builder.HasKey(q => q.Id);

        builder.Property(q => q.StudyConceptId)
            .IsRequired();

        builder.Property(q => q.ConceptLessonId)
            .IsRequired();

        builder.Property(q => q.LessonVersion)
            .IsRequired();

        builder.Property(q => q.QuestionText)
            .IsRequired()
            .HasMaxLength(ConceptQuizQuestion.MaxQuestionTextLength);

        builder.Property(q => q.QuestionHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(q => q.Options)
            .IsRequired()
            .HasConversion(JsonStringListConverter.Converter)
            .Metadata.SetValueComparer(JsonStringListConverter.Comparer);

        builder.Property(q => q.CorrectOptionIndex)
            .IsRequired();

        builder.Property(q => q.Explanation)
            .IsRequired()
            .HasMaxLength(ConceptQuizQuestion.MaxExplanationLength);

        builder.Property(q => q.RelatedSection)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(q => q.RelatedExcerpt)
            .IsRequired()
            .HasMaxLength(ConceptQuizQuestion.MaxRelatedExcerptLength);

        builder.Property(q => q.IsContested)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(q => q.CreatedAt)
            .IsRequired();

        builder.HasOne<StudyConcept>()
            .WithMany()
            .HasForeignKey(q => q.StudyConceptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ConceptLesson>()
            .WithMany()
            .HasForeignKey(q => q.ConceptLessonId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(q => new { q.StudyConceptId, q.LessonVersion });
        builder.HasIndex(q => q.QuestionHash);
    }
}
