using LibreHardwareMonitor.Hardware;
using Nabiz.Core;

namespace Nabiz.App.Readers;

/// <summary>İşlemci, ekran kartı ve RAM değerlerini okur. Tek iş parçacığından kullanılmalıdır.</summary>
sealed class HardwareReader : IDisposable
{
    readonly Computer computer = new() { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true };
    IHardware? cpu, gpu, memory;
    bool opened;

    public HardwareReading Read()
    {
        if (!opened) Open();
        cpu?.Update();
        gpu?.Update();
        memory?.Update();

        var ramUsed = Value(memory, SensorType.Data, "Memory Used");
        return new(
            CpuTemp: Positive(Value(cpu, SensorType.Temperature, "Core (Tctl/Tdie)", "CPU Package", "Core Average")),
            CpuLoad: Value(cpu, SensorType.Load, "CPU Total"),
            GpuTemp: Positive(Value(gpu, SensorType.Temperature, "GPU Core")),
            GpuLoad: Value(gpu, SensorType.Load, "GPU Core", "D3D 3D"),
            GpuMemUsedMb: Value(gpu, SensorType.SmallData, "GPU Memory Used", "D3D Dedicated Memory Used"),
            GpuMemTotalMb: Positive(Value(gpu, SensorType.SmallData, "GPU Memory Total", "D3D Dedicated Memory Total")),
            RamUsedGb: ramUsed,
            RamTotalGb: ramUsed + Value(memory, SensorType.Data, "Memory Available"));
    }

    void Open()
    {
        computer.Open();
        opened = true;
        foreach (var h in computer.Hardware) h.Update();
        cpu = computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        memory = computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Memory && h.Name == "Total Memory");
        // Dizüstülerde iki kart olabilir; oyun kartı belleği büyük olandır.
        gpu = computer.Hardware
            .Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            .MaxBy(h => Value(h, SensorType.SmallData, "GPU Memory Total", "D3D Dedicated Memory Total") ?? 0);
    }

    static double? Value(IHardware? hardware, SensorType type, params string[] names)
    {
        if (hardware is null) return null;
        foreach (var name in names)
            if (hardware.Sensors.FirstOrDefault(s => s.SensorType == type && s.Name == name)?.Value is { } v && float.IsFinite(v))
                return v;
        return null;
    }

    // Yönetici izni yokken sıcaklık 0 döner; bu gerçek bir değer değildir.
    static double? Positive(double? v) => v > 0 ? v : null;

    public void Dispose() { if (opened) computer.Close(); }
}
