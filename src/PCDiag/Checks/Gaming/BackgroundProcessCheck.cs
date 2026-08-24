using PCDiag.Core;

namespace PCDiag.Checks.Gaming;

/// <summary>
/// Detects high-CPU or high-memory background processes that could interfere
/// with gaming. Background processes competing for CPU time cause frame drops
/// and input latency. High memory usage can trigger paging, causing stuttering.
/// </summary>
public sealed class BackgroundProcessCheck : DiagnosticCheck
{
    private readonly IBackgroundProcessSource _source;

    public override string CheckId => "GAME-PROC-001";
    public override string Name => "Background Process Interference";
    public override DiagnosticCategory Category => DiagnosticCategory.Gaming;
    public override string Description =>
        "Detects high-CPU or high-memory background processes that can interfere with gaming performance.";

    public BackgroundProcessCheck(IBackgroundProcessSource? source = null)
    {
        _source = source ?? new WmiBackgroundProcessSource();
    }

    private static readonly IReadOnlyList<string> CheckLimitations = new[]
    {
        "Process CPU usage is a snapshot at the moment of sampling, not a rolling average; brief spikes are normal.",
        "Process names alone cannot determine whether a process is 'bad' — the data is reported for user judgment.",
        "For multi-core systems, PercentProcessorTime sums across cores (max = core_count × 100), not normalized to 100.",
        "This check identifies candidates for investigation, not definitive causes of gaming issues."
    };

    protected override DiagnosticResult Run(DiagnosticContext context)
    {
        var snapshot = _source.GetSnapshot();

        if (!snapshot.Available)
        {
            return Unavailable(
                "Process data could not be read from performance counters on this system.");
        }

        var assessment = Classify(snapshot);
        var severity = ToSeverity(assessment.Verdict);

        return BuildResult(
            severity,
            severity == DiagnosticSeverity.Healthy ? DiagnosticStatus.Passed : DiagnosticStatus.Finding,
            BuildSummary(assessment),
            detail: BuildDetail(assessment, snapshot),
            evidence: BuildEvidence(snapshot, assessment),
            recommendations: BuildRecommendations(assessment),
            possibleCauses: PossibleCauses(assessment),
            limitations: CheckLimitations,
            confidence: ComputeConfidence(snapshot));
    }

    private static ProcessAssessment Classify(BackgroundProcessSnapshot snapshot)
    {
        var highCpuProcesses = snapshot.TopCpuProcesses
            .Where(p => p.CpuPercent.HasValue && p.CpuPercent.Value > 40)
            .ToList();

        var veryHighCpuProcesses = snapshot.TopCpuProcesses
            .Where(p => p.CpuPercent.HasValue && p.CpuPercent.Value > 60)
            .ToList();

        var highMemoryProcesses = snapshot.TopMemoryProcesses
            .Where(p => p.WorkingSetBytes.HasValue && p.WorkingSetBytes.Value > 500L * 1024 * 1024)
            .ToList();

        var totalCpuHigh = highCpuProcesses.Count >= 3;
        var anyVeryHigh = veryHighCpuProcesses.Count > 0;

        ProcessVerdict verdict;
        if (anyVeryHigh)
            verdict = ProcessVerdict.HighCpuProcess;
        else if (totalCpuHigh)
            verdict = ProcessVerdict.MultipleHighCpu;
        else if (highCpuProcesses.Count > 0)
            verdict = ProcessVerdict.ModerateCpu;
        else if (highMemoryProcesses.Count > 0)
            verdict = ProcessVerdict.HighMemory;
        else
            verdict = ProcessVerdict.Normal;

        return new ProcessAssessment
        {
            Verdict = verdict,
            HighCpuProcesses = highCpuProcesses.AsReadOnly(),
            VeryHighCpuProcesses = veryHighCpuProcesses.AsReadOnly(),
            HighMemoryProcesses = highMemoryProcesses.AsReadOnly()
        };
    }

    private static DiagnosticSeverity ToSeverity(ProcessVerdict verdict)
        => verdict switch
        {
            ProcessVerdict.HighCpuProcess => DiagnosticSeverity.Warning,
            ProcessVerdict.MultipleHighCpu => DiagnosticSeverity.Suspicious,
            ProcessVerdict.ModerateCpu => DiagnosticSeverity.Info,
            ProcessVerdict.HighMemory => DiagnosticSeverity.Info,
            _ => DiagnosticSeverity.Healthy
        };

    private static string BuildSummary(ProcessAssessment assessment)
    {
        switch (assessment.Verdict)
        {
            case ProcessVerdict.HighCpuProcess:
                var top = assessment.VeryHighCpuProcesses.First();
                return $"High CPU process detected: {top.Name} ({top.CpuPercent}% CPU) — likely interfering with gaming.";

            case ProcessVerdict.MultipleHighCpu:
                return $"{assessment.HighCpuProcesses.Count} processes using >40% CPU each — combined load may cause frame drops.";

            case ProcessVerdict.ModerateCpu:
                return $"{assessment.HighCpuProcesses.Count} process(es) with elevated CPU usage detected.";

            case ProcessVerdict.HighMemory:
                var memGb = assessment.HighMemoryProcesses.Sum(p => p.WorkingSetBytes ?? 0) / (1024.0 * 1024 * 1024);
                return $"High memory usage detected: {assessment.HighMemoryProcesses.Count} process(es) using {memGb:F1} GB total.";

            default:
                return "No significant background process activity detected.";
        }
    }

