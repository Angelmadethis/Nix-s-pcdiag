using System.Text;
using System.Text.RegularExpressions;
using PCDiag.Core;
using PCDiag.Correlation;

namespace PCDiag.Reporting;

/// <summary>
/// Generates plain-text diagnostic reports and saves them to disk.
/// </summary>
public static class ReportGenerator
{
    private static readonly string ReportsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Documents", "pcdiag-reports");

    private static readonly Regex UnsafeFileNameChars = new(@"[^a-zA-Z0-9_\-]", RegexOptions.Compiled);

    /// <summary>
    /// Write a full diagnostic report to a text file and return the file path.
    /// </summary>
    public static string Generate(DiagnosticResult result, IReadOnlyList<DiagnosticCorrelation>? correlations = null)
    {
        Directory.CreateDirectory(ReportsDir);

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var safeCheckId = UnsafeFileNameChars.Replace(result.CheckId, "_");
        var fileName = $"{safeCheckId}_{timestamp}.txt";
        var filePath = Path.Combine(ReportsDir, fileName);

        var sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════════════════════════════════");
        sb.AppendLine("PCDIAG DIAGNOSTIC REPORT");
        sb.AppendLine("═══════════════════════════════════════════════════════════════");
        sb.AppendLine();
        sb.AppendLine($"  Check:        {result.Name} ({result.CheckId})");
        sb.AppendLine($"  Category:     {result.Category}");
        sb.AppendLine($"  Status:       {result.Status}");
        sb.AppendLine($"  Severity:     {result.Severity}");
        sb.AppendLine($"  Confidence:   {result.Confidence:P0}");
        sb.AppendLine($"  Duration:     {result.Duration.TotalMilliseconds:F0}ms");
        sb.AppendLine($"  Generated:    {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        sb.AppendLine("───────────────────────────────────────────────────────────────");
        sb.AppendLine("WHAT WAS DETECTED");
        sb.AppendLine("───────────────────────────────────────────────────────────────");
        sb.AppendLine($"  {result.Summary}");
        sb.AppendLine();

        if (result.Evidence.Count > 0)
        {
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            sb.AppendLine("EVIDENCE");
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            foreach (var item in result.Evidence)
            {
                sb.Append($"  • {item.Description}: {item.Value}");
                if (item.ExpectedValue is not null)
                    sb.Append($" (expected: {item.ExpectedValue})");
                if (item.Source is not null)
                    sb.Append($" [{item.Source}]");
                sb.AppendLine();
            }
            sb.AppendLine();
        }

        if (!string.IsNullOrEmpty(result.Detail))
        {
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            sb.AppendLine("WHY IT MATTERS");
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            sb.AppendLine($"  {result.Detail}");
            sb.AppendLine();
        }

        if (result.PossibleCauses.Count > 0)
        {
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            sb.AppendLine("POSSIBLE CAUSES");
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            foreach (var cause in result.PossibleCauses)
                sb.AppendLine($"  • {cause}");
            sb.AppendLine();
        }

        if (result.Recommendations.Count > 0)
        {
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            sb.AppendLine("RECOMMENDED ACTIONS");
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            int step = 1;
            foreach (var rec in result.Recommendations.OrderBy(r => r.Priority))
            {
                var tags = new List<string>();
                if (rec.Automatable) tags.Add("automatable");
                if (rec.RequiresAdmin) tags.Add("requires admin");
                var tagSuffix = tags.Count > 0 ? $" [{string.Join(", ", tags)}]" : "";
                sb.AppendLine($"  {step}. {rec.Text}{tagSuffix}");
                step++;
            }
            sb.AppendLine();
        }

        if (result.Limitations.Count > 0)
        {
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            sb.AppendLine("LIMITATIONS");
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            foreach (var lim in result.Limitations)
                sb.AppendLine($"  • {lim}");
            sb.AppendLine();
        }

        if (result.Errors.Count > 0)
        {
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            sb.AppendLine("ERRORS");
            sb.AppendLine("───────────────────────────────────────────────────────────────");
            foreach (var error in result.Errors)
                sb.AppendLine($"  ✕ [{error.Code}] {error.Message}");
            sb.AppendLine();
        }

        if (correlations is { Count: > 0 })
        {
            var related = correlations
                .Where(c => c.RelatedCheckIds.Contains(result.CheckId))
                .ToList();
            if (related.Count > 0)
            {
                sb.AppendLine("───────────────────────────────────────────────────────────────");
                sb.AppendLine("RELATED FINDINGS");
                sb.AppendLine("───────────────────────────────────────────────────────────────");
                foreach (var corr in related)
                {
                    sb.AppendLine($"  • {corr.Title} ({corr.Confidence:P0} confidence)");
                    sb.AppendLine($"    {corr.Summary}");
                    sb.AppendLine($"    Related checks: {string.Join(", ", corr.RelatedCheckIds.Where(id => id != result.CheckId))}");
                }
                sb.AppendLine();
            }
        }

        sb.AppendLine("═══════════════════════════════════════════════════════════════");
        sb.AppendLine("END OF REPORT");
        sb.AppendLine("═══════════════════════════════════════════════════════════════");

        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        return filePath;
    }
}
