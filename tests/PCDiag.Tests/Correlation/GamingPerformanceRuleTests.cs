using PCDiag.Core;
using PCDiag.Correlation;
using PCDiag.Correlation.Rules;

namespace PCDiag.Tests.Gaming;

public class GamingPerformanceRuleTests
{
    private static DiagnosticResult Finding(
        string checkId,
        DiagnosticSeverity severity = DiagnosticSeverity.Warning,
        double confidence = 0.8)
        => new()
        {
            CheckId = checkId,
            Name = $"Check {checkId}",
            Category = DiagnosticCategory.Gaming,
            Severity = severity,
            Status = DiagnosticStatus.Finding,
            Summary = $"Finding from {checkId}.",
            Confidence = confidence
        };

    private static DiagnosticResult Healthy(string checkId)
        => new()
        {
            CheckId = checkId,
            Name = $"Check {checkId}",
            Category = DiagnosticCategory.Gaming,
            Severity = DiagnosticSeverity.Healthy,
            Status = DiagnosticStatus.Passed,
            Summary = "All clear.",
            Confidence = 0.9
        };

    [Fact]
    public void Analyze_EmptyResults_ShouldReturnEmpty()
    {
        var rule = new GamingPerformanceRule();
        var correlations = rule.Analyze(Array.Empty<DiagnosticResult>());

        Assert.Empty(correlations);
    }

    [Fact]
    public void Analyze_SingleGamingFinding_ShouldReturnEmpty()
    {
        var rule = new GamingPerformanceRule();
        var results = new[] { Finding("GAME-PWR-001") };

        var correlations = rule.Analyze(results);

        Assert.Empty(correlations);
    }

    [Fact]
    public void Analyze_TwoGamingFindings_ShouldCorrelate()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("GAME-PWR-001", DiagnosticSeverity.Warning, 0.9),
            Finding("GAME-GFX-001", DiagnosticSeverity.Suspicious, 0.8)
        };

        var correlations = rule.Analyze(results);

        Assert.Contains(correlations, c => c.Id == "CORR-GAME-001");
        var corr = correlations.First(c => c.Id == "CORR-GAME-001");
        Assert.Equal("Gaming Performance Impact", corr.Title);
        Assert.Equal(DiagnosticSeverity.Warning, corr.Severity);
        Assert.Contains("GAME-PWR-001", corr.RelatedCheckIds);
        Assert.Contains("GAME-GFX-001", corr.RelatedCheckIds);
    }

    [Fact]
    public void Analyze_ThreeGamingFindings_ShouldCorrelate()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("GAME-PWR-001", DiagnosticSeverity.Warning),
            Finding("GAME-GFX-001", DiagnosticSeverity.Suspicious),
            Finding("GAME-PROC-001", DiagnosticSeverity.Info)
        };

        var correlations = rule.Analyze(results);

        Assert.Contains(correlations, c => c.Id == "CORR-GAME-001");
        var corr = correlations.First(c => c.Id == "CORR-GAME-001");
        Assert.Equal(3, corr.RelatedCheckIds.Count);
    }

    [Fact]
    public void Analyze_GamingAndHardwareFindings_ShouldCorrelate()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("GAME-PWR-001", DiagnosticSeverity.Warning),
            Finding("HW-LAT-001", DiagnosticSeverity.Suspicious)
        };

        var correlations = rule.Analyze(results);

        Assert.Contains(correlations, c => c.Id == "CORR-GAME-001");
    }

    [Fact]
    public void Analyze_GamingAndNetworkFindings_ShouldCorrelate()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("GAME-THERM-001", DiagnosticSeverity.Warning),
            Finding("NET-LOSS-001", DiagnosticSeverity.Suspicious)
        };

        var correlations = rule.Analyze(results);

        Assert.Contains(correlations, c => c.Id == "CORR-GAME-001");
    }

    [Fact]
    public void Analyze_AllHealthy_ShouldReturnEmpty()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Healthy("GAME-PWR-001"),
            Healthy("GAME-GFX-001")
        };

        var correlations = rule.Analyze(results);

        Assert.Empty(correlations);
    }

    [Fact]
    public void Analyze_NonGamingFindings_ShouldReturnEmpty()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("NET-GWY-001", DiagnosticSeverity.Warning),
            Finding("NET-LOSS-001", DiagnosticSeverity.Suspicious)
        };

        var correlations = rule.Analyze(results);

        Assert.Empty(correlations);
    }

    [Fact]
    public void Analyze_WorstSeverity_ShouldBeMax()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("GAME-PWR-001", DiagnosticSeverity.Critical, 0.9),
            Finding("GAME-GFX-001", DiagnosticSeverity.Suspicious, 0.8)
        };

        var correlations = rule.Analyze(results);
        var corr = correlations.First(c => c.Id == "CORR-GAME-001");

        Assert.Equal(DiagnosticSeverity.Critical, corr.Severity);
    }

    [Fact]
    public void Analyze_Confidence_ShouldBeMinOfFindings()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("GAME-PWR-001", DiagnosticSeverity.Warning, 0.9),
            Finding("GAME-GFX-001", DiagnosticSeverity.Suspicious, 0.6)
        };

        var correlations = rule.Analyze(results);
        var corr = correlations.First(c => c.Id == "CORR-GAME-001");

        Assert.True(corr.Confidence <= 0.6);
    }

    [Fact]
    public void Analyze_ShouldHaveRecommendations()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("GAME-PWR-001", DiagnosticSeverity.Warning),
            Finding("GAME-THERM-001", DiagnosticSeverity.Suspicious)
        };

        var correlations = rule.Analyze(results);
        var corr = correlations.First(c => c.Id == "CORR-GAME-001");

        Assert.NotEmpty(corr.Recommendations);
    }

    [Fact]
    public void Analyze_ShouldHaveRootCauses()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            Finding("GAME-PWR-001", DiagnosticSeverity.Warning),
            Finding("GAME-PROC-001", DiagnosticSeverity.Suspicious)
        };

        var correlations = rule.Analyze(results);
        var corr = correlations.First(c => c.Id == "CORR-GAME-001");

        Assert.NotEmpty(corr.RootCauses);
    }

    [Fact]
    public void Analyze_MixedGamingCategories_ShouldMentionInDetail()
    {
        var rule = new GamingPerformanceRule();
        var results = new[]
        {
            new DiagnosticResult
            {
                CheckId = "GAME-PWR-001",
                Name = "Power Plan",
                Category = DiagnosticCategory.Gaming,
                Severity = DiagnosticSeverity.Warning,
                Status = DiagnosticStatus.Finding,
                Summary = "Finding.",
                Confidence = 0.9
            },
            new DiagnosticResult
            {
                CheckId = "NET-LOSS-001",
                Name = "Packet Loss",
                Category = DiagnosticCategory.Network,
                Severity = DiagnosticSeverity.Suspicious,
                Status = DiagnosticStatus.Finding,
                Summary = "Finding.",
                Confidence = 0.8
            }
        };

        var correlations = rule.Analyze(results);
        var corr = correlations.First(c => c.Id == "CORR-GAME-001");

        Assert.Contains("systemic", corr.Detail.ToLower());
    }
}
