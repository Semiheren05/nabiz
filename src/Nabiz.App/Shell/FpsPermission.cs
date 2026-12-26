using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Nabiz.App.Shell;

enum FpsAccess { None, NeedsSignOut, Ready }

/// <summary>PresentMon'un gerektirdiği "Performans Günlüğü Kullanıcıları" üyeliği.</summary>
static class FpsPermission
{
    public const string Argument = "--fps-izni";
    const int AlreadyMember = 1378, NotMember = 1377;
    static readonly SecurityIdentifier Group = new("S-1-5-32-559");

    public static FpsAccess State
    {
        get
        {
            using var me = WindowsIdentity.GetCurrent();
            if (Elevation.IsAdmin || new WindowsPrincipal(me).IsInRole(Group)) return FpsAccess.Ready;
            return IsMember(me.User!) ? FpsAccess.NeedsSignOut : FpsAccess.None;
        }
    }

    /// <summary>Yönetici onayı ister. Onay verilmezse null, işlem başarısızsa false döner.</summary>
    public static async Task<bool?> RequestAsync(bool grant)
    {
        using var me = WindowsIdentity.GetCurrent();
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"{Argument} {(grant ? "ver" : "al")} {me.User!.Value}")
                { UseShellExecute = true, Verb = "runas" });
            if (p is null) return false;
            await p.WaitForExitAsync();
            return p.ExitCode == 0;
        }
        catch (Win32Exception) { return null; }
    }

    /// <summary>Yönetici olarak açılan kopyanın tek işi. Onayı başka bir yönetici verebileceği için hesap kimliği dışarıdan gelir.</summary>
    public static int RunElevated(string[] args)
    {
        if (args is not [Argument, "ver" or "al", var text]) return 2;
        SecurityIdentifier user;
        try { user = new(text); }
        catch (ArgumentException) { return 2; }
        // S-1-12-1: iş ya da okul (Entra) hesabı
        if (!user.IsAccountSid() && !user.Value.StartsWith("S-1-12-1-", StringComparison.Ordinal)) return 2;
        return Change(user, args[1] == "ver") ? 0 : 3;
    }

    public static bool Change(SecurityIdentifier user, bool grant)
    {
        var bytes = new byte[user.BinaryLength];
        user.GetBinaryForm(bytes, 0);
        var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var sid = pin.AddrOfPinnedObject();
            var result = grant
                ? Native.NetLocalGroupAddMembers(null, GroupName, 0, ref sid, 1)
                : Native.NetLocalGroupDelMembers(null, GroupName, 0, ref sid, 1);
            return result is 0 or AlreadyMember or NotMember;
        }
        finally { pin.Free(); }
    }

    /// <summary>Grubun adı Windows'un diline göre değişir.</summary>
    static string GroupName => ((NTAccount)Group.Translate(typeof(NTAccount))).Value.Split('\\')[^1];

    public static bool IsMember(SecurityIdentifier user)
    {
        nint buffer = 0;
        try
        {
            if (Native.NetLocalGroupGetMembers(null, GroupName, 0, out buffer, -1, out var read, out _, 0) != 0) return false;
            return Enumerable.Range(0, read).Any(i => new SecurityIdentifier(Marshal.ReadIntPtr(buffer, i * nint.Size)) == user);
        }
        finally { if (buffer != 0) Native.NetApiBufferFree(buffer); }
    }
}
