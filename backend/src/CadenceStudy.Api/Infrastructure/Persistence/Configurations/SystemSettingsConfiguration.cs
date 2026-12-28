using CadenceStudy.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CadenceStudy.Api.Infrastructure.Persistence.Configurations;

public class SystemSettingsConfiguration : IEntityTypeConfiguration<SystemSettings>
{
    public static readonly DateTimeOffset InitialSeedTimestamp =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<SystemSettings> builder)
    {
        builder.ToTable("SystemSettings");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id)
            .ValueGeneratedNever();

        builder.Property(s => s.IsAiGenerationPaused)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(s => s.AiPauseReason)
            .HasMaxLength(SystemSettings.MaxAiPauseReasonLength);

        builder.Property(s => s.GlobalDailySpendCapUsd)
            .IsRequired()
            .HasDefaultValue(SystemSettings.DefaultGlobalDailySpendCapUsd);

        builder.Property(s => s.DefaultUserDailyTokenLimit)
            .IsRequired()
            .HasDefaultValue(SystemSettings.DefaultUserDailyTokenLimitValue);

        builder.Property(s => s.DefaultUserDailyAiRequestLimit)
            .IsRequired()
            .HasDefaultValue(SystemSettings.DefaultUserDailyAiRequestLimitValue);

        builder.Property(s => s.DefaultUserMaxConcurrentAiCalls)
            .IsRequired()
            .HasDefaultValue(SystemSettings.DefaultUserMaxConcurrentAiCallsValue);

        builder.Property(s => s.GlobalMaxConcurrentAiCalls)
            .IsRequired()
            .HasDefaultValue(SystemSettings.DefaultGlobalMaxConcurrentAiCallsValue);

        builder.Property(s => s.IpRequestsPerMinuteLimit)
            .IsRequired()
            .HasDefaultValue(SystemSettings.DefaultIpRequestsPerMinuteLimitValue);

        builder.Property(s => s.UserRequestsPerMinuteLimit)
            .IsRequired()
            .HasDefaultValue(SystemSettings.DefaultUserRequestsPerMinuteLimitValue);

        builder.Property(s => s.UserQuizAttemptsPerMinuteLimit)
            .IsRequired()
            .HasDefaultValue(SystemSettings.DefaultUserQuizAttemptsPerMinuteLimitValue);

        builder.Property(s => s.UpdatedAt)
            .IsRequired();

        builder.Property(s => s.UpdatedByUserId);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.UpdatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasData(new SystemSettings
        {
            Id = SystemSettings.SingletonId,
            IsAiGenerationPaused = false,
            AiPauseReason = null,
            GlobalDailySpendCapUsd = SystemSettings.DefaultGlobalDailySpendCapUsd,
            DefaultUserDailyTokenLimit = SystemSettings.DefaultUserDailyTokenLimitValue,
            DefaultUserDailyAiRequestLimit = SystemSettings.DefaultUserDailyAiRequestLimitValue,
            DefaultUserMaxConcurrentAiCalls = SystemSettings.DefaultUserMaxConcurrentAiCallsValue,
            GlobalMaxConcurrentAiCalls = SystemSettings.DefaultGlobalMaxConcurrentAiCallsValue,
            IpRequestsPerMinuteLimit = SystemSettings.DefaultIpRequestsPerMinuteLimitValue,
            UserRequestsPerMinuteLimit = SystemSettings.DefaultUserRequestsPerMinuteLimitValue,
            UserQuizAttemptsPerMinuteLimit = SystemSettings.DefaultUserQuizAttemptsPerMinuteLimitValue,
            UpdatedAt = InitialSeedTimestamp,
            UpdatedByUserId = null
        });
    }
}
