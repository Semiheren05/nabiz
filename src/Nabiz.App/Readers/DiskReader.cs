using System.IO;

namespace Nabiz.App.Readers;

static class DiskReader
{
    /// <summary>Sabit disklerin doluluk yüzdesi, örnek anahtar: "C:".</summary>
    public static IReadOnlyDictionary<string, double> Read()
    {
        var result = new SortedDictionary<string, double>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (d.DriveType == DriveType.Fixed && d.IsReady && d.TotalSize > 0)
                    result[d.Name.TrimEnd('\\')] = 100.0 * (d.TotalSize - d.TotalFreeSpace) / d.TotalSize;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return result;
    }
}
