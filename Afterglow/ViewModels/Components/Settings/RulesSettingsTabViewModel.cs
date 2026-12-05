using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Afterglow.Core;
using Afterglow.Localization;
using Afterglow.Models;
using Afterglow.Services;
using Afterglow.Utils;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PowerKit;
using PowerKit.Extensions;

namespace Afterglow.ViewModels.Components.Settings;

/// <summary>
/// A game in the recent detections, as listed in the settings.
/// </summary>
/// <param name="Name">e.g. "Hades II" (or "Hades2" while the window has no title).</param>
/// <param name="Details">e.g. "Hades2.exe · Steam folder".</param>
/// <param name="Path">The executable's path, or a note that the game hides it.</param>
public sealed record RecentGameItem(
    GameDetection Detection,
    string Name,
    string Details,
    string Path
);

/// <summary>
/// An application said not to be a game, by its full path (or its file name, if it hid its path).
/// </summary>
/// <param name="Name">e.g. "Hades2.exe".</param>
public sealed record NonGameItem(string Key, string Name);

public partial class RulesSettingsTabViewModel : SettingsTabViewModelBase
{
    private readonly ExternalApplicationService _externalApplicationService;
    private readonly GameDetectionService _gameDetectionService;
    private readonly IDisposable _eventSubscription;

    public RulesSettingsTabViewModel(
        SettingsService settingsService,
        LocalizationManager localizationManager,
        ExternalApplicationService externalApplicationService,
        GameDetectionService gameDetectionService
    )
        : base(settingsService, localizationManager, 2)
    {
        _externalApplicationService = externalApplicationService;
        _gameDetectionService = gameDetectionService;
        _gameDetectionService.Recent.Changed += Recent_OnChanged;

        _eventSubscription = Disposable.Merge(
            this.WatchProperty(
                o => o.IsApplicationWhitelistEnabled,
                _ => OnApplicationWhitelistOptionChanged()
            ),
            this.WatchProperty(
                o => o.IsWhitelistedApplicationPauseEnabled,
                _ => OnApplicationWhitelistOptionChanged()
            )
        );
    }

    private void OnApplicationWhitelistOptionChanged()
    {
        RefreshApplicationsCommand.NotifyCanExecuteChanged();
        if (CanRefreshApplications() && Applications is null)
            RefreshApplications();
    }

    public override string DisplayName => LocalizationManager.RulesTabName;

    protected override void ResetTabSettings(SettingsService defaults)
    {
        SettingsService.IsApplicationWhitelistEnabled = defaults.IsApplicationWhitelistEnabled;
        SettingsService.IsPauseWhenFullScreenEnabled = defaults.IsPauseWhenFullScreenEnabled;
        SettingsService.IsPauseWhenScreenLockedEnabled = defaults.IsPauseWhenScreenLockedEnabled;
        SettingsService.IsPerMonitorFullscreenPauseEnabled =
            defaults.IsPerMonitorFullscreenPauseEnabled;
        SettingsService.IsPerMonitorWhitelistPauseEnabled =
            defaults.IsPerMonitorWhitelistPauseEnabled;
        SettingsService.IsStreamingAutoPauseEnabled = defaults.IsStreamingAutoPauseEnabled;
        SettingsService.IsWhitelistedApplicationPauseEnabled =
            defaults.IsWhitelistedApplicationPauseEnabled;
        SettingsService.IsWhitelistedWindowTitlePauseEnabled =
            defaults.IsWhitelistedWindowTitlePauseEnabled;
        SettingsService.StreamingPorts = defaults.StreamingPorts;
        SettingsService.WhitelistedApplications = defaults.WhitelistedApplications;
        SettingsService.WhitelistedWindowTitles = defaults.WhitelistedWindowTitles;
        SettingsService.IsPauseWhenGamingEnabled = defaults.IsPauseWhenGamingEnabled;
        SettingsService.IsPerMonitorGamePauseEnabled = defaults.IsPerMonitorGamePauseEnabled;
        SettingsService.NonGameApplications = defaults.NonGameApplications;
    }

    // ---- Smart auto-pause ----

    public bool IsPauseWhenFullScreenEnabled
    {
        get => SettingsService.IsPauseWhenFullScreenEnabled;
        set => SettingsService.IsPauseWhenFullScreenEnabled = value;
    }

    public bool IsPerMonitorFullscreenPauseEnabled
    {
        get => SettingsService.IsPerMonitorFullscreenPauseEnabled;
        set => SettingsService.IsPerMonitorFullscreenPauseEnabled = value;
    }

