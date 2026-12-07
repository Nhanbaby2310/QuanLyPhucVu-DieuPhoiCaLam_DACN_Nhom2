using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using DACS_Nhom19.Options;

namespace DACS_Nhom19.Services.Attendance;

public static class AttendancePublicUrl
{
    public static string Resolve(HttpRequest request, AttendanceOptions options,
        Func<string?>? findLanAddress = null)
    {
        if (!string.IsNullOrWhiteSpace(options.PublicBaseUrl))
        {
            var configured = new Uri(options.PublicBaseUrl);
            if (!options.UseLanAddressForLocalRequests || !configured.IsLoopback)
                return options.PublicBaseUrl.TrimEnd('/');
        }

        string current = $"{request.Scheme}://{request.Host}";
        if (!options.UseLanAddressForLocalRequests ||
            !Uri.TryCreate(current, UriKind.Absolute, out var origin) || !origin.IsLoopback)
            return current;

        string? address = (findLanAddress ?? FindLanAddress)();
        return address == null ? current : $"http://{address}:{options.LanHttpPort}";
    }

    private static string? FindLanAddress()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(x => x.OperationalStatus == OperationalStatus.Up &&
                    x.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet)
                .OrderBy(x => x.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1)
                .Where(x => x.GetIPProperties().GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                .SelectMany(x => x.GetIPProperties().UnicastAddresses)
                .Select(x => x.Address)
                .FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(x) && !x.ToString().StartsWith("169.254."))?.ToString();
        }
        catch (NetworkInformationException)
        {
            return null;
        }
    }
}
