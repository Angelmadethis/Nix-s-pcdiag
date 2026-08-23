using PCDiag.Checks.Gaming;
using PCDiag.Core;

namespace PCDiag.Tests.Gaming;

public class GraphicsSettingsCheckTests
{
    private static IGraphicsSettingsSource Source(
        bool? gameDvrEnabled = null,
        bool? gameDvrCapture = null,
        bool? gameMode = null,
        int? hags = null)
        => new FakeGraphicsSettingsSource(gameDvrEnabled, gameDvrCapture, gameMode, hags);

    private static DiagnosticContext Ctx()
        => new(ScanMode.Standard, isAdministrator: false, cancellationToken: CancellationToken.None);

    [Fact]
    public async Task GameDvrCaptureEnabled_ShouldBeWarning()
    {
        var check = new GraphicsSettingsCheck(Source(gameDvrEnabled: true, gameDvrCapture: true));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Warning, result.Severity);
        Assert.Equal(DiagnosticStatus.Finding, result.Status);
        Assert.Contains("Game DVR", result.Summary);
        Assert.Contains("background recording", result.Summary.ToLower());
        Assert.NotEmpty(result.Recommendations);
    }

    [Fact]
    public async Task GameDvrEnabledOnly_ShouldBeSuspicious()
    {
        var check = new GraphicsSettingsCheck(Source(gameDvrEnabled: true));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Suspicious, result.Severity);
        Assert.Contains("Game DVR", result.Summary);
    }

    [Fact]
    public async Task GameDvrDisabled_ShouldBeHealthy()
    {
        var check = new GraphicsSettingsCheck(Source(gameDvrEnabled: false, gameDvrCapture: false));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Healthy, result.Severity);
        Assert.Equal(DiagnosticStatus.Passed, result.Status);
    }

    [Fact]
    public async Task GameModeAndHags_ShouldBeHealthy()
    {
        var check = new GraphicsSettingsCheck(Source(gameMode: true, hags: 2));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Healthy, result.Severity);
        Assert.Contains("Game Mode", result.Summary);
        Assert.Contains("HAGS", result.Summary);
    }

    [Fact]
    public async Task HagsEnabled_ShouldBeHealthy()
    {
        var check = new GraphicsSettingsCheck(Source(hags: 2));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Healthy, result.Severity);
        Assert.Contains("HAGS", result.Summary);
    }

    [Fact]
    public async Task HagsDisabled_ShouldBeInfo()
    {
        var check = new GraphicsSettingsCheck(Source(hags: 1));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Info, result.Severity);
    }

    [Fact]
    public async Task GameModeDisabled_ShouldBeInfo()
    {
        var check = new GraphicsSettingsCheck(Source(gameMode: false));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Info, result.Severity);
    }

    [Fact]
    public async Task Unavailable_ShouldReturnUnavailable()
    {
        var check = new GraphicsSettingsCheck(new FakeGraphicsSettingsUnavailable());
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Evidence_ShouldContainRegistryPaths()
    {
        var check = new GraphicsSettingsCheck(Source(gameDvrEnabled: true, gameMode: true, hags: 2));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Contains(result.Evidence, e => e.Source!.Contains("GameConfigStore"));
        Assert.Contains(result.Evidence, e => e.Source!.Contains("GameBar"));
        Assert.Contains(result.Evidence, e => e.Source!.Contains("GraphicsDrivers"));
    }

    [Fact]
    public async Task CheckId_ShouldBeCorrect()
    {
        var check = new GraphicsSettingsCheck(Source());
        Assert.Equal("GAME-GFX-001", check.CheckId);
    }

    [Fact]
    public async Task Category_ShouldBeGaming()
    {
        var check = new GraphicsSettingsCheck(Source());
        Assert.Equal(DiagnosticCategory.Gaming, check.Category);
    }

    [Fact]
    public async Task GameDvrCapture_ShouldHaveRecommendation()
    {
        var check = new GraphicsSettingsCheck(Source(gameDvrCapture: true));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Contains(result.Recommendations, r => r.Text.Contains("Disable Game DVR background recording"));
    }

    private sealed class FakeGraphicsSettingsSource(
        bool? gameDvrEnabled,
        bool? gameDvrCapture,
        bool? gameMode,
        int? hags) : IGraphicsSettingsSource
    {
        public GraphicsSettingsSnapshot GetSnapshot() => new()
        {
            GameDvrEnabled = gameDvrEnabled,
            GameDvrCaptureEnabled = gameDvrCapture,
            GameModeEnabled = gameMode,
            HwSchMode = hags,
            AnyAvailable = gameDvrEnabled.HasValue || gameDvrCapture.HasValue
                           || gameMode.HasValue || hags.HasValue
        };
    }

    private sealed class FakeGraphicsSettingsUnavailable : IGraphicsSettingsSource
    {
        public GraphicsSettingsSnapshot GetSnapshot() => new() { AnyAvailable = false };
    }
}
