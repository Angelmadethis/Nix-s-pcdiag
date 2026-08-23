using Microsoft.Win32;

namespace PCDiag.Checks.Gaming;

/// <summary>
/// Reads graphics-related gaming settings from the Windows registry.
/// Read-only; never throws. Missing keys are reported as null.
/// </summary>
public sealed class RegistryGraphicsSettingsSource : IGraphicsSettingsSource
{
    public GraphicsSettingsSnapshot GetSnapshot()
    {
        var gameDvrEnabled = ReadDword("HKCU\\System\\GameConfigStore", "GameDVR_Enabled");
        var gameDvrCapture = ReadDword("HKCU\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\GameDVR", "AppCaptureEnabled");
        var gameMode = ReadDword("HKCU\\Software\\Microsoft\\GameBar", "AutoGameModeEnabled");
        var hwSchMode = ReadDword("HKLM\\SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers", "HwSchMode");

        return new GraphicsSettingsSnapshot
        {
            GameDvrEnabled = gameDvrEnabled.HasValue ? gameDvrEnabled.Value != 0 : null,
            GameDvrCaptureEnabled = gameDvrCapture.HasValue ? gameDvrCapture.Value != 0 : null,
            GameModeEnabled = gameMode.HasValue ? gameMode.Value != 0 : null,
            HwSchMode = hwSchMode,
            AnyAvailable = gameDvrEnabled.HasValue || gameDvrCapture.HasValue
                           || gameMode.HasValue || hwSchMode.HasValue
        };
    }

    private static int? ReadDword(string keyPath, string valueName)
    {
        try
        {
            var key = keyPath.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase)
                ? Registry.LocalMachine.OpenSubKey(keyPath["HKLM\\".Length..])
                : Registry.CurrentUser.OpenSubKey(keyPath["HKCU\\".Length..]);

            if (key is null)
                return null;

            using (key)
            {
                var value = key.GetValue(valueName);
                return value is int i ? i : null;
            }
        }
        catch
        {
            return null;
        }
    }
}
