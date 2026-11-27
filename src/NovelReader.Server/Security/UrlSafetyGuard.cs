using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;

namespace NovelReader.Server.Security;

public sealed class UrlSafetyGuard
{
    private readonly HashSet<string> _allowedHosts;

    public UrlSafetyGuard(IOptions<ScrapingOptions> options)
    {
        _allowedHosts = new HashSet<string>(
            options.Value.AllowedHosts.Select(h => h.Trim().TrimEnd('.').ToLowerInvariant()),
            StringComparer.OrdinalIgnoreCase);
    }

    public Uri EnsureAllowedUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            throw new UrlNotAllowedException("Enter a valid absolute http or https URL.");
        }

        return EnsureAllowedUrl(uri);
    }

    public Uri EnsureAllowedUrl(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new UrlNotAllowedException("Only http and https URLs are allowed.");
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new UrlNotAllowedException("URLs with credentials are not allowed.");
        }

        var host = uri.IdnHost.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrEmpty(host))
        {
            throw new UrlNotAllowedException("The URL host is not allowed.");
        }

        if (IPAddress.TryParse(host, out var literal))
        {
            if (IsBlockedAddress(literal))
            {
                throw new UrlNotAllowedException("Private or loopback addresses are not allowed.");
            }

            throw new UrlNotAllowedException("The URL host is not on the allowlist.");
        }

        if (!_allowedHosts.Contains(host))
        {
            throw new UrlNotAllowedException("The URL host is not on the allowlist.");
        }

        return uri;
    }

    public void EnsureResolvedAddressesArePublic(IEnumerable<IPAddress> addresses)
    {
        var listed = addresses.ToList();
        if (listed.Count == 0)
        {
            throw new UrlNotAllowedException("The host could not be resolved.");
        }

        if (listed.Any(IsBlockedAddress))
        {
            throw new UrlNotAllowedException("The host resolves to a private or loopback address.");
        }
    }

    public static bool IsBlockedAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address) || Equals(address, IPAddress.Any) || Equals(address, IPAddress.IPv6Any))
        {
            return true;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return IsBlockedAddress(address.MapToIPv4());
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return address.IsIPv6LinkLocal
                || address.IsIPv6SiteLocal
                || address.IsIPv6UniqueLocal
                || address.IsIPv6Multicast;
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return true;
        }

        var b = address.GetAddressBytes();
        return b[0] switch
        {
            0 => true,
            10 => true,
            127 => true,
            169 when b[1] == 254 => true,
            172 when b[1] >= 16 && b[1] <= 31 => true,
            192 when b[1] == 168 => true,
            100 when b[1] >= 64 && b[1] <= 127 => true,
            >= 224 => true,
            _ => false
        };
    }
}

public sealed class UrlNotAllowedException : InvalidOperationException
{
    public UrlNotAllowedException(string message) : base(message)
    {
    }
}
