using PCDiag.Infrastructure;

namespace PCDiag.Checks.Gaming;

/// <summary>
/// Reads the active power plan from WMI (Win32_PowerPlan in root\cimv2\power).
/// Read-only; never throws.
/// </summary>
public sealed class WmiPowerPlanSource : IPowerPlanSource
{
    public PowerPlanSnapshot GetSnapshot()
    {
        var row = WmiQuery.Query(
            "SELECT ElementName, InstanceID, Description FROM Win32_PowerPlan WHERE IsActive = TRUE",
            "root\\cimv2\\power").FirstOrDefault();

        if (row is null)
            return new PowerPlanSnapshot { Available = false };

        return new PowerPlanSnapshot
        {
            ActivePlanName = WmiQuery.GetString(row, "ElementName"),
            ActivePlanId = WmiQuery.GetString(row, "InstanceID"),
            ActivePlanDescription = WmiQuery.GetString(row, "Description"),
            Available = true
        };
    }
}
