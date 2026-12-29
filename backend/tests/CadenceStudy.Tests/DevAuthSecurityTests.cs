using System.Net;
using CadenceStudy.Api.Features.Auth.DevAuth;
using CadenceStudy.Api.Infrastructure.Auth;

namespace CadenceStudy.Tests;

public sealed class DevAuthSecurityTests
{
    [Fact]
    public void DevLoginEnabled_DefaultsToFalse()
    {
        var options = new AuthOptions();
        Assert.False(options.DevLoginEnabled);
    }

    [Theory]
    [InlineData(false, false, "127.0.0.1", false)]
    [InlineData(false, true, "127.0.0.1", false)]
    [InlineData(false, true, "::1", false)]
    [InlineData(true, false, "127.0.0.1", false)]
    [InlineData(true, false, "::1", false)]
    [InlineData(true, true, "203.0.113.10", false)]
    [InlineData(true, true, "10.0.0.5", false)]
    [InlineData(true, true, "2001:db8::1", false)]
    [InlineData(true, true, null, false)]
    [InlineData(true, true, "127.0.0.1", true)]
    [InlineData(true, true, "::1", true)]
    [InlineData(true, true, "::ffff:127.0.0.1", true)]
    public void IsDevLoginEnabledForRequest_RequiresAllThreeLocks(
        bool isDevelopment,
        bool devLoginConfigured,
        string? remoteIpText,
        bool expected)
    {
        var remoteIp = remoteIpText is null ? null : IPAddress.Parse(remoteIpText);

        var actual = DevAuthEndpoints.IsDevLoginEnabledForRequest(
            isDevelopment,
            devLoginConfigured,
            remoteIp);

        Assert.Equal(expected, actual);
    }
}
