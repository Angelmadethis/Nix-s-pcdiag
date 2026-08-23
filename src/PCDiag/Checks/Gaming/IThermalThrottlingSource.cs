namespace PCDiag.Checks.Gaming;

/// <summary>
/// Supplies thermal throttling data from Windows performance counters and CPU info.
/// Read-only and never throws; missing data is reported via null fields.
/// </summary>
public interface IThermalThrottlingSource
{
    ThermalSnapshot GetSnapshot();
}

/// <summary>Snapshot of thermal and CPU clock data.</summary>
public sealed record ThermalSnapshot
{
    /// <summary>Thermal zones with throttle status.</summary>
    public IReadOnlyList<ThermalZoneInfo> ThermalZones { get; init; } = Array.Empty<ThermalZoneInfo>();

    /// <summary>Current CPU clock speed in MHz (null if unavailable).</summary>
    public int? CurrentClockSpeedMHz { get; init; }

    /// <summary>Max CPU clock speed in MHz (null if unavailable).</summary>
    public int? MaxClockSpeedMHz { get; init; }

    /// <summary>True when thermal zone data could be read.</summary>
    public bool ThermalZonesAvailable { get; init; }

    /// <summary>True when CPU clock data could be read.</summary>
    public bool CpuClockAvailable { get; init; }
}

/// <summary>Information about a single thermal zone.</summary>
public sealed record ThermalZoneInfo
{
    public string Name { get; init; } = "";

    /// <summary>Temperature in Celsius (converted from Kelvin*10).</summary>
    public double? TemperatureCelsius { get; init; }

    /// <summary>Throttle reasons bitmask (0 = none, non-zero = throttling active).</summary>
    public uint? ThrottleReasons { get; init; }

    /// <summary>Percent passive limit (100 = unconstrained, 0 = fully constrained).</summary>
    public uint? PercentPassiveLimit { get; init; }
}
