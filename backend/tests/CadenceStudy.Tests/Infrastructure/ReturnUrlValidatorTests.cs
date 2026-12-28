using CadenceStudy.Api.Infrastructure.Security;

namespace CadenceStudy.Tests.Infrastructure;

public class ReturnUrlValidatorTests
{
    [Theory]
    [InlineData("/today", "/today")]
    [InlineData("/plans", "/plans")]
    [InlineData("/plans/new?from=today", "/plans/new?from=today")]
    [InlineData("/concepts/abc/study", "/concepts/abc/study")]
    public void Sanitize_AllowsValidLocalPaths(string input, string expected)
    {
        Assert.Equal(expected, ReturnUrlValidator.Sanitize(input));
        Assert.True(ReturnUrlValidator.IsSafeLocalPath(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://evil.com")]
    [InlineData("http://evil.com/today")]
    [InlineData("//evil.com")]
    [InlineData("/\\evil.com")]
    [InlineData("/plans\\evil")]
    [InlineData("today")]
    [InlineData("/today\r\nSet-Cookie: x=1")]
    public void Sanitize_RejectsUnsafeOrExternalPaths(string? input)
    {
        Assert.Equal(ReturnUrlValidator.DefaultReturnUrl, ReturnUrlValidator.Sanitize(input));
        Assert.False(ReturnUrlValidator.IsSafeLocalPath(input));
    }
}
