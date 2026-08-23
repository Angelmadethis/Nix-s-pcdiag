namespace PCDiag.Checks.Gaming;

/// <summary>
/// Supplies background process information for gaming diagnostics.
/// Read-only and never throws; missing data is reported via availability flags.
/// </summary>
public interface IBackgroundProcessSource
{
    BackgroundProcessSnapshot GetSnapshot();
}

/// <summary>Snapshot of background process activity.</summary>
public sealed record BackgroundProcessSnapshot
{
    /// <summary>Top CPU-consuming processes, sorted by CPU% descending.</summary>
    public IReadOnlyList<ProcessInfo> TopCpuProcesses { get; init; } = Array.Empty<ProcessInfo>();

    /// <summary>Top memory-consuming processes, sorted by memory descending.</summary>
    public IReadOnlyList<ProcessInfo> TopMemoryProcesses { get; init; } = Array.Empty<ProcessInfo>();

    /// <summary>Total number of processes running.</summary>
    public int TotalProcessCount { get; init; }

    /// <summary>Number of logical processors (for normalizing CPU%).</summary>
    public int ProcessorCount { get; init; }

    /// <summary>True when process data could be read.</summary>
    public bool Available { get; init; }
}

/// <summary>Information about a single process.</summary>
public sealed record ProcessInfo
{
    public string Name { get; init; } = "";
    public int? ProcessId { get; init; }
    public uint? CpuPercent { get; init; }
    public long? WorkingSetBytes { get; init; }
    public uint? ThreadCount { get; init; }
}
