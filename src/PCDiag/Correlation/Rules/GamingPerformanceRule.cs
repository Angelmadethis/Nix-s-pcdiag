using PCDiag.Core;

namespace PCDiag.Correlation.Rules;

/// <summary>
/// Detects when multiple gaming-relevant checks report findings simultaneously.
/// Combines gaming-specific checks (power plan, graphics settings, background
/// processes, thermal throttling) with hardware and network checks that directly
/// affect gaming (driver stability, interrupt/DPC activity, packet loss).
/// Two or more concurrent findings indicate cumulative gaming impact.
/// </summary>
public sealed class GamingPerformanceRule : ICorrelationRule
{
    private static readonly string[] GamingCheckIds =
    {
        "GAME-PWR-001", "GAME-GFX-001", "GAME-PROC-001", "GAME-THERM-001",
        "HW-LAT-001", "HW-DRV-001", "NET-LOSS-001", "PERF-MEM-001"
    };

    private const int MinimumFindings = 2;

    public IReadOnlyList<DiagnosticCorrelation> Analyze(IReadOnlyList<DiagnosticResult> results)
    {
        var gamingFindings = results
            .Where(r => r.Status == DiagnosticStatus.Finding && GamingCheckIds.Contains(r.CheckId))
            .ToList();

        if (gamingFindings.Count < MinimumFindings)
            return Array.Empty<DiagnosticCorrelation>();

        var involved = gamingFindings;
        var worst = involved.MaxBy(r => r.Severity)!;
        var minConfidence = involved.Min(r => r.Confidence);
        var confidence = Math.Round(minConfidence * 0.8, 2);

        var evidence = involved
            .SelectMany(r => r.Evidence)
            .GroupBy(e => e.Description)
            .Select(g => g.First())
            .ToList();

        var summary = BuildSummary(involved);
        var detail = BuildDetail(involved);
        var recommendations = BuildRecommendations(involved);
        var rootCauses = BuildRootCauses(involved);

        return new[]
        {
            new DiagnosticCorrelation
            {
                Id = "CORR-GAME-001",
                Title = "Gaming Performance Impact",
                Summary = summary,
                Detail = detail,
                Confidence = confidence,
                Severity = worst.Severity,
                RelatedCheckIds = involved.Select(r => r.CheckId).Distinct().ToArray(),
                ConsolidatedEvidence = evidence,
                Recommendations = recommendations,
                RootCauses = rootCauses
            }
        };
    }

    private static string BuildSummary(IReadOnlyList<DiagnosticResult> findings)
    {
        var count = findings.Count;
        var checkNames = findings.Select(f => f.Name).ToList();

        if (count == 2)
            return $"Two gaming-related issues detected ({checkNames[0]} + {checkNames[1]}) — combined impact on gaming performance.";

        return $"{count} gaming-related issues detected simultaneously — cumulative impact on gaming performance.";
    }

    private static string BuildDetail(IReadOnlyList<DiagnosticResult> findings)
    {
        var parts = new List<string>
        {
            "Multiple factors affecting gaming performance were detected at the same time. " +
            "While each issue alone may have a limited effect, their combination can significantly " +
            "degrade gaming performance through frame drops, stuttering, input latency, or network lag."
        };

        var categories = findings.Select(f => f.Category).Distinct().ToList();
        if (categories.Count > 1)
        {
            var catNames = string.Join(" and ", categories.Select(c => c.ToString()));
            parts.Add($"Issues span {catNames} categories, indicating a systemic pattern rather than isolated problems.");
        }

        return string.Join(" ", parts);
    }

    private static IReadOnlyList<DiagnosticRecommendation> BuildRecommendations(IReadOnlyList<DiagnosticResult> findings)
    {
        var recommendations = new List<DiagnosticRecommendation>();

        if (findings.Any(f => f.CheckId == "GAME-PWR-001"))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Switch to High Performance power plan to prevent CPU frequency throttling during gaming.",
                RequiresAdmin = false,
                Priority = 1
            });
        }

        if (findings.Any(f => f.CheckId == "GAME-GFX-001"))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Disable Game DVR background recording to free GPU/CPU resources for gaming.",
                RequiresAdmin = false,
                Priority = 1
            });
        }

        if (findings.Any(f => f.CheckId == "GAME-PROC-001"))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Close unnecessary background applications before gaming to reduce CPU/memory contention.",
                RequiresAdmin = false,
                Priority = 1
            });
        }

        if (findings.Any(f => f.CheckId == "GAME-THERM-001"))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Improve cooling to prevent thermal throttling — clean dust, improve airflow, or check thermal paste.",
                RequiresAdmin = false,
                Priority = 2
            });
        }

        if (findings.Any(f => f.CheckId == "HW-LAT-001"))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Elevated interrupt/DPC activity detected — run LatencyMon as administrator to identify the specific driver causing latency.",
                RequiresAdmin = true,
                Priority = 2
            });
        }

        if (findings.Any(f => f.CheckId == "NET-LOSS-001"))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Network packet loss or high latency detected — check network adapter driver, cable, and router.",
                RequiresAdmin = false,
                Priority = 2
            });
        }

        return recommendations;
    }

    private static IReadOnlyList<string> BuildRootCauses(IReadOnlyList<DiagnosticResult> findings)
    {
        var causes = new List<string>();

        if (findings.Any(f => f.CheckId == "GAME-PWR-001"))
            causes.Add("Power plan is not set to High Performance, causing CPU frequency transitions.");

        if (findings.Any(f => f.CheckId == "GAME-GFX-001"))
            causes.Add("Game DVR or other graphics settings are consuming GPU/CPU resources.");

        if (findings.Any(f => f.CheckId == "GAME-PROC-001"))
            causes.Add("Background processes are competing for CPU time and memory.");

        if (findings.Any(f => f.CheckId == "GAME-THERM-001"))
            causes.Add("CPU is thermally throttling, reducing frequency to prevent overheating.");

        if (findings.Any(f => f.CheckId == "HW-LAT-001"))
            causes.Add("A driver or device is generating excessive interrupt/DPC activity.");

        if (findings.Any(f => f.CheckId == "HW-DRV-001"))
            causes.Add("GPU driver instability or display driver resets (TDR) are occurring.");

        if (findings.Any(f => f.CheckId == "NET-LOSS-001"))
            causes.Add("Network packet loss or high latency is affecting online gaming.");

        if (findings.Any(f => f.CheckId == "PERF-MEM-001"))
            causes.Add("Memory pressure is causing paging and stuttering.");

        return causes;
    }
}
