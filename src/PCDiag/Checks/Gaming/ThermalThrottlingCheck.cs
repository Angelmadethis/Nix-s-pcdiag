using PCDiag.Core;

namespace PCDiag.Checks.Gaming;

/// <summary>
/// Detects CPU thermal throttling that causes FPS drops during gaming.
/// Checks thermal zone status and compares CPU clock speed against maximum.
/// Thermal throttling reduces CPU frequency to prevent overheating, causing
/// frame drops and stuttering during sustained gaming loads.
/// </summary>
public sealed class ThermalThrottlingCheck : DiagnosticCheck
{
    private readonly IThermalThrottlingSource _source;

    public override string CheckId => "GAME-THERM-001";
    public override string Name => "Thermal Throttling Detection";
    public override DiagnosticCategory Category => DiagnosticCategory.Gaming;
    public override string Description =>
        "Detects CPU thermal throttling and clock speed reduction that can cause FPS drops during gaming.";

    public ThermalThrottlingCheck(IThermalThrottlingSource? source = null)
    {
        _source = source ?? new WmiThermalThrottlingSource();
    }

    private static readonly IReadOnlyList<string> CheckLimitations = new[]
    {
        "Thermal zone availability is OEM-dependent; not all systems expose thermal zone data via WMI.",
        "Win32_Processor.CurrentClockSpeed may return the base frequency rather than the actual current frequency.",
        "GPU temperature cannot be reliably read via standard WMI — vendor-specific tools are required.",
        "Thermal throttling detection is based on indicators, not direct measurement of throttling state.",
        "A single point-in-time sample may not capture transient thermal events."
    };

    protected override DiagnosticResult Run(DiagnosticContext context)
    {
        var snapshot = _source.GetSnapshot();

        if (!snapshot.ThermalZonesAvailable && !snapshot.CpuClockAvailable)
        {
            return Unavailable(
                "Thermal zone and CPU clock data could not be read on this system. " +
                "Thermal throttling cannot be assessed without this data.");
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
            confidence: ComputeConfidence(snapshot, assessment));
    }

    private static ThermalAssessment Classify(ThermalSnapshot snapshot)
    {
        var throttledZones = new List<ThermalZoneInfo>();
        var highTempZones = new List<ThermalZoneInfo>();

        foreach (var zone in snapshot.ThermalZones)
        {
            if (zone.PercentPassiveLimit is uint pl && pl < 80)
                throttledZones.Add(zone);
            else if (zone.ThrottleReasons is uint tr && tr > 0)
                throttledZones.Add(zone);

            if (zone.TemperatureCelsius is double temp && temp >= 80)
                highTempZones.Add(zone);
        }

        bool? clockThrottled = null;
        if (snapshot.CurrentClockSpeedMHz.HasValue && snapshot.MaxClockSpeedMHz.HasValue
            && snapshot.MaxClockSpeedMHz.Value > 0)
        {
            var ratio = (double)snapshot.CurrentClockSpeedMHz.Value / snapshot.MaxClockSpeedMHz.Value;
            clockThrottled = ratio < 0.85;
        }

        ThermalVerdict verdict;
        if (throttledZones.Count > 0)
            verdict = ThermalVerdict.ActiveThrottling;
        else if (clockThrottled == true)
            verdict = ThermalVerdict.ClockReduced;
        else if (highTempZones.Count > 0)
            verdict = ThermalVerdict.HighTemperature;
        else
            verdict = ThermalVerdict.Normal;

        return new ThermalAssessment
        {
            Verdict = verdict,
            ThrottledZones = throttledZones.AsReadOnly(),
            HighTemperatureZones = highTempZones.AsReadOnly(),
            ClockThrottled = clockThrottled
        };
    }