    // ---- Games ----

    public bool IsPauseWhenGamingEnabled
    {
        get => SettingsService.IsPauseWhenGamingEnabled;
        set => SettingsService.IsPauseWhenGamingEnabled = value;
    }

    public bool IsPerMonitorGamePauseEnabled
    {
        get => SettingsService.IsPerMonitorGamePauseEnabled;
        set => SettingsService.IsPerMonitorGamePauseEnabled = value;
    }

    // The games detected most recently, newest first
    public IReadOnlyList<RecentGameItem> RecentGames =>
        _gameDetectionService
            .Recent.Items.Select(d =>
            {
                var reason = GameDetectionText.GetReason(d, LocalizationManager);
                return new RecentGameItem(
                    d,
                    GameDetectionText.GetName(d),
                    string.IsNullOrEmpty(reason) ? d.ExeFileName : d.ExeFileName + " · " + reason,
                    GameDetectionText.GetPath(d, LocalizationManager)
                );
            })
            .ToArray();

    public bool HasRecentGames => _gameDetectionService.Recent.Items.Count > 0;

    // What was said not to be a game (full paths, or file names for games that hide their path)
    public IReadOnlyList<NonGameItem> NonGames =>
        (SettingsService.NonGameApplications ?? [])
            .Select(k => new NonGameItem(k, GamePaths.GetFileName(k) ?? k))
            .ToArray();

    public bool HasNonGames => SettingsService.NonGameApplications is { Count: > 0 };

    // The history changes as games are detected (on the UI thread, where pauses are checked),
    // or are said not to be games
    private void Recent_OnChanged(object? sender, EventArgs args)
    {
        if (Dispatcher.UIThread.CheckAccess())
            OnRecentGamesChanged();
        else
            Dispatcher.UIThread.Post(OnRecentGamesChanged);
    }

    private void OnRecentGamesChanged()
    {
        OnPropertyChanged(nameof(RecentGames));
        OnPropertyChanged(nameof(HasRecentGames));
    }

    [RelayCommand]
    private void MarkAsNotAGame(RecentGameItem item) =>
        _gameDetectionService.MarkAsNotAGame(item.Detection);

    [RelayCommand]
    private void UnmarkAsNotAGame(string key) => _gameDetectionService.UnmarkAsNotAGame(key);

    public bool IsStreamingAutoPauseEnabled
    {
        get => SettingsService.IsStreamingAutoPauseEnabled;
        set => SettingsService.IsStreamingAutoPauseEnabled = value;
    }

    private string? _rejectedStreamingPorts;

    // Comma-separated local TCP ports, stored in the canonical form (invalid entries are dropped)
    public string StreamingPorts
    {
        get => _rejectedStreamingPorts ?? SettingsService.StreamingPorts;
        set
        {
            SettingsService.StreamingPorts = StreamingPortList.Normalize(value);

            if (string.Equals(SettingsService.StreamingPorts, value, StringComparison.Ordinal))
                return;

            // The input was normalized. If the stored value didn't change as a result, bindings
            // wouldn't refresh and the input would keep showing what was typed. So briefly report
            // the typed value and then the actual one, which makes the input show the normalized value.
            _rejectedStreamingPorts = value;
            OnPropertyChanged();

            Dispatcher.UIThread.Post(() =>
            {
                _rejectedStreamingPorts = null;
                OnPropertyChanged(nameof(StreamingPorts));
            });
        }
    }

    // The ports, one chip each
    public IReadOnlyList<string> StreamingPortItems =>
        StreamingPortList
            .Parse(SettingsService.StreamingPorts)
            .Select(p => p.ToString(CultureInfo.InvariantCulture))
            .ToArray();

