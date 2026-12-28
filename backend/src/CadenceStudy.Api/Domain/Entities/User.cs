namespace CadenceStudy.Api.Domain.Entities;

public class User
{
    public const int MaxOidcIssuerLength = 255;
    public const int MaxOidcSubjectLength = 255;
    public const int MaxEmailLength = 320;
    public const int MaxDisplayNameLength = 150;
    public const int MaxBlockedReasonLength = 300;

    public Guid Id { get; set; }
    public string OidcIssuer { get; set; } = string.Empty;
    public string OidcSubject { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool EmailVerified { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Learner;
    public bool IsBlocked { get; set; }
    public DateTimeOffset? BlockedAt { get; set; }
    public string? BlockedReason { get; set; }
    public int SessionVersion { get; set; } = 1;
    public int? CustomDailyTokenLimit { get; set; }
    public int? CustomDailyAiRequestLimit { get; set; }
    public int? CustomMaxConcurrentAiCalls { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastLoginAt { get; set; }
}
