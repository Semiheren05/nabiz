using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Nabiz.App.Readers;

sealed record AdapterInfo(NetworkInterface Interface, IPAddress? Gateway, bool IsWireless)
{
    public string NetworkId => $"{Interface.Id}|{Gateway}";
}

/// <summary>İnternet trafiğinin gerçekten geçtiği ağ bağdaştırıcısını bulur.</summary>
sealed class ActiveAdapter : IDisposable
{
    static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(10);
    AdapterInfo? cached;
    long readAt;
    volatile bool stale = true;

    public ActiveAdapter()
    {
        NetworkChange.NetworkAddressChanged += OnChanged;
        NetworkChange.NetworkAvailabilityChanged += OnChanged;
    }

    void OnChanged(object? sender, EventArgs e) => stale = true;

    public AdapterInfo? Current
    {
        get
        {
            if (!stale && Environment.TickCount64 - readAt < MaxAge.TotalMilliseconds) return cached;
            stale = false;
            readAt = Environment.TickCount64;
            return cached = Find();
        }
    }

    static AdapterInfo? Find()
    {
        const uint OneOneOneOne = 0x01010101;
        if (GetBestInterface(OneOneOneOne, out var index) != 0) return null;

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback
                || !ni.Supports(NetworkInterfaceComponent.IPv4)) continue;
            var ip = ni.GetIPProperties();
            if (ip.GetIPv4Properties()?.Index != index) continue;
            var gateway = ip.GatewayAddresses.Select(g => g.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            return new(ni, gateway, ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
        }
        return null;
    }

    [DllImport("iphlpapi.dll")]
    static extern int GetBestInterface(uint destination, out uint index);

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnChanged;
    }
}
