namespace Nabiz.Core;

/// <summary>Bir saniyelik ping ölçümü. Cevap gelmeyen adres null olur.</summary>
public sealed record PingSample(DateTimeOffset Time, bool AdapterConnected, bool IsWireless,
    double? GatewayMs, double? InternetAMs, double? InternetBMs, double DownMbps, double UpMbps);

/// <summary>Donanım değerleri. Okunamayan değer null olur.</summary>
public sealed record HardwareReading(double? CpuTemp, double? CpuLoad, double? GpuTemp, double? GpuLoad,
    double? GpuMemUsedMb, double? GpuMemTotalMb, double? RamUsedGb, double? RamTotalGb);
