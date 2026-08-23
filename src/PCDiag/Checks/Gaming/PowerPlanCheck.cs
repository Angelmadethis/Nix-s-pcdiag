using PCDiag.Core;

namespace PCDiag.Checks.Gaming;

/// <summary>
/// Detects the active Windows power plan and assesses its impact on gaming
/// performance. Balanced and Power Saver plans can reduce CPU frequency during
/// gameplay, causing frame drops. High Performance and Ultimate Performance
/// keep the CPU at maximum frequency.
/// </summary>
public sealed class PowerPlanCheck : DiagnosticCheck
{
    private readonly IPowerPlanSource _source;

    public override string CheckId => "GAME-PWR-001";
    public override string Name => "Power Plan & CPU Throttling";
    public override DiagnosticCategory Category => DiagnosticCategory.Gaming;
    public override string Description =>
        "Checks the active Windows power plan and its potential impact on gaming performance.";

    public PowerPlanCheck(IPowerPlanSource? source = null)
    {
        _source = source ?? new WmiPowerPlanSource();
    }

    private static readonly IReadOnlyList<string> CheckLimitations = new[]
    {
        "This check reads the active power plan name; it does not measure actual CPU frequency behavior.",
        "Custom or OEM power plans may not map to known plan names and are reported as-is.",
        "The plan name alone does not prove throttling — actual CPU frequency depends on BIOS and OS settings.",
        "Some systems override power plan behavior via Group Policy or OEM software."
    };

    protected override DiagnosticResult Run(DiagnosticContext context)
    {
        var snapshot = _source.GetSnapshot();

        if (!snapshot.Available)
        {
            return Unavailable(
                "Power plan information could not be read on this system (Win32_PowerPlan WMI class may not be available).");
        }

        var planName = snapshot.ActivePlanName;
        var (verdict, severity, status) = Classify(planName);

        return BuildResult(
            severity,
            status,
            BuildSummary(verdict, planName),
            detail: BuildDetail(verdict, planName),
            evidence: BuildEvidence(snapshot),
            recommendations: BuildRecommendations(verdict),
            possibleCauses: PossibleCauses(verdict),
            limitations: CheckLimitations,
            confidence: ComputeConfidence(snapshot, verdict));
    }

    private static (PowerPlanVerdict Verdict, DiagnosticSeverity Severity, DiagnosticStatus Status) Classify(string? planName)
    {
        if (string.IsNullOrWhiteSpace(planName))
            return (PowerPlanVerdict.Unknown, DiagnosticSeverity.Info, DiagnosticStatus.Finding);

        var name = planName.Trim();

        if (name.Contains("Ultimate Performance", StringComparison.OrdinalIgnoreCase))
            return (PowerPlanVerdict.UltimatePerformance, DiagnosticSeverity.Healthy, DiagnosticStatus.Passed);

        if (name.Contains("High Performance", StringComparison.OrdinalIgnoreCase)
            || name.Contains("High performance", StringComparison.OrdinalIgnoreCase))
            return (PowerPlanVerdict.HighPerformance, DiagnosticSeverity.Healthy, DiagnosticStatus.Passed);

        if (name.Contains("Balanced", StringComparison.OrdinalIgnoreCase))
            return (PowerPlanVerdict.Balanced, DiagnosticSeverity.Warning, DiagnosticStatus.Finding);

        if (name.Contains("Power Saver", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Power saver", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Battery Saver", StringComparison.OrdinalIgnoreCase))
            return (PowerPlanVerdict.PowerSaver, DiagnosticSeverity.Suspicious, DiagnosticStatus.Finding);

        return (PowerPlanVerdict.Unknown, DiagnosticSeverity.Info, DiagnosticStatus.Finding);
    }

    private static string BuildSummary(PowerPlanVerdict verdict, string? planName)
        => verdict switch
        {
            PowerPlanVerdict.UltimatePerformance =>
                "Ultimate Performance power plan is active — optimal for gaming.",
            PowerPlanVerdict.HighPerformance =>
                "High Performance power plan is active — good for gaming.",
            PowerPlanVerdict.Balanced =>
                "Balanced power plan is active — CPU frequency may drop during gameplay, causing frame drops.",
            PowerPlanVerdict.PowerSaver =>
                "Power Saver power plan is active — significant CPU throttling is likely during gaming.",
            _ => $"Power plan is \"{planName ?? "unknown"}\" — gaming impact is unclear for this plan."
        };

