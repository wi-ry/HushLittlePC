using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Navigation;

namespace HushLittlePC.WinUI;

public sealed partial class IdleBehaviourPage : Page, ISettingsPage
{
    private SettingsPageContext? _context;
    private bool _loading;

    public IdleBehaviourPage()
    {
        InitializeComponent();
        IdleTimeoutSlider.Maximum = IdleTimeoutScale.MaxIndex;
        IdleTimeoutSlider.ThumbToolTipValueConverter = new IdleTimeoutToolTipConverter();
    }

    protected override void OnNavigatedTo(NavigationEventArgs args)
    {
        base.OnNavigatedTo(args);
        _context = args.Parameter as SettingsPageContext
            ?? throw new ArgumentException("IdleBehaviourPage requires a SettingsPageContext.", nameof(args));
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
            IdleTimeoutSlider.Value = IdleTimeoutScale.IndexOf(settings.IdleMinutes);
            ShowIdleTimeout(settings.IdleMinutes);
            EnabledToggle.IsOn = settings.Enabled;
            UnmuteOnActivityToggle.IsOn = settings.UnmuteOnActivity;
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

    private void IdleTimeoutSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_loading || _context is null)
            return;

        var minutes = IdleTimeoutScale.MinutesAt((int)Math.Round(args.NewValue));
        ShowIdleTimeout(minutes);
        if (minutes == _context.Settings.IdleMinutes)
            return;

        _context.Settings.IdleMinutes = minutes;
        SaveSettings();
    }

    private void ShowIdleTimeout(int minutes)
    {
        var text = IdleTimeoutScale.Format(minutes);
        IdleTimeoutText.Text = text;
        AutomationProperties.SetItemStatus(IdleTimeoutSlider, text);
    }

    private void Setting_Toggled(object sender, RoutedEventArgs args)
    {
        if (_loading || _context is null || sender is not ToggleSwitch toggle)
            return;

        switch (toggle.Tag?.ToString())
        {
            case "Enabled":
                _context.Settings.Enabled = toggle.IsOn;
                break;
            case "UnmuteOnActivity":
                _context.Settings.UnmuteOnActivity = toggle.IsOn;
                break;
            default:
                return;
        }

        SaveSettings();
    }

    private void SaveSettings()
    {
        if (_context is null)
            return;

        SettingsStore.Save(_context.Settings);
        _context.SettingsChanged();
    }
}

/// <summary>Shows the slider thumb tooltip as a time ("1 hr 30 min") instead of a step index.</summary>
internal sealed partial class IdleTimeoutToolTipConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        IdleTimeoutScale.Format(IdleTimeoutScale.MinutesAt((int)Math.Round(System.Convert.ToDouble(value))));

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
