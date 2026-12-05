using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Afterglow.Core;
using Afterglow.Framework;
using Afterglow.Localization;
using Afterglow.Models;
using Afterglow.PlatformInterop;
using Afterglow.Services;
using Afterglow.Utils;
using Afterglow.Utils.Extensions;
using Afterglow.ViewModels;
using Afterglow.ViewModels.Components;
using Afterglow.ViewModels.Components.Settings;
using Afterglow.ViewModels.Dialogs;
using Afterglow.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Material.Styles.Themes;
using Microsoft.Extensions.DependencyInjection;
using PowerKit.Extensions;

namespace Afterglow;

public partial class App : Application, IDisposable
{
    private readonly ServiceProvider _services;
    private readonly SettingsService _settingsService;
    private readonly MainViewModel _mainViewModel;

    private NotifyIcon? _notifyIcon;
    private IDisposable? _notifyIconSubscription;
    private IDisposable? _hueSubscription;
    private IDisposable? _themeSubscription;
    private IDisposable? _skyBackdropSubscription;
    private IDisposable? _sessionEndingSubscription;
    private TrayMenuWindow? _trayMenu;
    private TaskCompletionSource? _mainWindowLoaded;
    private int _isDisposed;

    public App()
    {
        var services = new ServiceCollection();

        // Framework
        services.AddSingleton<DialogManager>();
        services.AddSingleton<ViewManager>();
        services.AddSingleton<ViewModelManager>();

        // Services
        services.AddSingleton<ExternalApplicationService>();
        services.AddSingleton<GameDetectionService>();
        services.AddSingleton<LocalizationManager>();
        services.AddSingleton<MonitorService>();
        services.AddSingleton<GammaService>();
        services.AddSingleton<GrayscaleService>();
        services.AddSingleton<HotKeyService>();
        services.AddSingleton<SettingsService>();
        services.AddSingleton<UpdateService>();
        services.AddSingleton<HueService>();
        services.AddSingleton<WallpaperService>();
        services.AddSingleton<WeatherService>();
        services.AddSingleton<LocationService>();

        // View models
        services.AddTransient<MainViewModel>();
        services.AddSingleton<DashboardViewModel>();
        services.AddTransient<MessageBoxViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<SettingsTabViewModelBase, CycleSettingsTabViewModel>();
        services.AddTransient<SettingsTabViewModelBase, ScheduleSettingsTabViewModel>();
        services.AddTransient<SettingsTabViewModelBase, RulesSettingsTabViewModel>();
        services.AddTransient<SettingsTabViewModelBase, ControlsSettingsTabViewModel>();
        services.AddTransient<SettingsTabViewModelBase, WallpaperSettingsTabViewModel>();
        services.AddTransient<SettingsTabViewModelBase, SmartLightsSettingsTabViewModel>();

        _services = services.BuildServiceProvider(true);
        _settingsService = _services.GetRequiredService<SettingsService>();
        _mainViewModel = _services.GetRequiredService<ViewModelManager>().GetMainViewModel();
    }

    public override void Initialize()
    {
        base.Initialize();

        AvaloniaXamlLoader.Load(this);

        DataContext = _mainViewModel;
    }

    // Whether the app is shown in its light palette (rather than the dark one) now
    private bool IsLightTheme => ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;

