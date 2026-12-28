using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class ConceptPrerequisiteConfiguration : IEntityTypeConfiguration<ConceptPrerequisite>
{
    public void Configure(EntityTypeBuilder<ConceptPrerequisite> builder)
    {
        builder.ToTable("ConceptPrerequisites");

        builder.HasKey(p => new { p.ConceptId, p.PrerequisiteConceptId });

        builder.HasOne<StudyConcept>()
            .WithMany()
            .HasForeignKey(p => p.PrerequisiteConceptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(p => p.PrerequisiteConceptId);
    }
}
