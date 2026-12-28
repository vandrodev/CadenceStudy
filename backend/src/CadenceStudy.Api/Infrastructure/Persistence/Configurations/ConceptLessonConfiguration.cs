using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class ConceptLessonConfiguration : IEntityTypeConfiguration<ConceptLesson>
{
    public void Configure(EntityTypeBuilder<ConceptLesson> builder)
    {
        builder.ToTable("ConceptLessons");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.StudyConceptId)
            .IsRequired();

        builder.Property(l => l.Version)
            .IsRequired()
            .HasDefaultValue(1);

        builder.Property(l => l.Explanation)
            .IsRequired()
            .HasMaxLength(ConceptLesson.MaxExplanationLength);

        builder.Property(l => l.Example)
            .IsRequired()
            .HasMaxLength(ConceptLesson.MaxExampleLength);

        builder.Property(l => l.CommonMistakes)
            .IsRequired()
            .HasConversion(JsonStringListConverter.Converter)
            .Metadata.SetValueComparer(JsonStringListConverter.Comparer);

        builder.Property(l => l.Summary)
            .IsRequired()
            .HasMaxLength(ConceptLesson.MaxSummaryLength);

        builder.Property(l => l.ModelUsed)
            .IsRequired()
            .HasMaxLength(ConceptLesson.MaxModelUsedLength);

        builder.Property(l => l.GeneratedAt)
            .IsRequired();

        builder.HasOne<StudyConcept>()
            .WithOne()
            .HasForeignKey<ConceptLesson>(l => l.StudyConceptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(l => l.StudyConceptId)
            .IsUnique();
    }
}
