using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;

namespace BrutalEngine.Core.Pipeline;

/// <summary>
/// Detects GPU, CPU, and system hardware for the status panel.
/// Works on Windows via WMI.
/// </summary>
public static class HardwareInfo
{
    public static string GpuName { get; private set; } = "Unknown GPU";
    public static string GpuDriver { get; private set; } = "";
    public static long GpuVramMb { get; private set; }
    public static string CpuName { get; private set; } = "Unknown CPU";
    public static int CpuCores { get; private set; }
    public static int CpuThreads { get; private set; }
    public static long TotalRamMb { get; private set; }
    public static string GpuVendor { get; private set; } = "Unknown";

    public static void Detect()
    {
        try { DetectGpu(); } catch { /* graceful fallback */ }
        try { DetectCpu(); } catch { /* graceful fallback */ }
        try { DetectRam(); } catch { /* graceful fallback */ }
    }

    private static void DetectGpu()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;

        using var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController");
        foreach (ManagementObject obj in searcher.Get())
        {
            GpuName = obj["Name"]?.ToString() ?? "Unknown GPU";
            GpuDriver = obj["DriverVersion"]?.ToString() ?? "";
            if (obj["AdapterRAM"] is uint vram)
                GpuVramMb = vram / (1024 * 1024);
            else if (obj["AdapterRAM"] is long vramL)
                GpuVramMb = vramL / (1024 * 1024);

            // Detect vendor
            var nameLower = GpuName.ToLowerInvariant();
            if (nameLower.Contains("nvidia") || nameLower.Contains("geforce") || nameLower.Contains("rtx") || nameLower.Contains("gtx"))
                GpuVendor = "NVIDIA";
            else if (nameLower.Contains("amd") || nameLower.Contains("radeon"))
                GpuVendor = "AMD";
            else if (nameLower.Contains("intel") || nameLower.Contains("uhd") || nameLower.Contains("iris") || nameLower.Contains("arc"))
                GpuVendor = "Intel";

            break; // Use primary GPU
        }
    }

    private static void DetectCpu()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;

        using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, ThreadCount FROM Win32_Processor");
        foreach (ManagementObject obj in searcher.Get())
        {
            CpuName = obj["Name"]?.ToString()?.Trim() ?? "Unknown CPU";
            CpuCores = Convert.ToInt32(obj["NumberOfCores"] ?? 0);
            CpuThreads = Convert.ToInt32(obj["ThreadCount"] ?? 0);
            break;
        }
    }

    private static void DetectRam()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return;

        using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
        foreach (ManagementObject obj in searcher.Get())
        {
            if (obj["TotalPhysicalMemory"] is ulong ram)
                TotalRamMb = (long)(ram / (1024 * 1024));
            break;
        }
    }

    public static string GetSummary() =>
        $"GPU: {GpuName} ({GpuVendor}) [{GpuVramMb} MB VRAM]\n" +
        $"CPU: {CpuName} [{CpuCores}C/{CpuThreads}T]\n" +
        $"RAM: {TotalRamMb / 1024.0:F1} GB";
}
