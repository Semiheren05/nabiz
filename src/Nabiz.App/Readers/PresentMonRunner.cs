using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Nabiz.App.Shell;
using Nabiz.Core.Games;

namespace Nabiz.App.Readers;

/// <summary>Bir oyunun karelerini PresentMon ile okur. Oyuna dokunmaz, Windows'un kayıtlarını dinler.</summary>
sealed class PresentMonRunner : IDisposable
{
    const string Sha256 = "809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A";
    const string Session = "--session_name NabizFps";
    static readonly string Tool = Path.Combine(AppContext.BaseDirectory, "tools", "PresentMon-2.6.1-x64.exe");

    readonly Lock gate = new();
    static bool verified;
    Process? process;
    int generation;

    /// <summary>Araç kullanılamıyorsa nedeni; kullanılabiliyorsa null.</summary>
    public static string? Problem()
    {
        // Yalnızca bilgi içindir; araç her çalıştırılmadan önce yeniden denetlenir.
        if (verified) return null;
        try
        {
            using var file = OpenVerified();
            verified = file is not null;
            return file is null ? "FPS aracı değiştirilmiş, bu yüzden çalıştırılmıyor. Nabız'ı yeniden kur." : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "FPS aracı bulunamadı. Nabız'ı tools klasörüyle birlikte kur.";
        }
    }

    /// <summary>Dosya açık kaldığı sürece değiştirilemez; böylece denetlenen dosya ile çalışan dosya aynıdır.</summary>
    static FileStream? OpenVerified()
    {
        var file = new FileStream(Tool, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (Convert.ToHexString(SHA256.HashData(file)) == Sha256) return file;
        file.Dispose();
        return null;
    }

    static Process? Launch(string arguments)
    {
        using var file = OpenVerified();
        if (file is null) return null;
        var p = Process.Start(new ProcessStartInfo(Tool, arguments)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(Tool),
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
        })!;
        try { ChildJob.Attach(p); }
        catch
        {
            // Nabız'a bağlanamayan araç, Nabız çökerse açık kalırdı.
            Kill(p);
            p.Dispose();
            throw;
        }
        return p;
    }

    /// <summary>onFrame ve onFailed arka plan iş parçacığından çağrılır.</summary>
    public void Start(int processId, Action<Frame> onFrame, Action onFailed)
    {
        Stop();
        int mine;
        lock (gate) mine = ++generation;
        new Thread(() => Run(mine, processId, onFrame, onFailed)) { IsBackground = true, Name = "FPS" }.Start();
    }

    void Run(int mine, int processId, Action<Frame> onFrame, Action onFailed)
    {
        try
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                Process? p;
                lock (gate)
                {
                    if (mine != generation) return;
                    p = process = Launch($"--process_id {processId} --output_stdout --no_console_stats --qpc_time_ms --no_track_input {Session} --stop_existing_session");
                }
                if (p is null) break;
                var error = new StringBuilder();
                p.ErrorDataReceived += (_, e) => { if (error.Length < 2000) error.AppendLine(e.Data); };
                p.BeginErrorReadLine();
                using var output = p.StandardOutput;

                var csv = new FrameCsv();
                while (output.ReadLine() is { } line)
                {
                    if (csv.Parse(line) is { } frame) { if (frame.ProcessId == processId) onFrame(frame); }
                    else if (!csv.HeaderValid) { Log.Error("FPS aracı", new InvalidDataException("Beklenen sütunlar yok")); attempt = 2; Kill(p); break; }
                }
                lock (gate) if (mine != generation) return;
                p.WaitForExit(3000);
                p.Dispose();
                Log.Error("FPS aracı", new InvalidOperationException("Beklenmedik biçimde kapandı: " + error.ToString().Trim()));
            }
        }
        catch (Exception e)
        {
            lock (gate) if (mine != generation) return; // Stop kapattı
            Log.Error("FPS aracı", e);
        }
        lock (gate)
        {
            if (mine != generation) return;
            process = null;
        }
        onFailed();
    }

    public void Stop()
    {
        Process? p;
        lock (gate)
        {
            generation++;
            p = process;
            process = null;
        }
        if (p is null) return;
        // Zorla kapatılırsa Windows'taki kayıt oturumu açık kalır; önce oturumu kapat.
        CloseSession();
        if (!p.WaitForExit(2000)) Kill(p);
        p.Dispose();
    }

    /// <summary>Önceki çalışmadan kalmış olabilecek kayıt oturumunu kapatır.</summary>
    public static void CloseSession()
    {
        try
        {
            using var p = Launch($"{Session} --terminate_existing_session");
            if (p is not null && !p.WaitForExit(3000)) Kill(p);
        }
        catch (Exception e) { Log.Error("FPS aracı", e); }
    }

    static void Kill(Process p)
    {
        try { p.Kill(); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
    }

    public void Dispose() => Stop();
}
