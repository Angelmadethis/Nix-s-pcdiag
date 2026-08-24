using System.Text.RegularExpressions;
using PCDiag.Core;

namespace PCDiag.Fixes;

/// <summary>
/// Shared helpers for building fixes from diagnostic results. Kept internal so the
/// checks can compose fixes without duplicating evidence parsing.
/// </summary>
internal static class NetworkFixHelpers
{
    private static readonly Regex SafeAdapterNamePattern = new(@"^[a-zA-Z0-9 _\-]+$", RegexOptions.Compiled);

    /// <summary>
    /// Reads the "Active Adapter" evidence row (formatted as "Name (ip1, ip2)") and
    /// returns just the adapter name, or null when the evidence is missing or contains
    /// characters that could be used for command injection.
    /// </summary>
    public static string? GetActiveAdapterName(DiagnosticResult result)
    {
        var row = result.Evidence.FirstOrDefault(e => e.Description == "Active Adapter");
        if (row is null)
            return null;

        var separator = row.Value.IndexOf(" (", StringComparison.Ordinal);
        var name = separator > 0 ? row.Value[..separator] : row.Value;

        if (string.IsNullOrWhiteSpace(name) || !SafeAdapterNamePattern.IsMatch(name))
            return null;

        return name;
    }

    /// <summary>
    /// Reads the "Receive Window Auto-Tuning" evidence row and returns true when the
    /// value is a non-default level (i.e. a fix to restore Normal is relevant).
    /// </summary>
    public static bool IsAutotuningNonDefault(DiagnosticResult result)
    {
        var row = result.Evidence.FirstOrDefault(e => e.Description == "Receive Window Auto-Tuning");
        return row is not null
               && row.Value != "Normal"
               && row.Value != "Unknown";
    }
}