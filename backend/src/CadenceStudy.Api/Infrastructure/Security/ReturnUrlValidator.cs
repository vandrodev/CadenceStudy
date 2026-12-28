namespace CadenceStudy.Api.Infrastructure.Security;

/// <summary>
/// Validates OIDC login returnUrl values against a strict local relative-path allowlist
/// to prevent open redirect vulnerabilities.
/// </summary>
public static class ReturnUrlValidator
{
    public const string DefaultReturnUrl = "/today";

    public static string Sanitize(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return DefaultReturnUrl;
        }

        var trimmed = returnUrl.Trim();

        if (!trimmed.StartsWith('/') ||
            trimmed.StartsWith("//", StringComparison.Ordinal) ||
            trimmed.StartsWith("/\\", StringComparison.Ordinal))
        {
            return DefaultReturnUrl;
        }

        if (trimmed.Contains('\\', StringComparison.Ordinal))
        {
            return DefaultReturnUrl;
        }

        foreach (var ch in trimmed)
        {
            if (char.IsControl(ch))
            {
                return DefaultReturnUrl;
            }
        }

        return trimmed;
    }

    public static bool IsSafeLocalPath(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return false;
        }

        return string.Equals(returnUrl.Trim(), Sanitize(returnUrl), StringComparison.Ordinal);
    }
}
