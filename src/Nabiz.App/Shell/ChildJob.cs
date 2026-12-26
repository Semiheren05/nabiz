using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Nabiz.App.Shell;

/// <summary>Nabız çökse ya da zorla kapatılsa bile bağlı süreçleri Windows kapatır.</summary>
static class ChildJob
{
    const int ExtendedLimits = 9;
    const uint KillOnClose = 0x2000;
    static nint job;

    static nint Create()
    {
        var created = Native.CreateJobObject(0, null);
        var limits = new Native.JobLimits { Flags = KillOnClose };
        if (created == 0 || !Native.SetInformationJobObject(created, ExtendedLimits, ref limits, Marshal.SizeOf<Native.JobLimits>()))
            throw new Win32Exception();
        return created;
    }

    public static void Attach(Process process)
    {
        if (job == 0) job = Create();
        if (!Native.AssignProcessToJobObject(job, process.Handle)) throw new Win32Exception();
    }
}
