using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace CadenceStudy.Api.Infrastructure.Security;

public static class ForwardedHeadersConfigurator
{
    public const string SectionName = "ForwardedHeaders";
    public const int DefaultForwardLimit = 1;

    /// <summary>
    /// Restricts ForwardedHeaders to explicitly configured known proxies/networks with ForwardLimit = 1.
    /// Clears framework defaults so direct requests cannot spoof X-Forwarded-For or X-Forwarded-Proto.
    /// </summary>
    public static void Configure(ForwardedHeadersOptions options, IConfiguration configuration)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = DefaultForwardLimit;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        var section = configuration.GetSection(SectionName);

        var knownProxies = section.GetSection("KnownProxies").Get<string[]>() ?? [];
        foreach (var rawProxy in knownProxies)
        {
            if (string.IsNullOrWhiteSpace(rawProxy))
            {
                continue;
            }

            if (!IPAddress.TryParse(rawProxy.Trim(), out var proxyIp))
            {
                throw new InvalidOperationException(
                    $"Invalid IP address '{rawProxy}' in '{SectionName}:KnownProxies'.");
            }

            options.KnownProxies.Add(proxyIp);
        }

        var knownNetworks = section.GetSection("KnownNetworks").Get<string[]>() ?? [];
        foreach (var rawNetwork in knownNetworks)
        {
            if (string.IsNullOrWhiteSpace(rawNetwork))
            {
                continue;
            }

            if (!System.Net.IPNetwork.TryParse(rawNetwork.Trim(), out var network))
            {
                throw new InvalidOperationException(
                    $"Invalid CIDR network '{rawNetwork}' in '{SectionName}:KnownNetworks'.");
            }

            options.KnownIPNetworks.Add(network);
        }

        if (options.KnownProxies.Count == 0 && options.KnownIPNetworks.Count == 0)
        {
            options.ForwardedHeaders = ForwardedHeaders.None;
        }
    }
}