    private static DiagnosticSeverity ToSeverity(ThermalVerdict verdict)
        => verdict switch
        {
            ThermalVerdict.ActiveThrottling => DiagnosticSeverity.Warning,
            ThermalVerdict.ClockReduced => DiagnosticSeverity.Suspicious,
            ThermalVerdict.HighTemperature => DiagnosticSeverity.Suspicious,
            _ => DiagnosticSeverity.Healthy
        };

    private static string BuildSummary(ThermalAssessment assessment)
    {
        switch (assessment.Verdict)
        {
            case ThermalVerdict.ActiveThrottling:
                return $"Thermal throttling detected in {assessment.ThrottledZones.Count} thermal zone(s) — CPU frequency is being reduced.";

            case ThermalVerdict.ClockReduced:
                return "CPU clock speed is below 85% of maximum — possible thermal throttling.";

            case ThermalVerdict.HighTemperature:
                var maxTemp = assessment.HighTemperatureZones.Max(z => z.TemperatureCelsius ?? 0);
                return $"High CPU temperature detected ({maxTemp:F0}°C) — may throttle under sustained load.";

            default:
                return "No thermal throttling indicators detected.";
        }
    }

    private static string BuildDetail(ThermalAssessment assessment, ThermalSnapshot snapshot)
    {
        var parts = new List<string>
        {
            "Thermal throttling occurs when the CPU reduces its frequency to prevent overheating. " +
            "During gaming, this causes frame drops and stuttering because the CPU cannot maintain " +
            "the clock speed needed for consistent frame delivery."
        };

        if (assessment.Verdict == ThermalVerdict.ActiveThrottling)
        {
            parts.Add(
                $"Thermal zone(s) show active throttling: {string.Join(", ", assessment.ThrottledZones.Select(z => z.Name))}. " +
                "The passive thermal limit is below 80%, meaning the CPU is being thermally constrained.");
        }
        else if (assessment.Verdict == ThermalVerdict.ClockReduced && snapshot.CurrentClockSpeedMHz.HasValue && snapshot.MaxClockSpeedMHz.HasValue)
        {
            var ratio = (double)snapshot.CurrentClockSpeedMHz.Value / snapshot.MaxClockSpeedMHz.Value * 100;
            parts.Add(
                $"CPU is running at {snapshot.CurrentClockSpeedMHz.Value} MHz vs {snapshot.MaxClockSpeedMHz.Value} MHz max " +
                $"({ratio:F0}% of maximum). This may indicate thermal throttling or power limit throttling.");
        }

        parts.Add(
            "Note: This check detects CPU thermal throttling. GPU thermal throttling cannot be detected " +
            "via standard WMI and requires vendor-specific tools (e.g., GPU-Z, HWiNFO).");

        return string.Join(" ", parts);
    }

    private IReadOnlyList<DiagnosticEvidence> BuildEvidence(ThermalSnapshot snapshot, ThermalAssessment assessment)
    {
        var evidence = new List<DiagnosticEvidence>();

        if (snapshot.ThermalZonesAvailable)
        {
            foreach (var zone in snapshot.ThermalZones.OrderByDescending(z => z.TemperatureCelsius ?? 0).Take(5))
            {
                var temp = zone.TemperatureCelsius?.ToString("F0") ?? "N/A";
                var passive = zone.PercentPassiveLimit?.ToString() ?? "N/A";
                var throttle = zone.ThrottleReasons?.ToString() ?? "0";
                evidence.Add(new DiagnosticEvidence
                {
                    Description = $"Thermal Zone: {zone.Name}",
                    Value = $"Temperature: {temp}°C, Passive Limit: {passive}%, Throttle Reasons: {throttle}",
                    Source = "Win32_PerfFormattedData_Counters_ThermalZoneInformation"
                });
            }
        }

        if (snapshot.CpuClockAvailable)
        {
            evidence.Add(new DiagnosticEvidence
            {
                Description = "CPU Clock Speed",
                Value = snapshot.CurrentClockSpeedMHz.HasValue && snapshot.MaxClockSpeedMHz.HasValue
                    ? $"{snapshot.CurrentClockSpeedMHz.Value} MHz current / {snapshot.MaxClockSpeedMHz.Value} MHz max"
                    : "Data unavailable",
                Source = "Win32_Processor"
            });

            if (assessment.ClockThrottled == true)
            {
                var ratio = (double)snapshot.CurrentClockSpeedMHz!.Value / snapshot.MaxClockSpeedMHz!.Value * 100;
                evidence.Add(new DiagnosticEvidence
                {
                    Description = "Clock Speed Ratio",
                    Value = $"CPU running at {ratio:F0}% of maximum — possible throttling",
                    Source = "calculated"
                });
            }
        }

        evidence.Add(new DiagnosticEvidence
        {
            Description = "Gaming Impact Reference",
            Value = "Active throttling = CPU frequency reduced, frame drops likely; " +
                    "High temperature (>80°C) = may throttle under sustained load; " +
                    "Clock <85% of max = possible throttling.",
            Source = "thermal management documentation"
        });

        return evidence;
    }

