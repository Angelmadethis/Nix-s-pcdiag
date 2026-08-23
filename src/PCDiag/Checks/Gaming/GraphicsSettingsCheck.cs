using PCDiag.Core;

namespace PCDiag.Checks.Gaming;

/// <summary>
/// Detects Game DVR, Game Mode, and Hardware-accelerated GPU scheduling (HAGS)
/// settings that affect gaming performance. Game DVR background recording
/// consumes GPU encoding resources and CPU cycles, causing FPS drops and stuttering.
/// </summary>
public sealed class GraphicsSettingsCheck : DiagnosticCheck
{
    private readonly IGraphicsSettingsSource _source;

    public override string CheckId => "GAME-GFX-001";
    public override string Name => "Graphics Settings for Gaming";
    public override DiagnosticCategory Category => DiagnosticCategory.Gaming;
    public override string Description =>
        "Checks Game DVR, Game Mode, and HAGS settings that can affect gaming performance.";

    public GraphicsSettingsCheck(IGraphicsSettingsSource? source = null)
    {
        _source = source ?? new RegistryGraphicsSettingsSource();
    }

    private static readonly IReadOnlyList<string> CheckLimitations = new[]
    {
        "Registry values may not exist if the user has never toggled these settings; Windows applies internal defaults.",
        "A missing registry key does not necessarily mean the feature is disabled.",
        "Game Mode impact varies by system — it can help on some configurations and cause issues on others.",
        "HAGS requires admin privileges to read and may not be available on all systems.",
        "This check reports setting state, not whether a setting is 'bad' — context matters."
    };

    protected override DiagnosticResult Run(DiagnosticContext context)
    {
        var snapshot = _source.GetSnapshot();

        if (!snapshot.AnyAvailable)
        {
            return Unavailable(
                "Graphics gaming settings could not be read from the registry on this system.");
        }

        var assessment = Classify(snapshot);
        var severity = ToSeverity(assessment.WorstVerdict);

        return BuildResult(
            severity,
            severity == DiagnosticSeverity.Healthy ? DiagnosticStatus.Passed : DiagnosticStatus.Finding,
            BuildSummary(assessment),
            detail: BuildDetail(assessment, snapshot),
            evidence: BuildEvidence(snapshot),
            recommendations: BuildRecommendations(assessment),
            possibleCauses: PossibleCauses(assessment),
            limitations: CheckLimitations,
            confidence: ComputeConfidence(snapshot));
    }

    private static GraphicsAssessment Classify(GraphicsSettingsSnapshot snapshot)
    {
        var verdicts = new List<GraphicsSettingVerdict>();

        // Game DVR: if enabled, background recording consumes GPU/CPU
        if (snapshot.GameDvrEnabled == true || snapshot.GameDvrCaptureEnabled == true)
        {
            // Check if background recording is specifically enabled
            if (snapshot.GameDvrCaptureEnabled == true)
                verdicts.Add(GraphicsSettingVerdict.GameDvrCaptureEnabled);
            else
                verdicts.Add(GraphicsSettingVerdict.GameDvrEnabled);
        }

        // Game Mode: informational — generally helpful but can cause issues
        if (snapshot.GameModeEnabled == true)
            verdicts.Add(GraphicsSettingVerdict.GameModeEnabled);
        else if (snapshot.GameModeEnabled == false)
            verdicts.Add(GraphicsSettingVerdict.GameModeDisabled);

        // HAGS: informational — can reduce latency but may cause instability
        if (snapshot.HwSchMode is int hags)
        {
            if (hags == 2)
                verdicts.Add(GraphicsSettingVerdict.HagsEnabled);
            else if (hags == 1)
                verdicts.Add(GraphicsSettingVerdict.HagsDisabled);
        }

        var worst = verdicts.Count > 0
            ? verdicts.MaxBy(v => (int)v)
            : GraphicsSettingVerdict.None;

        return new GraphicsAssessment
        {
            Verdicts = verdicts.AsReadOnly(),
            WorstVerdict = worst
        };
    }