    // Dark or light, as set: or as Windows' app mode is (which the app then follows as it
    // changes), or light while the sun is up and dark from sunset (checked once a minute)
    private void ApplyThemeSetting()
    {
        var theme = _settingsService.Theme;
        RequestedThemeVariant = theme switch
        {
            AppTheme.Light => Avalonia.Styling.ThemeVariant.Light,
            AppTheme.Dark => Avalonia.Styling.ThemeVariant.Dark,
            AppTheme.Sun => IsSunUp()
                ? Avalonia.Styling.ThemeVariant.Light
                : Avalonia.Styling.ThemeVariant.Dark,
            _ => Avalonia.Styling.ThemeVariant.Default,
        };

        if (theme == AppTheme.Sun)
        {
            _sunThemeTimer ??= new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMinutes(1),
            };
            _sunThemeTimer.Tick -= OnSunThemeTimerTick;
            _sunThemeTimer.Tick += OnSunThemeTimerTick;
            _sunThemeTimer.Start();
        }
        else
        {
            _sunThemeTimer?.Stop();
        }
    }

    private DispatcherTimer? _sunThemeTimer;

    private void OnSunThemeTimerTick(object? sender, EventArgs args) => ApplyThemeSetting();

    // (by the real time of day, not the one the 24-hour preview or stepping through the day is
    // at, so that the windows don't flicker between light and dark while it plays)
    private bool IsSunUp() =>
        _mainViewModel.Dashboard.SolarTimes.IsSunUpAt(TimeOnly.FromDateTime(DateTime.Now));

    // The app's palette (dark or light, in neutral grays as Windows 11's are), applied on top of
    // the Material theme so that standard controls (text boxes, drop-downs, scroll bars, sliders,
    // etc.) match it too
    private void InitializeTheme()
    {
        var theme = IsLightTheme ? CreateLightMaterialTheme() : CreateDarkMaterialTheme();
        this.LocateMaterialTheme<MaterialThemeBase>().CurrentTheme = theme;
    }

    private static Theme CreateDarkMaterialTheme()
    {
        var accent = Color.Parse("#6C8CD5");
        var theme = Theme.Create(Theme.Dark, accent, accent);

        theme.Background = Color.Parse("#202020");
        theme.Paper = Color.Parse("#202020");
        theme.CardBackground = Color.Parse("#292929");
        theme.ToolBarBackground = Color.Parse("#1B1B1B");
        theme.Body = Color.Parse("#F2F2F2");
        theme.BodyLight = Color.Parse("#A3A3A3");
        theme.Divider = Color.Parse("#353535");
        theme.Selection = Color.Parse("#3A4660");
        theme.CheckBoxOff = Color.Parse("#A3A3A3");
        theme.CheckBoxDisabled = Color.Parse("#515151");
        theme.ToolTipBackground = Color.Parse("#1F1F1F");
        theme.ChipBackground = Color.Parse("#3E3E3E");
        theme.TextBoxBorder = Color.Parse("#515151");
        theme.TextAreaBorder = Color.Parse("#515151");
        theme.TextAreaInactiveBorder = Color.Parse("#3E3E3E");
        theme.TextFieldBoxBackground = Color.Parse("#1F1F1F");
        theme.TextFieldBoxHoverBackground = Color.Parse("#373737");
        theme.TextFieldBoxDisabledBackground = Color.Parse("#2A2A2A");
        theme.FlatButtonClick = Color.Parse("#404040");
        theme.FlatButtonRipple = Color.Parse("#515151");

        return theme;
    }

    private static Theme CreateLightMaterialTheme()
    {
        var accent = Color.Parse("#4E6FBF");
        var theme = Theme.Create(Theme.Light, accent, accent);

        theme.Background = Color.Parse("#F3F3F3");
        theme.Paper = Color.Parse("#F3F3F3");
        theme.CardBackground = Color.Parse("#FFFFFF");
        theme.ToolBarBackground = Color.Parse("#EEEEEE");
        theme.Body = Color.Parse("#1F1F1F");
        theme.BodyLight = Color.Parse("#626262");
        theme.Divider = Color.Parse("#E6E6E6");
        theme.Selection = Color.Parse("#C9D6EE");
        theme.CheckBoxOff = Color.Parse("#919191");
        theme.CheckBoxDisabled = Color.Parse("#CCCCCC");
        theme.ToolTipBackground = Color.Parse("#FFFFFF");
        theme.ChipBackground = Color.Parse("#E8E8E8");
        theme.TextBoxBorder = Color.Parse("#CCCCCC");
        theme.TextAreaBorder = Color.Parse("#CCCCCC");
        theme.TextAreaInactiveBorder = Color.Parse("#E0E0E0");
        theme.TextFieldBoxBackground = Color.Parse("#F6F6F6");
        theme.TextFieldBoxHoverBackground = Color.Parse("#F1F1F1");
        theme.TextFieldBoxDisabledBackground = Color.Parse("#F2F2F2");
        theme.FlatButtonClick = Color.Parse("#E0E0E0");
        theme.FlatButtonRipple = Color.Parse("#CCCCCC");

        return theme;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Load settings and enable automatic debounced persistence for all live edits
        _settingsService.Load();
        _settingsService.EnableAutoSave(syncUserRegistry: true);

        // Dark or light, as set, from the start (the windows are created in it)
        ApplyThemeSetting();
        _themeSubscription = _settingsService.WatchProperty(o => o.Theme, _ => ApplyThemeSetting());
        _sessionEndingSubscription = SessionEvents.RegisterSessionEnding(isEnding =>
        {
            if (isEnding)
            {
                _settingsService.FlushPendingSaves(
                    includeUserRegistry: true,
                    includeElevatedRegistry: false,
                    resyncOnRegistryFailure: false
                );
            }
        });

        // Make Hue lights follow the cycle as the screen shows it, if that's turned on (only
        // while Afterglow is on, or the cycle preview is playing)
        var hueService = _services.GetRequiredService<HueService>();
        var dashboard = _mainViewModel.Dashboard;
        hueService.SetCycleEnabled(dashboard.IsEnabled);
        hueService.SetTargetSource(() =>
            new HueTarget(
                dashboard.LightConfiguration,
                dashboard.IsScreenPausedAutomatically,
                dashboard.IsCyclePreviewEnabled
            )
        );

        // Draw the desktop wallpaper as the sky, and set the accent color to a color of the sky
        // for the part of the day, if that's turned on, but not while the cycle preview plays
        // through the day (other than when stepping through it). The sky shows the weather, if
        // that's turned on (also when stepping through the day, for the times the forecast covers,
        // and clear otherwise), and holds still for a moment while the weather isn't known yet
        // (e.g. at startup, before the network is up).
        var wallpaperService = _services.GetRequiredService<WallpaperService>();
        var weatherService = _services.GetRequiredService<WeatherService>();
        wallpaperService.SetTargetSource(() =>
            weatherService.IsWaiting
            && !dashboard.IsSteppingThroughDay
            && !dashboard.IsCyclePreviewEnabled
                ? null
                : new WallpaperTarget(
                    dashboard.Phase.Stage,
                    dashboard.SunElevation,
                    dashboard.IsSteppingThroughDay || dashboard.IsCyclePreviewEnabled,
                    weatherService.GetAt(dashboard.Instant, dashboard.SunAzimuth)
                        ?? SkyConditions.Clear,
                    dashboard.Instant,
                    _settingsService.Location,
                    dashboard.SunAzimuth,
                    dashboard.IsCyclePreviewEnabled && !dashboard.IsSteppingThroughDay
                )
        );
        weatherService.ShowRequested += (_, _) => wallpaperService.ShowNow();

        // The windows' backdrop is tinted with the sky while it's drawn (see MicaBackdrop)
        MicaBackdrop.IsSkyDrawn = () => _settingsService.IsDynamicWallpaperEnabled;
        MicaBackdrop.SkySource = wallpaperService.ComputeCurrentGradient;
        _skyBackdropSubscription = _settingsService.WatchProperty(
            o => o.IsDynamicWallpaperEnabled,
            _ => MicaBackdrop.NotifyDesktopChanged()
        );
        weatherService.Updated += (_, _) => wallpaperService.NotifyTargetChanged();
        weatherService.Updated += (_, _) => MicaBackdrop.NotifyDesktopChanged();

        // The dashboard says what the wallpaper shows (and when it's waiting for the weather)
        dashboard.WallpaperStatusSource = () =>
            !_settingsService.IsDynamicWallpaperEnabled ? null
            : weatherService.IsWaiting ? new WallpaperStatus(SkyKind.Clear, IsWaiting: true)
            : wallpaperService.Status;

        // The tray menu says what the weather is now: as the sky names it (so that it says the
        // same as the dashboard), unless the sky shows another time of day
        // (named as the sky is drawn for it now, with the latest observation blended in, rather
        // than from what the sky shows, which catches up a moment later after the location or the
        // weather changes)
        dashboard.CurrentWeatherSource = () =>
            !weatherService.IsWaiting
            && weatherService.GetForecastAt(DateTimeOffset.Now) is { } forecast
                ? (
                    weatherService.GetAt(DateTimeOffset.Now)?.Kind ?? forecast.Conditions.Kind,
                    forecast.Temperature
                )
                : null;

        // Everything that says what the weather is shows the new weather (or that it's loading)
        // together, as soon as it changes
        weatherService.Updated += (_, _) =>
            Dispatcher.UIThread.Post(dashboard.NotifyWeatherChanged);
        weatherService.ShowRequested += (_, _) =>
            Dispatcher.UIThread.Post(dashboard.NotifyWeatherChanged);

        void OnDashboardChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            // The interface's accent color follows what the screen shows
            if (args.PropertyName == nameof(DashboardViewModel.CurrentConfiguration))
                UpdateAccent(dashboard.CurrentConfiguration.Temperature);

            // (and the windows' backdrop, the sky stepped to)
            if (
                args.PropertyName
                    is nameof(DashboardViewModel.IsSteppingThroughDay)
                        or nameof(DashboardViewModel.Instant)
                && (
                    dashboard.IsSteppingThroughDay
                    || args.PropertyName != nameof(DashboardViewModel.Instant)
                )
                && !dashboard.IsCyclePreviewEnabled
            )
                MicaBackdrop.NotifyDesktopChanged();

            switch (args.PropertyName)
            {
                case nameof(DashboardViewModel.IsEnabled):
                    hueService.SetCycleEnabled(dashboard.IsEnabled);
                    break;

                // Stepping through the day or playing the 24h cycle preview
                case nameof(DashboardViewModel.Instant)
                    when dashboard.IsSteppingThroughDay || dashboard.IsCyclePreviewEnabled:
                    hueService.NotifyTargetChanged();
                    wallpaperService.NotifyTargetChanged();
                    break;

                case nameof(DashboardViewModel.TemperatureOffset)
                or nameof(DashboardViewModel.BrightnessOffset):
                    hueService.NotifyUserChange();
                    hueService.NotifyTargetChanged();
                    break;

                // Whatever changes what the screen shows (the instant moves on every update)
                case nameof(DashboardViewModel.IsCyclePreviewEnabled):
                    hueService.NotifyTargetChanged();
                    wallpaperService.NotifyTargetChanged();
                    break;

                case nameof(DashboardViewModel.TargetConfiguration)
                or nameof(DashboardViewModel.IsPaused)
                or nameof(DashboardViewModel.PausedMonitors):
                    hueService.NotifyTargetChanged();
                    break;
            }
        }

        dashboard.PropertyChanged += OnDashboardChanged;
        UpdateAccent(dashboard.CurrentConfiguration.Temperature);
        _hueSubscription = PowerKit.Disposable.Create(() =>
            dashboard.PropertyChanged -= OnDashboardChanged
        );
        hueService.Start();
        wallpaperService.Start();
        weatherService.Start();
        _services.GetRequiredService<LocationService>().Start();

        // The cycle runs whether or not the window is ever shown
        _ = dashboard.InitializeAsync();

        // Initialize the lifetime
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // The window may not exist (see ShowMainWindow), so the app keeps running without
            // one, until it's told to exit
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Started hidden, the window isn't even created, unless there's something to tell
            // the user right away (e.g. the welcome message)
            if (!_mainViewModel.IsStartHidden || _mainViewModel.HasStartupMessages)
                ShowMainWindow();

            // Although `App.Dispose()` is invoked from `Program.Main(...)`, on some platforms
            // it may be called too late in the shutdown lifecycle. Attach an exit
            // handler to ensure timely disposal as a safeguard.
            // https://github.com/Tyrrrz/YoutubeDownloader/issues/795
            desktop.Exit += (_, _) => Dispose();

            // Save pending changes and remove the tray icon even if the app goes down abruptly
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            Dispatcher.UIThread.UnhandledException += OnDispatcherUnhandledException;

            InitializeNotifyIcon();

            // Launching the app again shows the running instance (e.g. hidden in the tray)
            Program.ListenForActivation(() => Dispatcher.UIThread.Post(ShowMainWindow));
        }

        // Initialize the theme; must be done after the main window is created.
        // The Material theme also applies its own (XAML-defined) palette in a deferred manner
        // during startup, so apply the custom palette again once that has happened.
        InitializeTheme();
        Dispatcher.UIThread.Post(InitializeTheme, DispatcherPriority.Background);

        base.OnFrameworkInitializationCompleted();
    }

    private double _accentTemperature = double.NaN;
    private bool _isAccentLight;

    // Recolors the accent brushes (in place, so that everything using them follows) for the color
    // temperature the screen is at: amber at night, blue in the day (deeper on the light palette,
    // so that it stands out against white, and text in it can be read)
    private void UpdateAccent(double temperature)
    {
        // Steps smaller than this can't be seen, and it spares redrawing on every tick of a
        // transition
        var rounded = Math.Round(temperature / 25) * 25;
        var isLight = IsLightTheme;
        if (rounded.Equals(_accentTemperature) && isLight == _isAccentLight)
            return;

        _accentTemperature = rounded;
        _isAccentLight = isLight;

        var accent = TemperatureColors.GetAccent(rounded);
        var fill = isLight ? TemperatureColors.ForLightBackground(accent) : accent;
        var text = isLight ? TemperatureColors.ForLightBackgroundText(accent) : accent;

        void SetBrushColor(string key, Color color, byte alpha)
        {
            if (
                Resources.TryGetResource(key, null, out var resource)
                && resource is SolidColorBrush brush
            )
                brush.Color = Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        SetBrushColor("AccentBrush", fill, 0xFF);
        SetBrushColor("AccentTextBrush", text, 0xFF);
        SetBrushColor("AccentSoftBrush", fill, isLight ? (byte)0x22 : (byte)0x24);
        SetBrushColor("AccentTrackBrush", fill, isLight ? (byte)0x66 : (byte)0x73);
        SetBrushColor("AccentBorderBrush", fill, isLight ? (byte)0xA6 : (byte)0x8C);
        SetBrushColor("OnAccentBrush", isLight ? Colors.White : Color.Parse("#181818"), 0xFF);
    }

    // The Material theme rebuilds its palette from the base settings whenever the theme variant
    // changes (which also happens during startup), so the custom palette has to be re-applied.
    // Defer it, so that it runs after the Material theme has processed the change itself.
    // (the accent follows too, as it's deeper on the light palette)
    private void Application_OnActualThemeVariantChanged(object? sender, EventArgs args)
    {
        Dispatcher.UIThread.Post(InitializeTheme);
        UpdateAccent(_mainViewModel.Dashboard.CurrentConfiguration.Temperature);
    }

    // Read from the app's own resources, rather than from the executable: when launched through
    // the dotnet host (e.g. 'dotnet run' or debugging), the executable is dotnet.exe instead
    private static byte[]? TryReadAppIcon()
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://Afterglow/favicon.ico"));
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);

            return buffer.ToArray();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to read the application icon: {ex}");
            return null;
        }
    }

    private void InitializeNotifyIcon()
    {
        _notifyIcon = new NotifyIcon(_mainViewModel.Dashboard.StatusText, TryReadAppIcon());

        // Left click toggles the main window
        _notifyIcon.LeftClicked += (_, _) => Dispatcher.UIThread.Post(ToggleMainWindow);

        // Right click opens the tray menu next to the icon
        _notifyIcon.RightClicked += (_, anchor) =>
            Dispatcher.UIThread.Post(() => ShowTrayMenu(anchor));

        // Clicking the update's notification shows it (what's changed, and a button to update)
        _notifyIcon.NotificationClicked += (_, _) =>
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    await ShowMainWindowAsync();
                    await _mainViewModel.ShowUpdateAsync(true);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Failed to open update dialog from notification: {ex}");
                }
            });

        // A newer version is shown as soon as it's found (see AnnounceUpdateAsync)
        var updateService = _services.GetRequiredService<UpdateService>();

        _notifyIconSubscription = PowerKit.Disposable.Merge(
            _mainViewModel.Dashboard.WatchProperty(
                o => o.StatusText,
                v =>
                {
                    if (_notifyIcon is not null)
                        _notifyIcon.ToolTip = v;
                }
            ),
            updateService.WatchProperty(o => o.AvailableVersion, v => _ = AnnounceUpdateAsync(v))
        );
    }

    // Shows an update that's just been found (e.g. shortly after the PC starts), with what's
    // changed and a button to update, unless it was put off ("Later") for that version. If
    // something is fullscreen (e.g. a game), it isn't interrupted: a notification says so instead
    // (once for each version, as the dashboard keeps showing that an update is available), and
    // the update is shown the next time the window is opened.
    private async Task AnnounceUpdateAsync(Version? version)
    {
        if (version?.ToString(3) is not { } versionText)
            return;

        if (
            string.Equals(
                _settingsService.DismissedUpdateVersion,
                versionText,
                StringComparison.Ordinal
            )
        )
            return;

        var externalApplications = _services.GetRequiredService<ExternalApplicationService>();
        if (
            externalApplications.TryGetForegroundFullScreenMonitor(out var fullScreenMonitor)
            && fullScreenMonitor is not null
        )
        {
            _isUpdateAnnouncementPending = true;

            if (
                string.Equals(
                    _settingsService.NotifiedUpdateVersion,
                    versionText,
                    StringComparison.Ordinal
                )
            )
                return;

            _settingsService.NotifiedUpdateVersion = versionText;
            _settingsService.TrySaveToFile();

            _notifyIcon?.ShowNotification(
                string.Format(
                    _mainViewModel.LocalizationManager.UpdateAvailableTitle,
                    Program.Name,
                    versionText
                ),
                _mainViewModel.LocalizationManager.UpdateNotificationText
            );
            return;
        }

        _isUpdateAnnouncementPending = false;
        await ShowMainWindowAsync();
        await _mainViewModel.ShowUpdateAsync();
    }

    private void ShowTrayMenu(PlatformInterop.Rect anchor)
    {
        _trayMenu?.Close();

        var trayMenu = new TrayMenuWindow { DataContext = _mainViewModel };
        trayMenu.Closed += (_, _) =>
        {
            if (ReferenceEquals(_trayMenu, trayMenu))
            {
                _trayMenu = null;
                _mainViewModel.Dashboard.IsTrayMenuOpen = false;
            }
        };

        _trayMenu = trayMenu;
        _mainViewModel.Dashboard.IsTrayMenuOpen = true;
        trayMenu.ShowAt(anchor);
    }

    /// <summary>
    /// Shows the main window, creating it the first time. When the app starts hidden (as it
    /// does with Windows), the window isn't created until it's first shown, which may well be
    /// never: that saves about half of the app's memory and threads (for the window's rendering),
    /// for as long as it stays that way.
    /// </summary>
    public static void ShowMainWindow() => _ = ShowMainWindowAsync();

    /// <summary>
    /// Shows the main window (see <see cref="ShowMainWindow" />), and completes once it's ready
    /// to show a dialog (a new window takes a moment to load).
    /// </summary>
    public static Task ShowMainWindowAsync() =>
        (Current as App)?.ShowMainWindowAndPendingUpdateAsync() ?? Task.CompletedTask;

    // An update found while something was fullscreen, still to be shown when the window is next
    // opened (by any means, not only the first time it's created)
    private bool _isUpdateAnnouncementPending;

    private async Task ShowMainWindowAndPendingUpdateAsync()
    {
        await ShowMainWindowCoreAsync();

        if (_isUpdateAnnouncementPending)
        {
            _isUpdateAnnouncementPending = false;
            await _mainViewModel.ShowUpdateAsync();
        }
    }

    // The settings' own window, while they're open (made each time they're opened, and let go of
    // once closed)
    private SettingsWindow? _settingsWindow;

    /// <summary>
    /// Shows the settings in their own window (or brings that window to the front, if it's open).
    /// </summary>
    public static void ShowSettingsWindow(SettingsViewModel settings) =>
        (Current as App)?.ShowSettingsWindowCore(settings);

    /// <summary>
    /// Closes the settings window, if it's open, remembering its size.
    /// </summary>
    public static void CloseSettingsWindow() => (Current as App)?.CloseSettingsWindowCore();

    private void ShowSettingsWindowCore(SettingsViewModel settings)
    {
        if (_settingsWindow is null)
        {
            var window = new SettingsWindow
            {
                DataContext = settings,
                Width = _settingsService.SettingsWindowWidth,
                Height = _settingsService.SettingsWindowHeight,
            };

            window.Closing += (_, _) => RememberSettingsWindowSize(window);
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_settingsWindow, window))
                    _settingsWindow = null;
            };

            _settingsWindow = window;
            window.Show();
        }

        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;

        _settingsWindow.Activate();
    }

    private void RememberSettingsWindowSize(Avalonia.Controls.Window window)
    {
        // (a maximized or minimized window's size isn't the one to open it with next time)
        if (window.WindowState != WindowState.Normal)
            return;

        _settingsService.SettingsWindowWidth = window.ClientSize.Width;
        _settingsService.SettingsWindowHeight = window.ClientSize.Height;
    }

    private void CloseSettingsWindowCore()
    {
        if (_settingsWindow is not { } window)
            return;

        _settingsWindow = null;
        window.Close();
    }

    /// <summary>
    /// Hides the main window to the tray. Once created, it's kept (releasing it again wouldn't
    /// free anything, as the rendering stays loaded, and showing it again would take longer).
    /// </summary>
    public static void HideMainWindow()
    {
        if (Current is App app)
        {
            app._settingsService.FlushPendingSaves(
                includeUserRegistry: true,
                includeElevatedRegistry: app._mainViewModel.IsSettingsOpen
            );
        }

        Current?.ApplicationLifetime?.TryGetMainWindow()?.Hide();
    }

    public static void ToggleMainWindow()
    {
        // (a minimized window counts as hidden: clicking the tray icon brings it back)
        if (
            Current?.ApplicationLifetime?.TryGetMainWindow() is
            { IsVisible: true, WindowState: not Avalonia.Controls.WindowState.Minimized }
        )
            HideMainWindow();
        else
            ShowMainWindow();
    }

    private Task ShowMainWindowCoreAsync()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return Task.CompletedTask;

        if (desktop.MainWindow is not { } window)
        {
            window = _services.GetRequiredService<ViewManager>().TryBindWindow(_mainViewModel);
            if (window is null)
                return Task.CompletedTask;

            desktop.MainWindow = window;

            var loading = new TaskCompletionSource();
            _mainWindowLoaded = loading;
            window.Loaded += (_, _) => loading.TrySetResult();

            // The Material theme applies its own palette to a new window (deferred), so the
            // custom one is applied right away, and again once that has happened
            InitializeTheme();
            Dispatcher.UIThread.Post(InitializeTheme, DispatcherPriority.Background);
        }

        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;

        window.ShowActivateFocus();

        return _mainWindowLoaded?.Task ?? Task.CompletedTask;
    }

    private static void TryRun(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Cleanup step failed: {ex}");
        }
    }

    // Last-chance cleanup for when the app is crashing or being terminated, in which case the
    // regular shutdown may be skipped. May run on any thread, so it only does what's safe there.
    // (Gamma and grayscale are restored by their own services in these cases.)
    private void OnProcessEnding(Exception? crashException = null)
    {
        if (Volatile.Read(ref _isDisposed) != 0)
            return;

        if (crashException is not null)
        {
            TryRun(() => _settingsService.FlushPendingToFileOnCrash(crashException));
        }
        else
        {
            TryRun(() =>
                _settingsService.FlushPendingSaves(
                    includeUserRegistry: true,
                    includeElevatedRegistry: false,
                    resyncOnRegistryFailure: false
                )
            );
        }

        // Otherwise the tray icon lingers until the mouse moves over it
        TryRun(() => _notifyIcon?.Dispose());

        // Immediately release the desktop host window on abrupt exit so the user's wallpaper returns
        TryRun(() => _services.GetService<WallpaperService>()?.Dispose());
    }

    public void Dispose()
    {
        // May be called from several places at once (e.g. the exit handler and a crash)
        if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
            return;

        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        Dispatcher.UIThread.UnhandledException -= OnDispatcherUnhandledException;

        // Each step on its own, so that one failing doesn't skip the others
        // (in particular, disposing the services is what restores gamma)
        TryRun(() => _trayMenu?.Close());
        TryRun(() => _notifyIconSubscription?.Dispose());
        TryRun(() => _hueSubscription?.Dispose());
        TryRun(() => _themeSubscription?.Dispose());
        TryRun(() => _skyBackdropSubscription?.Dispose());
        TryRun(() => _sunThemeTimer?.Stop());
        TryRun(() => _sessionEndingSubscription?.Dispose());
        TryRun(() =>
            _settingsService.FlushPendingSaves(
                includeUserRegistry: true,
                includeElevatedRegistry: false,
                resyncOnRegistryFailure: false
            )
        );
        TryRun(() => _notifyIcon?.Dispose());
        TryRun(_services.Dispose);
    }

    private void OnProcessExit(object? sender, EventArgs args) => OnProcessEnding();

    private void OnUnhandledException(object? sender, UnhandledExceptionEventArgs args) =>
        OnProcessEnding(args.ExceptionObject as Exception);

    // On the UI thread, so pending changes can be saved and unsafe settings reverted before exit
    private void OnDispatcherUnhandledException(
        object? sender,
        DispatcherUnhandledExceptionEventArgs args
    ) => TryRun(() => _settingsService.FlushPendingToFileOnCrash(args.Exception));
}

public partial class App
{
    public static void Shutdown(int exitCode = 0)
    {
        if (Current?.ApplicationLifetime?.TryShutdown(exitCode) != true)
            Environment.Exit(exitCode);
    }
}
