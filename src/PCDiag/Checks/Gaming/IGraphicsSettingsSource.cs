namespace PCDiag.Checks.Gaming;

/// <summary>
/// Supplies graphics-related gaming settings (Game DVR, Game Mode, HAGS).
/// Read-only and never throws; missing data is reported via null fields.
/// </summary>
public interface IGraphicsSettingsSource
{
    GraphicsSettingsSnapshot GetSnapshot();
}

/// <summary>Snapshot of graphics settings relevant to gaming.</summary>
public sealed record GraphicsSettingsSnapshot
{
    /// <summary>Game DVR enabled state (null = key not found).</summary>
    public bool? GameDvrEnabled { get; init; }

    /// <summary>Game DVR background recording / capture enabled (null = key not found).</summary>
    public bool? GameDvrCaptureEnabled { get; init; }

    /// <summary>Game Mode enabled state (null = key not found).</summary>
    public bool? GameModeEnabled { get; init; }

    /// <summary>Hardware-accelerated GPU scheduling state: 2=enabled, 1=disabled, 0=driver default (null = key not found).</summary>
    public int? HwSchMode { get; init; }

    /// <summary>True when at least one setting could be read.</summary>
    public bool AnyAvailable { get; init; }
}
