namespace PCDiag.Inventory;

/// <summary>
/// Orchestrates all inventory providers and returns a single aggregate
/// <see cref="SystemInventory"/>. Each provider is isolated so a failure
/// in one section does not prevent the rest from being collected.
/// </summary>
public static class SystemInventoryCollector
{
    public static SystemInventory Collect()
    {
        return new SystemInventory
        {
            System = SafeCollect(() => SystemInfoProvider.Collect(), new OsInfo()),
            Hardware = SafeCollect(() => HardwareInfoProvider.Collect(), new HardwareInfo()),
            Network = SafeCollect(() => NetworkAdapterProvider.Collect(), new NetworkInfo()),
            Windows = SafeCollect(() => WindowsInfoProvider.Collect(), new WindowsInfo())
        };
    }

    private static T SafeCollect<T>(Func<T> provider, T fallback) where T : class
    {
        try
        {
            return provider();
        }
        catch
        {
            return fallback;
        }
    }
}