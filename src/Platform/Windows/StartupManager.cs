using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace HushLittlePC;

static class StartupManager
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string StartupTaskId = "HushLittlePCStartup";   // must match AppxManifest.xml
    const int APPMODEL_ERROR_NO_PACKAGE = 15700;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetCurrentPackageFullName(ref uint length, StringBuilder? name);

    /// <summary>True when running from an MSIX package (e.g. the Microsoft Store version).</summary>
    internal static bool IsPackaged
    {
        get { uint len = 0; return GetCurrentPackageFullName(ref len, null) != APPMODEL_ERROR_NO_PACKAGE; }
    }

    /// <summary>True when Windows (the user or a policy) overrides the in-app startup setting.</summary>
    public static bool IsBlocked { get; private set; }

    /// <summary>Reconciles the saved setting with Windows at launch and returns the effective value.
    /// A startup task enabled or disabled in Windows is respected rather than overwritten.</summary>
    public static Task<bool> SyncAsync(bool saved) => ApplyAsync(saved, userRequested: false);

    /// <summary>Applies a change made in the app and returns the value actually in effect.</summary>
    public static Task<bool> SetAsync(bool enable) => ApplyAsync(enable, userRequested: true);

    static async Task<bool> ApplyAsync(bool enable, bool userRequested)
    {
        try
        {
            if (!IsPackaged)
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                if (key != null) PortableStartupRegistration.Set(key, enable, Environment.ProcessPath);
                return enable;
            }

            // Packaged apps can't use the HKCU Run key (writes are redirected); they use the manifest's StartupTask.
            var task = await StartupTask.GetAsync(StartupTaskId);
            var state = task.State;

            if (userRequested && !enable)
            {
                task.Disable();
                state = task.State;
            }
            else if (enable && state == StartupTaskState.Disabled)
            {
                state = await task.RequestEnableAsync();
            }

            var enabled = state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
            IsBlocked = state is StartupTaskState.DisabledByUser or StartupTaskState.DisabledByPolicy
                || (userRequested && enabled != enable);
            return enabled;
        }
        catch (Exception exception)
        {
            AppLog.Warning($"Unable to {(enable ? "enable" : "disable")} startup registration.", exception);
            return enable;
        }
    }
}
