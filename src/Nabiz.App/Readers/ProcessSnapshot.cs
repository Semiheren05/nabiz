using System.Runtime.InteropServices;

namespace Nabiz.App.Readers;

/// <summary>Start ve CpuTicks 100 nanosaniyedir. PrivateBytes, Görev Yöneticisi'nin gösterdiği bellektir.</summary>
readonly record struct ProcessEntry(int Id, int ParentId, string Name, long Start, long CpuTicks, long PrivateBytes);

/// <summary>
/// Süreç listesini Windows'tan tek seferde ister. Hiçbir süreci açmaz; hile korumaları, oyunlarını açan programları şüpheli sayar.
/// </summary>
static class ProcessSnapshot
{
    const int SystemProcessInformation = 5, TooSmall = unchecked((int)0xC0000004);
    static int size = 1 << 20;

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int kind, nint buffer, int length, out int needed);

    public static IReadOnlyList<ProcessEntry> Read()
    {
        while (true)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                var status = NtQuerySystemInformation(SystemProcessInformation, buffer, size, out var needed);
                // Liste bu arada büyüyebilir; biraz pay bırakılır.
                if (status == TooSmall) { size = Math.Max(size * 2, needed + (1 << 16)); continue; }
                return status < 0 ? [] : Parse(buffer);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }

    /// <summary>64 bit SYSTEM_PROCESS_INFORMATION; program yalnızca x64 çalışır.</summary>
    static List<ProcessEntry> Parse(nint entry)
    {
        var all = new List<ProcessEntry>();
        while (true)
        {
            var id = (int)Marshal.ReadInt64(entry, 80);
            if (id != 0)
            {
                var length = Marshal.ReadInt16(entry, 56) / 2;
                var text = Marshal.ReadIntPtr(entry, 64);
                var name = text == 0 ? "" : Marshal.PtrToStringUni(text, length);
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
                all.Add(new(id, (int)Marshal.ReadInt64(entry, 88), name, Marshal.ReadInt64(entry, 32),
                    Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48), Marshal.ReadInt64(entry, 8)));
            }
            var next = Marshal.ReadInt32(entry, 0);
            if (next == 0) return all;
            entry += next;
        }
    }

    public static string? NameOf(int id)
    {
        foreach (var p in Read()) if (p.Id == id) return p.Name;
        return null;
    }
}
