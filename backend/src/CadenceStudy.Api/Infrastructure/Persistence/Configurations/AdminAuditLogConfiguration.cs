using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class AdminAuditLogConfiguration : IEntityTypeConfiguration<AdminAuditLog>
{
    public void Configure(EntityTypeBuilder<AdminAuditLog> builder)
    {
        builder.ToTable("AdminAuditLogs");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.AdminUserId);

        builder.Property(l => l.Action)
            .IsRequired()
            .HasMaxLength(AdminAuditLog.MaxActionLength);

        builder.Property(l => l.TargetType)
            .IsRequired()
            .HasMaxLength(AdminAuditLog.MaxTargetTypeLength);

        builder.Property(l => l.TargetId)
            .IsRequired()
            .HasMaxLength(AdminAuditLog.MaxTargetIdLength);

        builder.Property(l => l.DetailsJson)
            .IsRequired()
            .HasMaxLength(AdminAuditLog.MaxDetailsJsonLength);

        builder.Property(l => l.CreatedAt)
            .IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(l => l.AdminUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(l => l.CreatedAt);
    }
}
