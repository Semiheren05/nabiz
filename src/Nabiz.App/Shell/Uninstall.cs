using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using Nabiz.Core;

namespace Nabiz.App.Shell;

/// <summary>Kaldırma programının çağırdığı temizlik. Yönetici olarak çalışır, ama oturumdaki kullanıcının kayıtlarını temizler.</summary>
static class Uninstall
{
    public const string Argument = "--kaldir";
    const string Ask = "sor", Data = "veriler", Permission = "izin";
    const int HasPermission = 10;

    /// <returns>0: tamam, 1: bir adım başarısız, 2: geçersiz istek, 10: ("sor" için) FPS izni var.</returns>
    public static int Run(string[] args)
    {
        var options = args[1..];
        if (options is [Ask]) return SessionUser() is { } u && FpsPermission.IsMember(u) ? HasPermission : 0;
        if (options.Any(o => o is not (Data or Permission))) return 2;

        var failed = false;
        void Step(string name, Action work)
        {
            try { work(); }
            catch (Exception e) { failed = true; Log.Error("kaldırma: " + name, e); }
        }

        SecurityIdentifier? user = null;
        Step("kapatma", () => { if (!ExitSignal.Send(TimeSpan.FromSeconds(15))) throw new TimeoutException("Nabız kapanmadı"); });
        Step("ölçüm kaydı", () => Run("logman.exe", "stop", "NabizFps", "-ets"));
        Step("görev", AutoStart.DeleteTask);
        Step("kullanıcı", () => user = SessionUser() ?? throw new InvalidOperationException("Oturumdaki kullanıcı bulunamadı"));
        if (user is null) return 1;

        Step("başlangıç kaydı", () => AutoStart.DeleteRunKey(user));
        if (options.Contains(Permission)) Step("izin", () => { if (!FpsPermission.Change(user, grant: false)) throw new InvalidOperationException("İzin geri alınamadı"); });
        // Günlük de silineceği için en sonda.
        if (options.Contains(Data)) Step("veriler", () =>
        {
            using var folders = Registry.Users.OpenSubKey($@"{user.Value}\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders");
            if (folders?.GetValue("AppData") is string roaming && Path.IsPathFullyQualified(roaming)) DataFolder.Delete(Path.Combine(roaming, "Nabiz"));
        });
        return failed ? 1 : 0;
    }

    /// <summary>Yönetici onayını başka bir hesap vermiş olabilir; Windows oturumunun sahibine bakılır.</summary>
    static SecurityIdentifier? SessionUser()
    {
        const int userName = 5, domainName = 7;
        using var me = Process.GetCurrentProcess();
        string Query(int kind)
        {
            if (!Native.WTSQuerySessionInformation(0, me.SessionId, kind, out var buffer, out _)) return "";
            try { return Marshal.PtrToStringUni(buffer) ?? ""; }
            finally { Native.WTSFreeMemory(buffer); }
        }
        var name = Query(userName);
        if (name == "") return null;
        try { return (SecurityIdentifier)new NTAccount(Query(domainName), name).Translate(typeof(SecurityIdentifier)); }
        catch (IdentityNotMappedException) { return null; }
    }

    static void Run(string tool, params string[] args)
    {
        using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, tool), args) { CreateNoWindow = true, UseShellExecute = false })!;
        p.WaitForExit(5000);
    }
}