    // What's typed to add (one or more ports, separated by commas)
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddStreamingPortsCommand))]
    public partial string? NewStreamingPorts { get; set; }

    // (an error is about what was added: changing the text puts it away)
    partial void OnNewStreamingPortsChanged(string? value) => StreamingPortsError = null;

    // e.g. "Not a port: abc (1 to 65535)", for what couldn't be added
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStreamingPortsError))]
    public partial string? StreamingPortsError { get; set; }

    public bool HasStreamingPortsError => !string.IsNullOrEmpty(StreamingPortsError);

    private bool CanAddStreamingPorts() => !string.IsNullOrWhiteSpace(NewStreamingPorts);

    [RelayCommand(CanExecute = nameof(CanAddStreamingPorts))]
    private void AddStreamingPorts()
    {
        var entries = (NewStreamingPorts ?? "").Split(
            [',', ';', ' ', '\t'],
            StringSplitOptions.RemoveEmptyEntries
        );

        var invalid = entries.Where(e => StreamingPortList.Parse(e).Count == 0).ToArray();

        SettingsService.StreamingPorts = StreamingPortList.Normalize(
            SettingsService.StreamingPorts + ", " + string.Join(", ", entries)
        );

        // (what couldn't be added stays in the box, to be fixed, with the error set after it)
        NewStreamingPorts = invalid.Length > 0 ? string.Join(", ", invalid) : null;
        StreamingPortsError =
            invalid.Length > 0
                ? string.Format(
                    CultureInfo.CurrentCulture,
                    LocalizationManager.StreamingPortInvalidText,
                    string.Join(", ", invalid)
                )
                : null;
    }

    [RelayCommand]
    private void RemoveStreamingPort(string port) =>
        SettingsService.StreamingPorts = StreamingPortList.Format(
            StreamingPortList
                .Parse(SettingsService.StreamingPorts)
                .Where(p => p.ToString(CultureInfo.InvariantCulture) != port)
        );

    public bool IsPauseWhenScreenLockedEnabled
    {
        get => SettingsService.IsPauseWhenScreenLockedEnabled;
        set => SettingsService.IsPauseWhenScreenLockedEnabled = value;
    }

    // ---- Application whitelist ----

    public bool IsApplicationWhitelistEnabled
    {
        get => SettingsService.IsApplicationWhitelistEnabled;
        set => SettingsService.IsApplicationWhitelistEnabled = value;
    }

    [ObservableProperty]
    public partial IReadOnlyList<ExternalApplication>? Applications { get; set; }

    public IReadOnlyList<ExternalApplication>? WhitelistedApplications
    {
        get => SettingsService.WhitelistedApplications;
        set => SettingsService.WhitelistedApplications = value;
    }

    public bool IsWhitelistedApplicationPauseEnabled
    {
        get => SettingsService.IsWhitelistedApplicationPauseEnabled;
        set => SettingsService.IsWhitelistedApplicationPauseEnabled = value;
    }

    public bool IsWhitelistedWindowTitlePauseEnabled
    {
        get => SettingsService.IsWhitelistedWindowTitlePauseEnabled;
        set => SettingsService.IsWhitelistedWindowTitlePauseEnabled = value;
    }

    public bool IsPerMonitorWhitelistPauseEnabled
    {
        get => SettingsService.IsPerMonitorWhitelistPauseEnabled;
        set => SettingsService.IsPerMonitorWhitelistPauseEnabled = value;
    }

    public IReadOnlyList<string> WhitelistedWindowTitles =>
        SettingsService.WhitelistedWindowTitles ?? [];

    // Keyword being typed, before it's added to the list
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddWindowTitleCommand))]
    public partial string? NewWindowTitle { get; set; }

    private bool CanAddWindowTitle() => !string.IsNullOrWhiteSpace(NewWindowTitle);

    [RelayCommand(CanExecute = nameof(CanAddWindowTitle))]
    private void AddWindowTitle()
    {
        SettingsService.WhitelistedWindowTitles = WindowTitleKeywords.Normalize([
            .. WhitelistedWindowTitles,
            NewWindowTitle,
        ]);

        NewWindowTitle = "";
    }

    [RelayCommand]
    private void RemoveWindowTitle(string keyword) =>
        SettingsService.WhitelistedWindowTitles = [
            .. WhitelistedWindowTitles.Where(k =>
                !string.Equals(k, keyword, StringComparison.OrdinalIgnoreCase)
            ),
        ];

    private bool CanRefreshApplications() =>
        IsApplicationWhitelistEnabled && IsWhitelistedApplicationPauseEnabled;

    [RelayCommand(CanExecute = nameof(CanRefreshApplications))]
    private void RefreshApplications()
    {
        var applications = new HashSet<ExternalApplication>();

        // Add previously whitelisted applications
        // (this has to be done first to preserve references in selected applications)
        foreach (var application in WhitelistedApplications ?? [])
            applications.Add(application);

        // Add all running applications
        foreach (var application in _externalApplicationService.GetAllRunningApplications())
            applications.Add(application);

        Applications = applications.ToArray();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _eventSubscription.Dispose();
            _gameDetectionService.Recent.Changed -= Recent_OnChanged;
        }

        base.Dispose(disposing);
    }
}