    private static string BuildDetail(ProcessAssessment assessment, BackgroundProcessSnapshot snapshot)
    {
        var parts = new List<string>
        {
            $"Background process activity was sampled from Windows performance counters. " +
            $"There are {snapshot.TotalProcessCount} processes running on {snapshot.ProcessorCount} logical processor(s)."
        };

        if (assessment.VeryHighCpuProcesses.Count > 0)
        {
            parts.Add(
                "A process using more than 60% CPU is very likely to cause frame drops and input latency during gaming. " +
                "Check if this process can be closed, paused, or its priority lowered.");
        }
        else if (assessment.HighCpuProcesses.Count >= 3)
        {
            parts.Add(
                "Multiple processes with elevated CPU usage (>40%) create contention for processor time. " +
                "Even if no single process is dominant, the combined load can cause frame drops.");
        }

        if (assessment.HighMemoryProcesses.Count > 0)
        {
            var totalMb = assessment.HighMemoryProcesses.Sum(p => p.WorkingSetBytes ?? 0) / (1024.0 * 1024);
            parts.Add(
                $"High memory usage ({totalMb:F0} MB across {assessment.HighMemoryProcesses.Count} process(es)) " +
                "can trigger paging, causing stuttering during gaming.");
        }

        return string.Join(" ", parts);
    }

    private IReadOnlyList<DiagnosticEvidence> BuildEvidence(BackgroundProcessSnapshot snapshot, ProcessAssessment assessment)
    {
        var evidence = new List<DiagnosticEvidence>
        {
            new()
            {
                Description = "Sample Summary",
                Value = $"{snapshot.TotalProcessCount} processes on {snapshot.ProcessorCount} logical processor(s)",
                Source = "Win32_PerfFormattedData_PerfProc_Process"
            }
        };

        foreach (var proc in snapshot.TopCpuProcesses.Take(10))
        {
            var cpu = proc.CpuPercent?.ToString() ?? "N/A";
            var memMb = proc.WorkingSetBytes.HasValue ? $"{proc.WorkingSetBytes.Value / (1024.0 * 1024):F0} MB" : "N/A";
            evidence.Add(new DiagnosticEvidence
            {
                Description = $"Top CPU Process: {proc.Name}",
                Value = $"CPU: {cpu}%, Memory: {memMb}, Threads: {proc.ThreadCount ?? 0}",
                Source = $"PID {proc.ProcessId ?? 0}"
            });
        }

        if (assessment.HighMemoryProcesses.Count > 0)
        {
            foreach (var proc in assessment.HighMemoryProcesses.Take(5))
            {
                var memMb = proc.WorkingSetBytes.HasValue ? $"{proc.WorkingSetBytes.Value / (1024.0 * 1024):F0} MB" : "N/A";
                evidence.Add(new DiagnosticEvidence
                {
                    Description = $"High Memory Process: {proc.Name}",
                    Value = $"Memory: {memMb}, CPU: {proc.CpuPercent ?? 0}%",
                    Source = $"PID {proc.ProcessId ?? 0}"
                });
            }
        }

        return evidence;
    }

    private static IReadOnlyList<DiagnosticRecommendation> BuildRecommendations(ProcessAssessment assessment)
    {
        var recommendations = new List<DiagnosticRecommendation>();

        if (assessment.VeryHighCpuProcesses.Count > 0)
        {
            var proc = assessment.VeryHighCpuProcesses.First();
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = $"Process \"{proc.Name}\" is using {proc.CpuPercent}% CPU. Close or pause this process before gaming, " +
                       $"or set its CPU affinity to exclude gaming cores.",
                RequiresAdmin = false,
                Priority = 1
            });
        }

        if (assessment.HighMemoryProcesses.Count > 0)
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "High memory usage from background processes can cause paging and stuttering. " +
                       "Close unnecessary applications before gaming to free memory.",
                RequiresAdmin = false,
                Priority = 2
            });
        }

        if (assessment.Verdict == ProcessVerdict.MultipleHighCpu)
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Multiple processes are competing for CPU time. Close unnecessary background applications " +
                       "before gaming to reduce frame drops.",
                RequiresAdmin = false,
                Priority = 1
            });
        }

        return recommendations;
    }

    private static IReadOnlyList<string> PossibleCauses(ProcessAssessment assessment)
    {
        if (assessment.Verdict == ProcessVerdict.Normal)
            return Array.Empty<string>();

        return new[]
        {
            "Background applications, updaters, or system services consuming CPU/memory.",
            "Browser tabs with active content (video, animations, WebRTC).",
            "Antivirus scans or Windows Update running in the background.",
            "Cloud sync services (OneDrive, Dropbox, Google Drive) syncing files."
        };
    }

    private static double ComputeConfidence(BackgroundProcessSnapshot snapshot)
    {
        if (!snapshot.Available)
            return 0.3;

        return snapshot.TotalProcessCount > 50 ? 0.85 : 0.75;
    }
}

internal enum ProcessVerdict
{
    Normal,
    ModerateCpu,
    HighCpuProcess,
    MultipleHighCpu,
    HighMemory
}

internal sealed record ProcessAssessment
{
    public ProcessVerdict Verdict { get; init; }
    public IReadOnlyList<ProcessInfo> HighCpuProcesses { get; init; } = Array.Empty<ProcessInfo>();
    public IReadOnlyList<ProcessInfo> VeryHighCpuProcesses { get; init; } = Array.Empty<ProcessInfo>();
    public IReadOnlyList<ProcessInfo> HighMemoryProcesses { get; init; } = Array.Empty<ProcessInfo>();
}
