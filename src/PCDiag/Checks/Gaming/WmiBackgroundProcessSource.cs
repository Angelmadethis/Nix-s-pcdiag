using PCDiag.Infrastructure;

namespace PCDiag.Checks.Gaming;

/// <summary>
/// Reads background process information from WMI (Win32_PerfFormattedData_PerfProc_Process).
/// Read-only; never throws.
/// </summary>
public sealed class WmiBackgroundProcessSource : IBackgroundProcessSource
{
    public BackgroundProcessSnapshot GetSnapshot()
    {
        var rows = WmiQuery.Query(
            "SELECT Name, IDProcess, PercentProcessorTime, WorkingSetPrivate, ThreadCount " +
            "FROM Win32_PerfFormattedData_PerfProc_Process");

        if (rows.Count == 0)
            return new BackgroundProcessSnapshot { Available = false };

        var processes = new List<ProcessInfo>();
        foreach (var row in rows)
        {
            var name = WmiQuery.GetString(row, "Name");
            if (string.IsNullOrEmpty(name) || name == "_Total" || name == "Idle" || name == "System")
                continue;

            processes.Add(new ProcessInfo
            {
                Name = name,
                ProcessId = WmiQuery.GetInt32(row, "IDProcess"),
                CpuPercent = WmiQuery.GetInt32(row, "PercentProcessorTime") is int cpu ? (uint)cpu : null,
                WorkingSetBytes = WmiQuery.GetInt64(row, "WorkingSetPrivate"),
                ThreadCount = WmiQuery.GetInt32(row, "ThreadCount") is int threads ? (uint)threads : null
            });
        }

        var topCpu = processes
            .Where(p => p.CpuPercent.HasValue)
            .OrderByDescending(p => p.CpuPercent!.Value)
            .Take(15)
            .ToList();

        var topMemory = processes
            .Where(p => p.WorkingSetBytes.HasValue)
            .OrderByDescending(p => p.WorkingSetBytes!.Value)
            .Take(15)
            .ToList();

        return new BackgroundProcessSnapshot
        {
            TopCpuProcesses = topCpu.AsReadOnly(),
            TopMemoryProcesses = topMemory.AsReadOnly(),
            TotalProcessCount = processes.Count,
            ProcessorCount = Environment.ProcessorCount,
            Available = true
        };
    }
}
