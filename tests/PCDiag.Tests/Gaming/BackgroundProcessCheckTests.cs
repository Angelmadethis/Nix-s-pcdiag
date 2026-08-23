using PCDiag.Checks.Gaming;
using PCDiag.Core;

namespace PCDiag.Tests.Gaming;

public class BackgroundProcessCheckTests
{
    private static IBackgroundProcessSource Source(
        IReadOnlyList<ProcessInfo>? topCpu = null,
        IReadOnlyList<ProcessInfo>? topMemory = null,
        int totalProcesses = 50,
        int processorCount = 8)
        => new FakeBackgroundProcessSource(topCpu, topMemory, totalProcesses, processorCount);

    private static DiagnosticContext Ctx()
        => new(ScanMode.Standard, isAdministrator: false, cancellationToken: CancellationToken.None);

    private static ProcessInfo Proc(string name, uint? cpu = null, long? memory = null)
        => new() { Name = name, ProcessId = 1, CpuPercent = cpu, WorkingSetBytes = memory, ThreadCount = 10 };

    [Fact]
    public async Task NoHighCpu_ShouldBeHealthy()
    {
        var check = new BackgroundProcessCheck(Source(
            topCpu: new[] { Proc("app.exe", cpu: 10), Proc("svc.exe", cpu: 5) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Healthy, result.Severity);
        Assert.Equal(DiagnosticStatus.Passed, result.Status);
    }

    [Fact]
    public async Task SingleHighCpu_ShouldBeWarning()
    {
        var check = new BackgroundProcessCheck(Source(
            topCpu: new[] { Proc("bad.exe", cpu: 60) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Warning, result.Severity);
        Assert.Contains("bad.exe", result.Summary);
        Assert.Contains("60%", result.Summary);
    }

    [Fact]
    public async Task MultipleHighCpu_ShouldBeSuspicious()
    {
        var check = new BackgroundProcessCheck(Source(
            topCpu: new[]
            {
                Proc("a.exe", cpu: 30),
                Proc("b.exe", cpu: 35),
                Proc("c.exe", cpu: 28)
            }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Suspicious, result.Severity);
        Assert.Contains("processes", result.Summary.ToLower());
    }

    [Fact]
    public async Task HighMemory_ShouldBeInfo()
    {
        var check = new BackgroundProcessCheck(Source(
            topCpu: new[] { Proc("app.exe", cpu: 5) },
            topMemory: new[] { Proc("big.exe", memory: 2L * 1024 * 1024 * 1024) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Info, result.Severity);
        Assert.Contains("memory", result.Summary.ToLower());
    }

    [Fact]
    public async Task EmptyProcessList_ShouldBeHealthy()
    {
        var check = new BackgroundProcessCheck(Source(
            topCpu: Array.Empty<ProcessInfo>(),
            topMemory: Array.Empty<ProcessInfo>()));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticSeverity.Healthy, result.Severity);
    }

    [Fact]
    public async Task Unavailable_ShouldReturnUnavailable()
    {
        var check = new BackgroundProcessCheck(new FakeBackgroundProcessUnavailable());
        var result = await check.ExecuteAsync(Ctx());

        Assert.Equal(DiagnosticStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Evidence_ShouldContainProcessNames()
    {
        var check = new BackgroundProcessCheck(Source(
            topCpu: new[] { Proc("cpu-hog.exe", cpu: 70) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Contains(result.Evidence, e => e.Description.Contains("cpu-hog.exe"));
    }

    [Fact]
    public async Task CheckId_ShouldBeCorrect()
    {
        var check = new BackgroundProcessCheck(Source());
        Assert.Equal("GAME-PROC-001", check.CheckId);
    }

    [Fact]
    public async Task Category_ShouldBeGaming()
    {
        var check = new BackgroundProcessCheck(Source());
        Assert.Equal(DiagnosticCategory.Gaming, check.Category);
    }

    [Fact]
    public async Task HighCpu_ShouldHaveRecommendation()
    {
        var check = new BackgroundProcessCheck(Source(
            topCpu: new[] { Proc("bad.exe", cpu: 60) }));
        var result = await check.ExecuteAsync(Ctx());

        Assert.NotEmpty(result.Recommendations);
        Assert.Contains(result.Recommendations, r => r.Text.Contains("bad.exe"));
    }

    [Fact]
    public async Task Evidence_ShouldContainSampleSummary()
    {
        var check = new BackgroundProcessCheck(Source(totalProcesses: 75, processorCount: 16));
        var result = await check.ExecuteAsync(Ctx());

        Assert.Contains(result.Evidence, e =>
            e.Description == "Sample Summary" && e.Value.Contains("75 processes") && e.Value.Contains("16 logical"));
    }

    private sealed class FakeBackgroundProcessSource(
        IReadOnlyList<ProcessInfo>? topCpu,
        IReadOnlyList<ProcessInfo>? topMemory,
        int totalProcesses,
        int processorCount) : IBackgroundProcessSource
    {
        public BackgroundProcessSnapshot GetSnapshot() => new()
        {
            TopCpuProcesses = topCpu ?? Array.Empty<ProcessInfo>(),
            TopMemoryProcesses = topMemory ?? Array.Empty<ProcessInfo>(),
            TotalProcessCount = totalProcesses,
            ProcessorCount = processorCount,
            Available = true
        };
    }

    private sealed class FakeBackgroundProcessUnavailable : IBackgroundProcessSource
    {
        public BackgroundProcessSnapshot GetSnapshot() => new() { Available = false };
    }
}
