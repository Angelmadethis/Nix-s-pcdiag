using PCDiag.Core;
using PCDiag.Reporting;

namespace PCDiag.Tests.Reporting;

public class ReportGeneratorSecurityTests
{
    [Theory]
    [InlineData("NET-DNS-001", "NET-DNS-001")]
    [InlineData("NET-GWY-001", "NET-GWY-001")]
    [InlineData("GAME-GFX-001", "GAME-GFX-001")]
    public void Generate_SafeCheckId_ShouldUseCheckIdInFileName(string checkId, string expectedPrefix)
    {
        var result = CreateResult(checkId);

        var path = ReportGenerator.Generate(result);

        Assert.Contains(expectedPrefix, Path.GetFileName(path));
    }

    [Theory]
    [InlineData("../../../etc/passwd", "_________etc_passwd")]
    [InlineData("check\\..\\..\\win.ini", "check_______win_ini")]
    [InlineData("check/name", "check_name")]
    [InlineData("check\"name", "check_name")]
    [InlineData("check;name", "check_name")]
    public void Generate_UnsafeCheckId_ShouldSanitizeFileName(string checkId, string expectedSafe)
    {
        var result = CreateResult(checkId);

        var path = ReportGenerator.Generate(result);

        var fileName = Path.GetFileName(path);
        Assert.StartsWith(expectedSafe, fileName);
        Assert.DoesNotContain("..", fileName);
        Assert.DoesNotContain("/", fileName);
        Assert.DoesNotContain("\\", fileName);
    }

    [Fact]
    public void Generate_ShouldWriteToPredictableDirectory()
    {
        var result = CreateResult("NET-TEST-001");

        var path = ReportGenerator.Generate(result);

        var reportsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Documents", "pcdiag-reports");
        Assert.StartsWith(reportsDir, path);
        Assert.EndsWith(".txt", path);
    }

    private static DiagnosticResult CreateResult(string checkId) => new()
    {
        CheckId = checkId,
        Name = "Test Check",
        Category = DiagnosticCategory.Network,
        Status = DiagnosticStatus.Passed,
        Severity = DiagnosticSeverity.Healthy,
        Summary = "Test summary",
        Evidence = new List<DiagnosticEvidence>()
    };
}
