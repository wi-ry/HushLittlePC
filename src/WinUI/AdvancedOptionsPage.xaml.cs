using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace HushLittlePC.WinUI;

public sealed partial class AdvancedOptionsPage : Page, ISettingsPage
{
    private SettingsPageContext? _context;
    private bool _loading;

    public AdvancedOptionsPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        _context = args.Parameter as SettingsPageContext
            ?? throw new ArgumentException("AdvancedOptionsPage requires a SettingsPageContext.", nameof(args));
        LoadFromSettings();
    }

    public void LoadFromSettings()
    {
        if (_context is null)
            return;

        _loading = true;
        try
        {
            SkipWhileAudioPlayingToggle.IsOn = _context.Settings.SkipWhileAudioPlaying;
            AdvancedAudioDetectionToggle.IsOn = _context.Settings.AdvancedAudioDetection;
            MuteOnDeviceChangeToggle.IsOn = _context.Settings.MuteOnDeviceChange;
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

        switch (toggle.Tag?.ToString())
        {
            case "SkipWhileAudioPlaying":
                _context.Settings.SkipWhileAudioPlaying = toggle.IsOn;
                break;
            case "AdvancedAudioDetection":
                _context.Settings.AdvancedAudioDetection = toggle.IsOn;
                break;
            case "MuteOnDeviceChange":
                _context.Settings.MuteOnDeviceChange = toggle.IsOn;
                break;
            default:
                return;
        }

        SettingsStore.Save(_context.Settings);
        _context.SettingsChanged();
    }
}