    private static DiagnosticSeverity ToSeverity(GraphicsSettingVerdict verdict)
        => verdict switch
        {
            GraphicsSettingVerdict.GameDvrCaptureEnabled => DiagnosticSeverity.Warning,
            GraphicsSettingVerdict.GameDvrEnabled => DiagnosticSeverity.Suspicious,
            GraphicsSettingVerdict.GameModeDisabled => DiagnosticSeverity.Info,
            GraphicsSettingVerdict.HagsDisabled => DiagnosticSeverity.Info,
            GraphicsSettingVerdict.HagsEnabled => DiagnosticSeverity.Healthy,
            GraphicsSettingVerdict.GameModeEnabled => DiagnosticSeverity.Healthy,
            _ => DiagnosticSeverity.Healthy
        };

    private static string BuildSummary(GraphicsAssessment assessment)
    {
        if (assessment.WorstVerdict == GraphicsSettingVerdict.None)
            return "No graphics gaming settings could be read from the registry.";

        if (assessment.Verdicts.Contains(GraphicsSettingVerdict.GameDvrCaptureEnabled))
            return "Game DVR background recording is enabled — this can cause FPS drops and stuttering during gaming.";

        if (assessment.Verdicts.Contains(GraphicsSettingVerdict.GameDvrEnabled))
            return "Game DVR is enabled — background recording may consume GPU/CPU resources.";

        if (assessment.Verdicts.Contains(GraphicsSettingVerdict.HagsEnabled)
            && assessment.Verdicts.Contains(GraphicsSettingVerdict.GameModeEnabled))
            return "Game Mode and HAGS are both enabled — this is generally optimal for gaming.";

        if (assessment.Verdicts.Contains(GraphicsSettingVerdict.HagsEnabled))
            return "Hardware-accelerated GPU scheduling (HAGS) is enabled — this can reduce input latency.";

        if (assessment.Verdicts.Contains(GraphicsSettingVerdict.GameModeEnabled))
            return "Game Mode is enabled — Windows will prioritize gaming workloads.";

        return "Graphics gaming settings have been read. See evidence for details.";
    }

    private static string BuildDetail(GraphicsAssessment assessment, GraphicsSettingsSnapshot snapshot)
    {
        var parts = new List<string>
        {
            "Game DVR (also known as background recording or Instant Replay) captures gameplay in the background, " +
            "consuming GPU encoding resources and CPU cycles. When enabled, this can cause FPS drops and stuttering, " +
            "especially on mid-range hardware. Game Mode tells Windows to prioritize gaming workloads and can help " +
            "reduce background interference. Hardware-accelerated GPU scheduling (HAGS) moves GPU scheduling to the " +
            "GPU itself, which can reduce input latency on supported hardware."
        };

        if (snapshot.GameDvrCaptureEnabled == true)
        {
            parts.Add(
                "Background recording (AppCaptureEnabled) is active. This continuously records gameplay, " +
                "which uses GPU encoding hardware and disk I/O. Disable it when not recording to free resources.");
        }

        if (snapshot.HwSchMode == 2)
        {
            parts.Add(
                "HAGS is enabled. This is generally beneficial for gaming on supported hardware (NVIDIA GTX 10+, " +
                "AMD RX 5000+, Intel Arc). If experiencing driver instability, try disabling it.");
        }

        return string.Join(" ", parts);
    }

