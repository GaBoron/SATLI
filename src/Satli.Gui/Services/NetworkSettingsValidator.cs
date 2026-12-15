using System.Net;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed record DnsServerEndpoint(IPAddress Address, int Port);

public static class NetworkSettingsValidator
{
    private static readonly char[] ListSeparators = [';', ',', '\r', '\n'];

    public static NetworkSettings Normalize(NetworkSettings? settings)
    {
        settings ??= new NetworkSettings();
        var dnsMode = NormalizeChoice(settings.DnsMode, "system", "custom", UiText.Get("DnsMode"));
        var proxyMode = NormalizeChoice(settings.ProxyMode, "system", "direct", "manual", UiText.Get("ProxyMode"));
        var dnsServers = settings.DnsServers.Trim();
        if (dnsMode == "custom")
        {
            _ = ParseDnsServers(dnsServers);
        }

        var proxyAddress = settings.ProxyAddress.Trim();
        if (proxyMode == "manual")
        {
            if (!Uri.TryCreate(proxyAddress, UriKind.Absolute, out var proxyUri)
                || proxyUri.Host.Length == 0
                || proxyUri.Scheme is not ("http" or "https"))
            {
                throw new ArgumentException(UiText.Get("ProxyAddressInvalid"));
            }
            if (!string.IsNullOrEmpty(proxyUri.UserInfo))
            {
                throw new ArgumentException(UiText.Get("ProxyCredentialsInAddress"));
            }
        }

        return new NetworkSettings
        {
            DnsMode = dnsMode,
            DnsServers = dnsServers,
            ProxyMode = proxyMode,
            ProxyAddress = proxyAddress,
            ProxyUsername = settings.ProxyUsername.Trim(),
            ProxyPassword = settings.ProxyPassword,
            ProtectedProxyPassword = settings.ProtectedProxyPassword,
        };
    }

    public static IReadOnlyList<DnsServerEndpoint> ParseDnsServers(string value)
    {
        var endpoints = new List<DnsServerEndpoint>();
        foreach (var item in value.Split(ListSeparators, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            endpoints.Add(ParseDnsServer(item));
        }
        if (endpoints.Count == 0)
        {
            throw new ArgumentException(UiText.Get("CustomDnsRequiresServer"));
        }
        return endpoints;
    }

    private static DnsServerEndpoint ParseDnsServer(string value)
    {
        if (IPAddress.TryParse(value, out var address))
        {
            return new DnsServerEndpoint(address, 53);
        }

        if (Uri.TryCreate($"dns://{value}", UriKind.Absolute, out var endpoint)
            && endpoint.Host.Length > 0
            && IPAddress.TryParse(endpoint.Host.Trim('[', ']'), out address)
            && endpoint.Port is >= 1 and <= 65535)
        {
            return new DnsServerEndpoint(address, endpoint.Port);
        }
        throw new ArgumentException(UiText.Format("DnsServerInvalid", value));
    }

    private static string NormalizeChoice(string? value, string first, string second, string description)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        if (normalized == first || normalized == second)
        {
            return normalized;
        }
        throw new ArgumentException(UiText.Format("InvalidNetworkField", description));
    }

    private static string NormalizeChoice(string? value, string first, string second, string third, string description)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        if (normalized == first || normalized == second || normalized == third)
        {
            return normalized;
        }
        throw new ArgumentException(UiText.Format("InvalidNetworkField", description));
    }

}
