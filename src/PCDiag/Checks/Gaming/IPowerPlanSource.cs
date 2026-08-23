namespace PCDiag.Checks.Gaming;

/// <summary>
/// Supplies the active Windows power plan. Read-only and never throws;
/// missing data is reported via null fields so the check degrades honestly.
/// </summary>
public interface IPowerPlanSource
{
    PowerPlanSnapshot GetSnapshot();
}

/// <summary>Snapshot of the active power plan.</summary>
public sealed record PowerPlanSnapshot
{
    /// <summary>Friendly name of the active plan (e.g. "High performance", "Balanced").</summary>
    public string? ActivePlanName { get; init; }

    /// <summary>Instance ID / GUID of the active plan.</summary>
    public string? ActivePlanId { get; init; }

    /// <summary>Description of the active plan.</summary>
    public string? ActivePlanDescription { get; init; }

    /// <summary>True when the power plan data could be read.</summary>
    public bool Available { get; init; }
}
