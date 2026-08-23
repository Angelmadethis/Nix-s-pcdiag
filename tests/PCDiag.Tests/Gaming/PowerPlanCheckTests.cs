using PCDiag.Checks.Gaming;
using PCDiag.Core;

namespace PCDiag.Tests.Gaming;

public class PowerPlanCheckTests
{
    private static IPowerPlanSource Source(string? planName, string? planId = null, string? description = null)
        => new FakePowerPlanSource(planName, planId, description);

    private static DiagnosticContext Ctx()
        => new(ScanMode.Standard, isAdministrator: false, cancellationToken: CancellationToken.None);

    [Fact]
    public async Task HighPerformance_ShouldBeHealthy()
    {
        var check = new PowerPlanCheck(Source("High performance", "GUID-1"));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Healthy, result.Severity);
        Assert.Equal(DiagnosticStatus.Passed, result.Status);
        Assert.Contains("High Performance", result.Summary);
        Assert.Contains("High performance", result.Evidence.First().Value);
    }

    [Fact]
    public async Task UltimatePerformance_ShouldBeHealthy()
    {
        var check = new PowerPlanCheck(Source("Ultimate Performance", "GUID-2"));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Healthy, result.Severity);
        Assert.Equal(DiagnosticStatus.Passed, result.Status);
        Assert.Contains("Ultimate Performance", result.Summary);
    }

    [Fact]
    public async Task Balanced_ShouldBeWarning()
    {
        var check = new PowerPlanCheck(Source("Balanced", "GUID-3"));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Warning, result.Severity);
        Assert.Equal(DiagnosticStatus.Finding, result.Status);
        Assert.Contains("Balanced", result.Summary);
        Assert.Contains("CPU frequency", result.Detail);
        Assert.NotEmpty(result.Recommendations);
    }

    [Fact]
    public async Task PowerSaver_ShouldBeSuspicious()
    {
        var check = new PowerPlanCheck(Source("Power saver", "GUID-4"));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Suspicious, result.Severity);
        Assert.Equal(DiagnosticStatus.Finding, result.Status);
        Assert.Contains("Power Saver", result.Summary);
        Assert.Contains("throttling", result.Detail!.ToLower());
    }

    [Fact]
    public async Task UnknownPlan_ShouldBeInfo()
    {
        var check = new PowerPlanCheck(Source("Custom OEM Plan"));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Info, result.Severity);
        Assert.Contains("Custom OEM Plan", result.Summary);
    }

    [Fact]
    public async Task NullPlanName_ShouldBeInfo()
    {
        var check = new PowerPlanCheck(Source(null));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Info, result.Severity);
    }

    [Fact]
    public async Task Unavailable_ShouldReturnUnavailable()
    {
        var check = new PowerPlanCheck(new FakePowerPlanSourceUnvailable());
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Evidence_ShouldContainPlanNameAndId()
    {
        var check = new PowerPlanCheck(Source("High performance", "GUID-1", "High performance plan"));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Contains(result.Evidence, e => e.Description == "Active Power Plan");
        Assert.Contains(result.Evidence, e => e.Description == "Plan ID");
        Assert.Contains(result.Evidence, e => e.Description == "Plan Description");
    }

    [Fact]
    public async Task Balanced_ShouldHaveRecommendation()
    {
        var check = new PowerPlanCheck(Source("Balanced"));
        var result = await check.ExecuteAsync(Ctx());

        Assert.NotEmpty(result.Recommendations);
        Assert.Contains(result.Recommendations, r => r.Text.Contains("High Performance"));
    }

    [Fact]
    public async Task CheckId_ShouldBeCorrect()
    {
        var check = new PowerPlanCheck(Source("Balanced"));
        Assert.Equal("GAME-PWR-001", check.CheckId);
    }

    [Fact]
    public async Task Category_ShouldBeGaming()
    {
        var check = new PowerPlanCheck(Source("Balanced"));
        Assert.Equal(DiagnosticCategory.Gaming, check.Category);
    }

    [Fact]
    public async Task Confidence_ShouldBeHighForKnownPlans()
    {
        var check = new PowerPlanCheck(Source("Balanced"));
        var result = await check.ExecuteAsync(Ctx());

        Assert.True(result.Confidence >= 0.8);
    }

    private sealed class FakePowerPlanSource(string? planName, string? planId, string? description) : IPowerPlanSource
    {
        public PowerPlanSnapshot GetSnapshot() => new()
        {
            ActivePlanName = planName,
            ActivePlanId = planId,
            ActivePlanDescription = description,
            Available = planName is not null
        };
    }

    private sealed class FakePowerPlanSourceUnvailable : IPowerPlanSource
    {
        public PowerPlanSnapshot GetSnapshot() => new() { Available = false };
    }
}
