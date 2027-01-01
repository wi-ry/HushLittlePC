using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HushLittlePC.WinUI;

/// <summary>State handed to settings pages through <see cref="Frame.Navigate(Type, object)"/>.</summary>
public sealed record SettingsPageContext(Settings Settings, Action SettingsChanged);

public interface ISettingsPage
{
    void LoadFromSettings();
    void FocusSetting(string controlName);
}

public sealed partial class SettingsPage : Page, ISettingsPage
{
    private SettingsPageContext? _context;
    private bool _loading;

    public SettingsPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        _context = args.Parameter as SettingsPageContext
            ?? throw new ArgumentException("SettingsPage requires a SettingsPageContext.", nameof(args));
        LoadFromSettings();
    }

    public void LoadFromSettings()
    {
        if (_context is null)
            return;

        var settings = _context.Settings;
        _loading = true;
        try
        {
            ShowNotificationToggle.IsOn = settings.ShowNotification;
            RunOnStartupToggle.IsOn = settings.RunOnStartup;
            RunOnStartupCard.Description = StartupManager.IsBlocked
                ? "Windows is controlling this. Check Settings > Apps > Startup, or your organization's policy."
                : "Start Hush Little PC when you sign in to Windows.";
            ShowSettingsOnStartupToggle.IsOn = settings.ShowSettingsOnStartup;
        }
        finally
        {
            _loading = false;
        }
    }

    public void FocusSetting(string controlName)
    {
        if (FindName(controlName) is Control control)
            control.Focus(FocusState.Programmatic);
    }

    private void Setting_Toggled(object sender, RoutedEventArgs args)
    {
        if (_loading || _context is null || sender is not ToggleSwitch toggle)
            return;

        var settings = _context.Settings;
        switch (toggle.Tag?.ToString())
        {
            case "ShowNotification":
                settings.ShowNotification = toggle.IsOn;
                break;
            case "RunOnStartup":
                settings.RunOnStartup = toggle.IsOn;
                break;
            case "ShowSettingsOnStartup":
                settings.ShowSettingsOnStartup = toggle.IsOn;
                break;
            default:
                return;
        }

        SettingsStore.Save(settings);
        _context.SettingsChanged();
    }
}