    private static string BuildDetail(PowerPlanVerdict verdict, string? planName)
    {
        var parts = new List<string>
        {
            "The active Windows power plan controls CPU frequency scaling behavior. " +
            "High Performance and Ultimate Performance plans keep the CPU at maximum frequency, " +
            "which is optimal for gaming workloads that require consistent frame delivery."
        };

        if (verdict == PowerPlanVerdict.Balanced)
        {
            parts.Add(
                "The Balanced plan reduces CPU frequency when load is low and ramps up under load. " +
                "This transition can cause brief frame drops when gaming workload spikes, " +
                "especially in CPU-bound scenarios. Switching to High Performance eliminates this transition.");
        }
        else if (verdict == PowerPlanVerdict.PowerSaver)
        {
            parts.Add(
                "The Power Saver plan aggressively reduces CPU frequency to save power. " +
                "This causes sustained CPU throttling during gaming, resulting in consistent frame drops " +
                "and input latency. This plan is not suitable for gaming.");
        }

        return string.Join(" ", parts);
    }

    private IReadOnlyList<DiagnosticEvidence> BuildEvidence(PowerPlanSnapshot snapshot)
    {
        var evidence = new List<DiagnosticEvidence>
        {
            new()
            {
                Description = "Active Power Plan",
                Value = snapshot.ActivePlanName ?? "(unknown)",
                Source = "Win32_PowerPlan (root\\cimv2\\power)"
            }
        };

        if (!string.IsNullOrWhiteSpace(snapshot.ActivePlanId))
        {
            evidence.Add(new DiagnosticEvidence
            {
                Description = "Plan ID",
                Value = snapshot.ActivePlanId
            });
        }

        if (!string.IsNullOrWhiteSpace(snapshot.ActivePlanDescription))
        {
            evidence.Add(new DiagnosticEvidence
            {
                Description = "Plan Description",
                Value = snapshot.ActivePlanDescription
            });
        }

        evidence.Add(new DiagnosticEvidence
        {
            Description = "Gaming Impact Reference",
            Value = "High Performance / Ultimate Performance = optimal; Balanced = CPU frequency transitions may cause frame drops; " +
                    "Power Saver = significant throttling likely.",
            Source = "Windows power plan documentation"
        });

        return evidence;
    }

    private static IReadOnlyList<DiagnosticRecommendation> BuildRecommendations(PowerPlanVerdict verdict)
    {
        if (verdict == PowerPlanVerdict.Balanced)
        {
            return new[]
            {
                new DiagnosticRecommendation
                {
                    Text = "Switch to the High Performance power plan for consistent gaming performance. " +
                           "This prevents CPU frequency transitions that can cause frame drops.",
                    RequiresAdmin = false,
                    Priority = 1
                }
            };
        }

        if (verdict == PowerPlanVerdict.PowerSaver)
        {
            return new[]
            {
                new DiagnosticRecommendation
                {
                    Text = "Switch to the High Performance power plan. Power Saver aggressively throttles CPU frequency, " +
                           "which is incompatible with gaming workloads.",
                    RequiresAdmin = false,
                    Priority = 1
                }
            };
        }

        return Array.Empty<DiagnosticRecommendation>();
    }

    private static IReadOnlyList<string> PossibleCauses(PowerPlanVerdict verdict)
    {
        if (verdict == PowerPlanVerdict.Balanced || verdict == PowerPlanVerdict.PowerSaver)
        {
            return new[]
            {
                "The power plan was set manually or by OEM software.",
                "Group Policy may enforce a specific power plan.",
                "The user may have selected a power-saving mode for battery life."
            };
        }

        return Array.Empty<string>();
    }

    private static double ComputeConfidence(PowerPlanSnapshot snapshot, PowerPlanVerdict verdict)
    {
        if (!snapshot.Available)
            return 0.3;

        if (string.IsNullOrWhiteSpace(snapshot.ActivePlanName))
            return 0.4;

        return verdict switch
        {
            PowerPlanVerdict.UltimatePerformance => 0.95,
            PowerPlanVerdict.HighPerformance => 0.95,
            PowerPlanVerdict.Balanced => 0.9,
            PowerPlanVerdict.PowerSaver => 0.9,
            _ => 0.5
        };
    }
}

internal enum PowerPlanVerdict
{
    UltimatePerformance,
    HighPerformance,
    Balanced,
    PowerSaver,
    Unknown
}
