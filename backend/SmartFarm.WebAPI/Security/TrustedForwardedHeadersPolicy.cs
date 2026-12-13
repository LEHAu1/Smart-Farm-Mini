using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;

namespace SmartFarm.WebAPI.Security;

/// <summary>
/// Only the local reverse proxy may provide client address/scheme metadata. The
/// proxy must discard caller-supplied forwarding headers and overwrite them from
/// validated ingress metadata before forwarding to the API.
/// </summary>
public static class TrustedForwardedHeadersPolicy
{
    public static void Configure(ForwardedHeadersOptions options)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.RequireHeaderSymmetry = true;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        options.KnownProxies.Add(IPAddress.Loopback);
        options.KnownProxies.Add(IPAddress.IPv6Loopback);
    }
}
