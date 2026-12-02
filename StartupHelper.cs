using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace ThermalrightVision;

public static class StartupHelper
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "ThermalrightVision";

    // Task Manager: 0x02 = enabled, 0x03 = disabled.
    private static readonly byte[] ApprovedEnabled = { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

    public static void EnsureRegistered(bool wantStartup, string exePath)
    {
        if (!wantStartup)
        {
            Remove();
            return;
        }

        string desired = Quote(exePath);
        using var run = OpenWritable(RunKey);
        if (!string.Equals(run.GetValue(ValueName) as string, desired, StringComparison.OrdinalIgnoreCase))
            run.SetValue(ValueName, desired);

        using var approved = OpenWritable(ApprovedKey);
        if (approved.GetValue(ValueName) is null)
            approved.SetValue(ValueName, ApprovedEnabled, RegistryValueKind.Binary);
    }

    public static void SetEnabled(bool enabled, string exePath)
    {
        if (!enabled)
        {
            Remove();
            return;
        }

        using var run = OpenWritable(RunKey);
        run.SetValue(ValueName, Quote(exePath));
        using var approved = OpenWritable(ApprovedKey);
        approved.SetValue(ValueName, ApprovedEnabled, RegistryValueKind.Binary);
    }

    public static void Apply(bool enabled, string exePath) => EnsureRegistered(enabled, exePath);

    public static bool IsEnabled()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        if (run?.GetValue(ValueName) is not string)
            return false;

        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: false);
        if (approved?.GetValue(ValueName) is not byte[] data || data.Length == 0)
            return true;

        return data[0] == 0x02;
    }

    public static void PersistRunAtLogin(string baseDir, bool enabled)
    {
        string path = AppConfig.ConfigPath(baseDir);
        if (!File.Exists(path)) return;
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (node is null) return;
            node["runAtLogin"] = enabled;
            File.WriteAllText(path, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public static void OpenConfigFolder(string baseDir)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = baseDir,
            UseShellExecute = true
        });
    }

    private static void Remove()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        run?.DeleteValue(ValueName, throwOnMissingValue: false);
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
        approved?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private static RegistryKey OpenWritable(string path) =>
        Registry.CurrentUser.OpenSubKey(path, writable: true)
        ?? Registry.CurrentUser.CreateSubKey(path, true);

    private static string Quote(string exePath) => $"\"{exePath}\"";
}
