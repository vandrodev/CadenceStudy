using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class QuizSessionQuestionConfiguration : IEntityTypeConfiguration<QuizSessionQuestion>
{
    public void Configure(EntityTypeBuilder<QuizSessionQuestion> builder)
    {
        builder.ToTable("QuizSessionQuestions");

        builder.HasKey(q => new { q.QuizSessionId, q.QuizQuestionId });

        builder.Property(q => q.OrderIndex)
            .IsRequired();

        builder.HasOne<ConceptQuizQuestion>()
            .WithMany()
            .HasForeignKey(q => q.QuizQuestionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
