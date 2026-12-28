using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class BetaInviteConfiguration : IEntityTypeConfiguration<BetaInvite>
{
    public void Configure(EntityTypeBuilder<BetaInvite> builder)
    {
        builder.ToTable("BetaInvites");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.NormalizedEmail)
            .IsRequired()
            .HasMaxLength(BetaInvite.MaxEmailLength);

        builder.Property(i => i.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(InviteStatus.Pending);

        builder.Property(i => i.InvitedByUserId);
        builder.Property(i => i.AcceptedByUserId);

        builder.Property(i => i.CreatedAt)
            .IsRequired();

        builder.Property(i => i.AcceptedAt);
        builder.Property(i => i.RevokedAt);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(i => i.InvitedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(i => i.AcceptedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(i => i.NormalizedEmail)
            .IsUnique()
            .HasFilter("[Status] IN ('Pending', 'Accepted')");
    }
}
