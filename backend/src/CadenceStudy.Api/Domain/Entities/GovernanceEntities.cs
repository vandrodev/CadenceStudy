namespace CadenceStudy.Api.Domain.Entities;

public class AiUsageLog
{
    public const int MaxModelLength = 100;

    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public AiOperationType Operation { get; set; }
    public string Model { get; set; } = string.Empty;
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public AiCallStatus Status { get; set; }
    public DateOnly UtcDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public class SystemSettings
{
    public const int SingletonId = 1;
    public const int MaxAiPauseReasonLength = 300;

    public const decimal DefaultGlobalDailySpendCapUsd = 5.00m;
    public const int DefaultUserDailyTokenLimitValue = 50_000;
    public const int DefaultUserDailyAiRequestLimitValue = 40;
    public const int DefaultUserMaxConcurrentAiCallsValue = 1;
    public const int DefaultGlobalMaxConcurrentAiCallsValue = 10;
    public const int DefaultIpRequestsPerMinuteLimitValue = 60;
    public const int DefaultUserRequestsPerMinuteLimitValue = 30;
    public const int DefaultUserQuizAttemptsPerMinuteLimitValue = 20;

    public int Id { get; set; } = SingletonId;
    public bool IsAiGenerationPaused { get; set; }
    public string? AiPauseReason { get; set; }
    public decimal GlobalDailySpendCapUsd { get; set; } = DefaultGlobalDailySpendCapUsd;
    public int DefaultUserDailyTokenLimit { get; set; } = DefaultUserDailyTokenLimitValue;
    public int DefaultUserDailyAiRequestLimit { get; set; } = DefaultUserDailyAiRequestLimitValue;
    public int DefaultUserMaxConcurrentAiCalls { get; set; } = DefaultUserMaxConcurrentAiCallsValue;
    public int GlobalMaxConcurrentAiCalls { get; set; } = DefaultGlobalMaxConcurrentAiCallsValue;
    public int IpRequestsPerMinuteLimit { get; set; } = DefaultIpRequestsPerMinuteLimitValue;
    public int UserRequestsPerMinuteLimit { get; set; } = DefaultUserRequestsPerMinuteLimitValue;
    public int UserQuizAttemptsPerMinuteLimit { get; set; } = DefaultUserQuizAttemptsPerMinuteLimitValue;
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedByUserId { get; set; }
}

public class AdminAuditLog
{
    public const int MaxActionLength = 80;
    public const int MaxTargetTypeLength = 50;
    public const int MaxTargetIdLength = 100;
    public const int MaxDetailsJsonLength = 2000;

    public Guid Id { get; init; }
    public Guid? AdminUserId { get; init; }
    public string Action { get; init; } = string.Empty;
    public string TargetType { get; init; } = string.Empty;
    public string TargetId { get; init; } = string.Empty;
    public string DetailsJson { get; init; } = "{}";
    public DateTimeOffset CreatedAt { get; init; }
}

public static class AdminAuditActions
{
    public const string InviteCreated = "InviteCreated";
    public const string InviteRevoked = "InviteRevoked";
    public const string UserBlocked = "UserBlocked";
    public const string UserUnblocked = "UserUnblocked";
    public const string UserLimitsUpdated = "UserLimitsUpdated";
    public const string GlobalLimitsUpdated = "GlobalLimitsUpdated";
    public const string AiGenerationPaused = "AiGenerationPaused";
    public const string AiGenerationResumed = "AiGenerationResumed";
}
