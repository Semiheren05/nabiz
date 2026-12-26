using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Nabiz.App.Shell;

/// <summary>Nabız çökse ya da zorla kapatılsa bile bağlı süreçleri Windows kapatır.</summary>
static class ChildJob
{
    const int ExtendedLimits = 9;
    const uint KillOnClose = 0x2000;
    static readonly nint Job = Create();

    static nint Create()
    {
        var job = Native.CreateJobObject(0, null);
        var limits = new Native.JobLimits { Flags = KillOnClose };
        if (job == 0 || !Native.SetInformationJobObject(job, ExtendedLimits, ref limits, Marshal.SizeOf<Native.JobLimits>()))
            throw new Win32Exception();
        return job;
    }

    public static void Attach(Process process)
    {
        if (!Native.AssignProcessToJobObject(Job, process.Handle)) throw new Win32Exception();
    }
}
