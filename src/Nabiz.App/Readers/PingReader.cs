using System.Net;
using System.Net.NetworkInformation;

namespace Nabiz.App.Readers;

/// <summary>Modeme ve iki internet adresine aynı anda ping atar.</summary>
sealed class PingReader : IDisposable
{
    const int TimeoutMs = 1000;
    static readonly IPAddress InternetA = IPAddress.Parse("1.1.1.1"), InternetB = IPAddress.Parse("8.8.8.8");
    readonly Ping gateway = new(), a = new(), b = new();

    public async Task<(double? Gateway, double? A, double? B)> ReadAsync(IPAddress? gatewayAddress)
    {
        var g = Send(gateway, gatewayAddress);
        var x = Send(a, InternetA);
        var y = Send(b, InternetB);
        return (await g, await x, await y);
    }

    static async Task<double?> Send(Ping ping, IPAddress? address)
    {
        if (address is null) return null;
        try
        {
            var reply = await ping.SendPingAsync(address, TimeoutMs);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
        }
        catch (PingException) { return null; }
    }

    public void Dispose() { gateway.Dispose(); a.Dispose(); b.Dispose(); }
}
