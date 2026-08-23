using PCDiag.Checks.Gaming;
using PCDiag.Core;

namespace PCDiag.Tests.Gaming;

public class ThermalThrottlingCheckTests
{
    private static IThermalThrottlingSource Source(
        IReadOnlyList<ThermalZoneInfo>? zones = null,
        int? currentClock = null,
        int? maxClock = null,
        bool thermalAvailable = true,
        bool clockAvailable = true)
        => new FakeThermalSource(zones, currentClock, maxClock, thermalAvailable, clockAvailable);

    private static DiagnosticContext Ctx()
        => new(ScanMode.Standard, isAdministrator: false, cancellationToken: CancellationToken.None);

    private static ThermalZoneInfo Zone(string name, double? temp = null, uint? throttle = null, uint? passive = null)
        => new() { Name = name, TemperatureCelsius = temp, ThrottleReasons = throttle, PercentPassiveLimit = passive };

    [Fact]
    public async Task NoThrottling_ShouldBeHealthy()
    {
        var check = new ThermalThrottlingCheck(Source(
            zones: new[] { Zone("CPU0", temp: 45, passive: 100) },
            currentClock: 3800, maxClock: 4000));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Healthy, result.Severity);
        Assert.Equal(DiagnosticStatus.Passed, result.Status);
    }

    [Fact]
    public async Task ActiveThrottling_ShouldBeWarning()
    {
        var check = new ThermalThrottlingCheck(Source(
            zones: new[] { Zone("CPU0", temp: 90, passive: 60) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Warning, result.Severity);
        Assert.Contains("Thermal throttling detected", result.Summary);
    }

    [Fact]
    public async Task ClockReduced_ShouldBeSuspicious()
    {
        var check = new ThermalThrottlingCheck(Source(
            zones: new[] { Zone("CPU0", temp: 50, passive: 100) },
            currentClock: 2500, maxClock: 4000));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Suspicious, result.Severity);
        Assert.Contains("CPU clock speed", result.Summary);
    }

    [Fact]
    public async Task HighTemperature_ShouldBeSuspicious()
    {
        var check = new ThermalThrottlingCheck(Source(
            zones: new[] { Zone("CPU0", temp: 85, passive: 100) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Suspicious, result.Severity);
        Assert.Contains("85°C", result.Summary);
    }

    [Fact]
    public async Task ThrottleReasons_ShouldBeWarning()
    {
        var check = new ThermalThrottlingCheck(Source(
            zones: new[] { Zone("CPU0", temp: 80, throttle: 1, passive: 100) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Warning, result.Severity);
        Assert.Contains("Thermal throttling detected", result.Summary);
    }

    [Fact]
    public async Task Unavailable_ShouldReturnUnavailable()
    {
        var check = new ThermalThrottlingCheck(new FakeThermalUnavailable());
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Evidence_ShouldContainThermalZones()
    {
        var check = new ThermalThrottlingCheck(Source(
            zones: new[] { Zone("CPU0", temp: 50, passive: 100) },
            currentClock: 3800, maxClock: 4000));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Contains(result.Evidence, e => e.Description.Contains("Thermal Zone"));
        Assert.Contains(result.Evidence, e => e.Description.Contains("CPU Clock Speed"));
    }

    [Fact]
    public async Task CheckId_ShouldBeCorrect()
    {
        var check = new ThermalThrottlingCheck(Source());
        Assert.Equal("GAME-THERM-001", check.CheckId);
    }

    [Fact]
    public async Task Category_ShouldBeGaming()
    {
        var check = new ThermalThrottlingCheck(Source());
        Assert.Equal(DiagnosticCategory.Gaming, check.Category);
    }

    [Fact]
    public async Task Throttling_ShouldHaveRecommendations()
    {
        var check = new ThermalThrottlingCheck(Source(
            zones: new[] { Zone("CPU0", temp: 90, passive: 50) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.NotEmpty(result.Recommendations);
    }

    [Fact]
    public async Task ClockReduced_ShouldMentionBiosInDetail()
    {
        var check = new ThermalThrottlingCheck(Source(
            zones: new[] { Zone("CPU0", temp: 50, passive: 100) },
            currentClock: 2000, maxClock: 4000));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Contains("50% of maximum", result.Detail!);
    }

    private sealed class FakeThermalSource(
        IReadOnlyList<ThermalZoneInfo>? zones,
        int? currentClock,
        int? maxClock,
        bool thermalAvailable,
        bool clockAvailable) : IThermalThrottlingSource
    {
        public ThermalSnapshot GetSnapshot() => new()
        {
            ThermalZones = zones ?? Array.Empty<ThermalZoneInfo>(),
            CurrentClockSpeedMHz = currentClock,
            MaxClockSpeedMHz = maxClock,
            ThermalZonesAvailable = thermalAvailable,
            CpuClockAvailable = clockAvailable
        };
    }

    private sealed class FakeThermalUnavailable : IThermalThrottlingSource
    {
        public ThermalSnapshot GetSnapshot() => new()
        {
            ThermalZonesAvailable = false,
            CpuClockAvailable = false
        };
    }
}
