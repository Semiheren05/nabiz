using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace Nabiz.App.Shell;

/// <summary>Windows'la birlikte açılma. Yönetici modunda Görev Zamanlayıcı, normalde kullanıcı kaydı kullanılır.</summary>
static class AutoStart
{
    public const string HiddenArgument = "--gizli";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Nabiz";

    /// <returns>Kullanıcıya gösterilecek hata metni; sorun yoksa null.</returns>
    public static string? Apply(bool enabled, bool elevated)
    {
        var exe = Environment.ProcessPath!;
        try
        {
            if (enabled && elevated)
            {
                // Herkesin değiştirebildiği bir dosyayı yönetici olarak otomatik açmak güvenlik açığı olur.
                var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + Path.DirectorySeparatorChar;
                if (!Path.GetFullPath(exe).StartsWith(programFiles, StringComparison.OrdinalIgnoreCase))
                    return "Önce Nabız'ı kurulum programıyla kurman gerekiyor.";
                if (!CreateTask(exe)) return "Başlangıç görevi oluşturulamadı.";
                SetRunKey(null);
                return null;
            }

            if (TaskExists() && Schtasks("/Delete", "/F", "/TN", Name) != 0)
                return "Eski başlangıç görevini silmek için programı yönetici olarak aç.";
            SetRunKey(enabled ? Command(exe) : null);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            Log.Error("başlangıç", e);
            return "Başlangıç ayarı değiştirilemedi.";
        }
    }

    /// <summary>
    /// Kurulu kopya açılınca, başlangıç kaydı eski bir yeri gösteriyorsa düzeltir. Program kaldırılıp ayarlar korunarak
    /// yeniden kurulduysa kayıt silinmiştir; ayar açıksa yeniden yazılır.
    /// </summary>
    public static void Repair(bool wanted)
    {
        var exe = Environment.ProcessPath!;
        var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Nabiz") + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(exe).StartsWith(installed, StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            var old = key?.GetValue(Name) as string;
            if (old is null ? wanted : old != Command(exe)) SetRunKey(Command(exe));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException) { Log.Error("başlangıç", e); }
    }

    public static void DeleteTask()
    {
        if (TaskExists() && Schtasks("/Delete", "/F", "/TN", Name) != 0) throw new InvalidOperationException("Başlangıç görevi silinemedi");
    }

    public static void DeleteRunKey(SecurityIdentifier user)
    {
        using var key = Registry.Users.OpenSubKey($@"{user.Value}\{RunKey}", writable: true);
        key?.DeleteValue(Name, throwOnMissingValue: false);
    }

    static string Command(string exe) => $"\"{exe}\" {HiddenArgument}";

    static void SetRunKey(string? command)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (command is null) key.DeleteValue(Name, throwOnMissingValue: false);
        else key.SetValue(Name, command);
    }

    static bool TaskExists() => Schtasks("/Query", "/TN", Name) == 0;

    static bool CreateTask(string exe)
    {
        var user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name);
        var xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers><LogonTrigger><UserId>{user}</UserId></LogonTrigger></Triggers>
              <Principals><Principal id="A"><UserId>{user}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
              <Settings>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
              </Settings>
              <Actions Context="A"><Exec><Command>{SecurityElement.Escape(exe)}</Command><Arguments>{HiddenArgument}</Arguments></Exec></Actions>
            </Task>
            """;
        // Kurulum klasörünü yalnızca yöneticiler yazabilir; geçici klasördeki dosya araya girilip değiştirilebilirdi.
        var file = Path.Combine(Path.GetDirectoryName(exe)!, "baslangic.xml");
        try
        {
            File.WriteAllText(file, xml, Encoding.Unicode);
            return Schtasks("/Create", "/F", "/TN", Name, "/XML", file) == 0;
        }
        finally { File.Delete(file); }
    }

    static int Schtasks(params string[] args)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
            { CreateNoWindow = true, UseShellExecute = false };
        using var p = Process.Start(info)!;
        p.WaitForExit();
        return p.ExitCode;
    }
}
