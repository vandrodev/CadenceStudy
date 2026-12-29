namespace CadenceStudy.Api.Infrastructure.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public GoogleAuthOptions Google { get; set; } = new();
    public string? InitialAdminEmail { get; set; }
    public bool DevLoginEnabled { get; set; } = false;
    public SessionOptions Session { get; set; } = new();
}

public sealed class GoogleAuthOptions
{
    public const string DefaultAuthority = "https://accounts.google.com";
    public const string CallbackPath = "/api/auth/callback/google";

    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
}

public sealed class SessionOptions
{
    public const int DefaultSlidingExpirationHours = 8;
    public const int DefaultAbsoluteExpirationDays = 7;

    public int SlidingExpirationHours { get; set; } = DefaultSlidingExpirationHours;
    public int AbsoluteExpirationDays { get; set; } = DefaultAbsoluteExpirationDays;
}

public static class AuthConstants
{
    public const string CookieScheme = "CadenceSession";
    public const string GoogleOidcScheme = "GoogleOidc";
    public const string SessionCookieName = "CadenceStudy.Session";
    public const string XsrfCookieName = "XSRF-TOKEN";
    public const string XsrfHeaderName = "X-XSRF-TOKEN";

    public const string UserIdClaim = "cadence_user_id";
    public const string SessionVersionClaim = "cadence_session_version";
    public const string RoleClaim = "cadence_role";
    public const string IssuedAtUnixClaim = "cadence_issued_at";

    public const string ValidatedUserItemKey = "CadenceStudy.ValidatedUser";
}
