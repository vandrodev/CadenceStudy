namespace CadenceStudy.Api.Infrastructure.Limits;

public static class LimitTypes
{
    public const string IpRateLimit = "ip_rate_limit";
    public const string UserRateLimit = "user_rate_limit";
    public const string QuizAttemptRateLimit = "quiz_attempt_rate_limit";
    public const string UserDailyTokens = "user_daily_tokens";
    public const string UserDailyRequests = "user_daily_requests";
    public const string UserConcurrencyLimit = "user_concurrency_limit";
    public const string GlobalConcurrencyLimit = "global_concurrency_limit";
    public const string GlobalDailySpendCap = "global_daily_spend_cap";
}
