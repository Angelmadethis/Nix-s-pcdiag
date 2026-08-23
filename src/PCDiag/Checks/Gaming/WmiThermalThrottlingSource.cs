using PCDiag.Infrastructure;

namespace PCDiag.Checks.Gaming;

/// <summary>
/// Reads thermal throttling data from Windows performance counters and CPU info.
/// Read-only; never throws.
/// </summary>
public sealed class WmiThermalThrottlingSource : IThermalThrottlingSource
{
    public ThermalSnapshot GetSnapshot()
    {
        var thermalZones = ReadThermalZones();
        var cpu = WmiQuery.Query("SELECT CurrentClockSpeed, MaxClockSpeed FROM Win32_Processor").FirstOrDefault();

        return new ThermalSnapshot
        {
            ThermalZones = thermalZones.AsReadOnly(),
            CurrentClockSpeedMHz = cpu is not null ? WmiQuery.GetInt32(cpu, "CurrentClockSpeed") : null,
            MaxClockSpeedMHz = cpu is not null ? WmiQuery.GetInt32(cpu, "MaxClockSpeed") : null,
            ThermalZonesAvailable = thermalZones.Count > 0,
            CpuClockAvailable = cpu is not null
        };
    }

    private static List<ThermalZoneInfo> ReadThermalZones()
    {
        var zones = new List<ThermalZoneInfo>();

        // Try Win32_PerfFormattedData_Counters_ThermalZoneInformation first
        var rows = WmiQuery.Query(
            "SELECT Name, Temperature, ThrottleReasons, PercentPassiveLimit " +
            "FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation");

        foreach (var row in rows)
        {
            var name = WmiQuery.GetString(row, "Name") ?? "Unknown";
            var tempRaw = WmiQuery.GetInt32(row, "Temperature");
            var throttleReasons = WmiQuery.GetInt32(row, "ThrottleReasons");
            var passiveLimit = WmiQuery.GetInt32(row, "PercentPassiveLimit");

            // Temperature is in Kelvin * 10 (e.g., 3132 = 313.2K = 40.05°C)
            double? tempCelsius = tempRaw is int t ? (t / 10.0) - 273.15 : null;

            zones.Add(new ThermalZoneInfo
            {
                Name = name,
                TemperatureCelsius = tempCelsius is double tc ? Math.Round(tc, 1) : null,
                ThrottleReasons = throttleReasons is int tr ? (uint)tr : null,
                PercentPassiveLimit = passiveLimit is int pl ? (uint)pl : null
            });
        }

        return zones;
    }
}
