namespace Nabiz.Core.Games;

/// <summary>Hile korumalı oyunlar. Kullanıcı açıkça izin vermedikçe yanlarında FPS ölçülmez.</summary>
public static class AntiCheat
{
    static readonly HashSet<string> Games = new(StringComparer.OrdinalIgnoreCase)
    {
        "cs2", "csgo", "VALORANT", "VALORANT-Win64-Shipping", "League of Legends", "FortniteClient-Win64-Shipping",
        "r5apex", "r5apex_dx12", "RustClient", "EscapeFromTarkov", "EscapeFromTarkovArena", "TslGame", "RainbowSix", "RainbowSix_BE",
        "RainbowSix_Vulkan", "cod", "ModernWarfare", "Overwatch", "destiny2", "GTA5", "GTA5_Enhanced", "DayZ_x64", "bf6", "BF2042",
        "RobloxPlayerBeta", "eldenring", "DeadByDaylight-Win64-Shipping", "Marvel-Win64-Shipping", "HuntGame", "deadlock", "dota2",
    };

    /// <summary>Oyun değil, korumanın kendisi. Bunlar için izin verilemez. vgc: Riot Vanguard hizmeti.</summary>
    public static bool IsGuard(string exe) => exe.StartsWith("faceit", StringComparison.OrdinalIgnoreCase) || exe.Equals("vgc", StringComparison.OrdinalIgnoreCase);

    // FiveM'in süreç adı sürüm numarası içerir.
    public static bool IsProtected(string exe) => Games.Contains(exe) || exe.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase);

    /// <summary>Ölçümü durdurması gereken ilk programı bulur; yoksa null döner.</summary>
    public static string? Blocker(IEnumerable<string> running, IReadOnlyCollection<string> allowed)
    {
        var all = running.ToList();
        return all.Find(IsGuard) ?? all.Find(exe => IsProtected(exe) && !allowed.Contains(exe, StringComparer.OrdinalIgnoreCase));
    }
}
