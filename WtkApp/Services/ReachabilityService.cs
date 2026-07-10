using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace WtkApp.Services;

public sealed class ReachabilityService
{
    private readonly IServer _server;

    public ReachabilityService(IServer server)
    {
        _server = server;
    }

    public ReachabilityInfo GetCurrentInfo()
    {
        var hostName = Dns.GetHostName();
        var serverAddresses = _server.Features
            .Get<IServerAddressesFeature>()?
            .Addresses
            .Select(address => Uri.TryCreate(address, UriKind.Absolute, out var uri) ? uri : null)
            .Where(uri => uri is not null)
            .Cast<Uri>()
            .ToArray() ?? [];

        var reachableUrls = BuildReachableUrls(hostName, serverAddresses);

        return new ReachabilityInfo(
            hostName,
            reachableUrls,
            serverAddresses.Select(address => address.ToString()).ToArray());
    }

    private static IReadOnlyList<ReachableUrl> BuildReachableUrls(string hostName, IReadOnlyList<Uri> serverAddresses)
    {
        var httpBindings = serverAddresses
            .Where(address => string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            .Where(address => IsExternalBinding(address.Host))
            .OrderBy(address => address.Port)
            .ToArray();

        if (httpBindings.Length == 0)
        {
            return [];
        }

        var targets = new List<(string Label, string Host)>
        {
            ($"{hostName} (Rechnername)", hostName)
        };

        targets.AddRange(GetLocalIpv4Addresses().Select(address => (address, address)));

        return httpBindings
            .SelectMany(binding => targets.Select(target => new ReachableUrl(
                target.Label,
                new UriBuilder(Uri.UriSchemeHttp, target.Host, binding.Port).Uri.ToString())))
            .GroupBy(entry => entry.Url, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();
    }

    private static bool IsExternalBinding(string host)
    {
        return host switch
        {
            "0.0.0.0" => true,
            "::" => true,
            "[::]" => true,
            "+" => true,
            "*" => true,
            _ => IPAddress.TryParse(host, out var address) && !IPAddress.IsLoopback(address)
        };
    }

    private static IReadOnlyList<string> GetLocalIpv4Addresses()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up)
            .Where(network => network.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(network => network.GetIPProperties().UnicastAddresses)
            .Select(address => address.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork)
            .Where(address => !IPAddress.IsLoopback(address))
            .Select(address => address.ToString())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(address => address, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public sealed record ReachabilityInfo(
        string HostName,
        IReadOnlyList<ReachableUrl> ReachableUrls,
        IReadOnlyList<string> ServerAddresses);

    public sealed record ReachableUrl(string Label, string Url);
}