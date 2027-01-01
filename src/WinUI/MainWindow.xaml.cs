using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using WinRT.Interop;

namespace HushLittlePC.WinUI;

public sealed partial class MainWindow : Window
{
    private readonly Settings _settings;
    private readonly Action _settingsChanged;
    private readonly AppWindow _appWindow;
    private readonly bool _closeToTrayEnabled;
    private readonly SearchableSetting[] _searchableSettings =
    [
        new("Run at startup", "general", nameof(SettingsPage.RunOnStartupToggle), "startup sign in launch windows"),
        new("Open settings on startup", "general", nameof(SettingsPage.ShowSettingsOnStartupToggle), "startup open window launch"),
        new("Show mute notifications", "general", nameof(SettingsPage.ShowNotificationToggle), "notifications alerts toast mute"),
        new("Enable Hush Little PC", "idle", nameof(IdleBehaviourPage.EnabledToggle), "enable disable pause automatic"),
        new("Mute after inactivity", "idle", nameof(IdleBehaviourPage.IdleTimeoutSlider), "idle timeout minutes time"),
        new("Unmute when I come back", "idle", nameof(IdleBehaviourPage.UnmuteOnActivityToggle), "activity return restore audio"),
        new("Stay unmuted while audio is playing", "advanced", nameof(AdvancedOptionsPage.SkipWhileAudioPlayingToggle), "playback audio sound detection"),
        new("Advanced audio detection", "advanced", nameof(AdvancedOptionsPage.AdvancedAudioDetectionToggle), "silence playback detection"),
        new("Mute when the output device changes", "advanced", nameof(AdvancedOptionsPage.MuteOnDeviceChangeToggle), "output device switch change"),
    ];
    private bool _allowClose;

    public MainWindow(Settings settings, Action settingsChanged, bool closeToTrayEnabled)
    {
        _settings = settings;
        _settingsChanged = settingsChanged;
        _closeToTrayEnabled = closeToTrayEnabled;

        InitializeComponent();
        Title = "Hush Little PC";

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            SystemBackdrop = new MicaBackdrop();

        var windowHandle = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(windowHandle);
        _appWindow = AppWindow.GetFromWindowId(windowId)
            ?? throw new InvalidOperationException("The WinUI window could not be resolved to an AppWindow.");

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (File.Exists(iconPath))
        {
            _appWindow.SetIcon(iconPath);
            AppTitleBarIcon.ImageSource = new BitmapImage(new Uri(iconPath, UriKind.Absolute));
        }

        var dpi = GetDpiForWindow(windowHandle);
        var scale = dpi == 0 ? 1.0 : dpi / 96.0;
        _appWindow.Resize(new SizeInt32
        {
            Width = (int)Math.Round(1000 * scale),
            Height = (int)Math.Round(720 * scale)
        });

        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)Math.Round(500 * scale);
            presenter.PreferredMinimumHeight = (int)Math.Round(500 * scale);
        }

        _appWindow.Closing += AppWindow_Closing;
        ShowSettingsPage();
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr windowHandle);

    private void Navigation_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item)
            return;

        var (pageType, parameter) = item.Tag?.ToString() switch
        {
            "general" => (typeof(SettingsPage), (object?)CreateSettingsPageContext()),
            "idle" => (typeof(IdleBehaviourPage), CreateSettingsPageContext()),
            "advanced" => (typeof(AdvancedOptionsPage), CreateSettingsPageContext()),
            "about" => (typeof(AboutPage), null),
            _ => (null, null)
        };

        if (pageType is null || ContentFrame.CurrentSourcePageType == pageType)
            return;

        ContentFrame.Navigate(pageType, parameter, args.RecommendedNavigationTransitionInfo);
        ContentFrame.BackStack.Clear();
    }

    private SettingsPageContext CreateSettingsPageContext() => new(_settings, _settingsChanged);

    private void SettingsSearchBox_TextChanged(
        AutoSuggestBox sender,
        AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        var query = sender.Text.Trim();
        sender.ItemsSource = string.IsNullOrEmpty(query)
            ? Array.Empty<SearchableSetting>()
            : _searchableSettings
                .Where(setting => setting.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToArray();
    }

    private void SettingsSearchBox_SuggestionChosen(
        AutoSuggestBox sender,
        AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is SearchableSetting setting)
            NavigateToSetting(setting);
    }

    private void SettingsSearchBox_QuerySubmitted(
        AutoSuggestBox sender,
        AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var setting = args.ChosenSuggestion as SearchableSetting
            ?? sender.ItemsSource?.OfType<SearchableSetting>().FirstOrDefault();
        if (setting is not null)
            NavigateToSetting(setting);
    }

    private void NavigateToSetting(SearchableSetting setting)
    {
        var item = Navigation.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(candidate => candidate.Tag?.ToString() == setting.PageTag);
        if (item is null)
            return;

        Navigation.SelectedItem = item;
        if (ContentFrame.Content is ISettingsPage page)
            page.FocusSetting(setting.ControlName);
    }

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args) =>
        Navigation.IsPaneOpen = !Navigation.IsPaneOpen;

    private void ShowSettingsPage()
    {
        Navigation.SelectedItem = Navigation.MenuItems[0];
        if (ContentFrame.Content is ISettingsPage page)
        {
            page.LoadFromSettings();
        }
        else
        {
            ContentFrame.Navigate(
                typeof(SettingsPage),
                CreateSettingsPageContext(),
                new SuppressNavigationTransitionInfo());
            ContentFrame.BackStack.Clear();
        }
    }

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose || !_closeToTrayEnabled)
            return;

        args.Cancel = true;
        sender.Hide();
    }

    public void RefreshSettings() =>
        (ContentFrame.Content as ISettingsPage)?.LoadFromSettings();

    public void ShowFromTray()
    {
        ShowSettingsPage();
        _appWindow.Show();
        Activate();
    }

    public void ExitApplication()
    {
        _allowClose = true;
        Close();
    }

    private sealed record SearchableSetting(string Name, string PageTag, string ControlName, string Keywords)
    {
        public string SearchText => $"{Name} {Keywords}";
    }
}