    private static IReadOnlyList<DiagnosticRecommendation> BuildRecommendations(ThermalAssessment assessment)
    {
        var recommendations = new List<DiagnosticRecommendation>();

        if (assessment.Verdict == ThermalVerdict.ActiveThrottling || assessment.Verdict == ThermalVerdict.HighTemperature)
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Improve case airflow by ensuring intake and exhaust fans are unobstructed. " +
                       "Clean dust filters and heatsinks. Consider improving CPU cooling if temperatures remain high.",
                RequiresAdmin = false,
                Priority = 1
            });
        }

        if (assessment.Verdict == ThermalVerdict.ActiveThrottling)
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Consider repasting the CPU thermal compound if the system is older than 3 years. " +
                       "Thermal paste degradation can cause temperature increases over time.",
                RequiresAdmin = false,
                Priority = 2
            });
        }

        if (assessment.ClockThrottled == true)
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "CPU clock speed is below maximum. Check BIOS settings for power limits (PL1/PL2) " +
                       "and ensure they are not artificially low. Also check for thermal throttling in the BIOS.",
                RequiresAdmin = false,
                Priority = 2
            });
        }

        return recommendations;
    }

    private static IReadOnlyList<string> PossibleCauses(ThermalAssessment assessment)
    {
        if (assessment.Verdict == ThermalVerdict.Normal)
            return Array.Empty<string>();

        return new[]
        {
            "Insufficient case airflow or blocked vents.",
            "Dust buildup on CPU heatsink or fans.",
            "Degraded thermal paste between CPU and heatsink.",
            "Ambient room temperature is high.",
            "CPU power limits (PL1/PL2) are set conservatively in BIOS.",
            "Multi-core boost is causing sustained high temperatures."
        };
    }

    private static double ComputeConfidence(ThermalSnapshot snapshot, ThermalAssessment assessment)
    {
        if (!snapshot.ThermalZonesAvailable && !snapshot.CpuClockAvailable)
            return 0.3;

        if (assessment.Verdict == ThermalVerdict.ActiveThrottling)
            return 0.85;

        if (assessment.Verdict == ThermalVerdict.ClockReduced)
            return 0.6;

        if (assessment.Verdict == ThermalVerdict.HighTemperature)
            return 0.7;

        // Healthy result with thermal zones available = higher confidence
        return snapshot.ThermalZonesAvailable ? 0.8 : 0.5;
    }
}

internal enum ThermalVerdict
{
    Normal,
    HighTemperature,
    ClockReduced,
    ActiveThrottling
}

internal sealed record ThermalAssessment
{
    public ThermalVerdict Verdict { get; init; }
    public IReadOnlyList<ThermalZoneInfo> ThrottledZones { get; init; } = Array.Empty<ThermalZoneInfo>();
    public IReadOnlyList<ThermalZoneInfo> HighTemperatureZones { get; init; } = Array.Empty<ThermalZoneInfo>();
    public bool? ClockThrottled { get; init; }
}