    private IReadOnlyList<DiagnosticEvidence> BuildEvidence(GraphicsSettingsSnapshot snapshot)
    {
        var evidence = new List<DiagnosticEvidence>();

        if (snapshot.GameDvrEnabled.HasValue)
        {
            evidence.Add(new DiagnosticEvidence
            {
                Description = "Game DVR Master Switch",
                Value = snapshot.GameDvrEnabled.Value ? "Enabled" : "Disabled",
                Source = "HKCU\\System\\GameConfigStore\\GameDVR_Enabled"
            });
        }

        if (snapshot.GameDvrCaptureEnabled.HasValue)
        {
            evidence.Add(new DiagnosticEvidence
            {
                Description = "Game DVR Background Recording",
                Value = snapshot.GameDvrCaptureEnabled.Value ? "Enabled (recording in background)" : "Disabled",
                Source = "HKCU\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\GameDVR\\AppCaptureEnabled"
            });
        }

        if (snapshot.GameModeEnabled.HasValue)
        {
            evidence.Add(new DiagnosticEvidence
            {
                Description = "Game Mode",
                Value = snapshot.GameModeEnabled.Value ? "Enabled" : "Disabled",
                Source = "HKCU\\Software\\Microsoft\\GameBar\\AutoGameModeEnabled"
            });
        }

        if (snapshot.HwSchMode.HasValue)
        {
            var mode = snapshot.HwSchMode.Value switch
            {
                2 => "Enabled",
                1 => "Disabled",
                0 => "Driver default",
                _ => $"Unknown ({snapshot.HwSchMode.Value})"
            };
            evidence.Add(new DiagnosticEvidence
            {
                Description = "Hardware-accelerated GPU Scheduling (HAGS)",
                Value = mode,
                Source = "HKLM\\SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers\\HwSchMode"
            });
        }

        evidence.Add(new DiagnosticEvidence
        {
            Description = "Gaming Impact Reference",
            Value = "Game DVR background recording = GPU/CPU resource consumption, FPS drops; " +
                    "Game Mode = prioritizes gaming workloads; HAGS = can reduce input latency.",
            Source = "Windows gaming documentation"
        });

        return evidence;
    }

    private static IReadOnlyList<DiagnosticRecommendation> BuildRecommendations(GraphicsAssessment assessment)
    {
        var recommendations = new List<DiagnosticRecommendation>();

        if (assessment.Verdicts.Contains(GraphicsSettingVerdict.GameDvrCaptureEnabled))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Disable Game DVR background recording (Instant Replay) when not actively recording. " +
                       "Go to Xbox Game Bar settings and turn off background recording. " +
                       "This frees GPU encoding resources and CPU cycles for gaming.",
                RequiresAdmin = false,
                Priority = 1
            });
        }
        else if (assessment.Verdicts.Contains(GraphicsSettingVerdict.GameDvrEnabled))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Game DVR is enabled. If experiencing FPS drops, disable it in Xbox Game Bar settings " +
                       "to prevent background resource consumption.",
                RequiresAdmin = false,
                Priority = 2
            });
        }

        if (assessment.Verdicts.Contains(GraphicsSettingVerdict.GameModeDisabled))
        {
            recommendations.Add(new DiagnosticRecommendation
            {
                Text = "Consider enabling Game Mode in Windows Settings > Gaming > Game Mode. " +
                       "It helps Windows prioritize gaming workloads and reduce background interference.",
                RequiresAdmin = false,
                Priority = 3
            });
        }

        return recommendations;
    }

    private static IReadOnlyList<string> PossibleCauses(GraphicsAssessment assessment)
    {
        var causes = new List<string>();

        if (assessment.Verdicts.Contains(GraphicsSettingVerdict.GameDvrCaptureEnabled)
            || assessment.Verdicts.Contains(GraphicsSettingVerdict.GameDvrEnabled))
        {
            causes.Add("Game DVR was enabled by the user or by default after a Windows update.");
        }

        return causes;
    }

    private static double ComputeConfidence(GraphicsSettingsSnapshot snapshot)
    {
        if (!snapshot.AnyAvailable)
            return 0.3;

        // Higher confidence when we have more data points
        var availableCount = new bool?[] { snapshot.GameDvrEnabled, snapshot.GameDvrCaptureEnabled,
            snapshot.GameModeEnabled, snapshot.HwSchMode.HasValue ? true : null }.Count(v => v.HasValue);

        return availableCount switch
        {
            1 => 0.6,
            2 => 0.7,
            3 => 0.8,
            _ => 0.85
        };
    }
}

internal enum GraphicsSettingVerdict
{
    None,
    GameDvrEnabled,
    GameDvrCaptureEnabled,
    GameModeEnabled,
    GameModeDisabled,
    HagsEnabled,
    HagsDisabled
}

internal sealed record GraphicsAssessment
{
    public IReadOnlyList<GraphicsSettingVerdict> Verdicts { get; init; } = Array.Empty<GraphicsSettingVerdict>();
    public GraphicsSettingVerdict WorstVerdict { get; init; }
}
