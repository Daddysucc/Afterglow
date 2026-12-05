using System;
using System.Globalization;
using System.Threading.Tasks;
using Afterglow.Core;
using Afterglow.Localization;
using Afterglow.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PowerKit.Extensions;

namespace Afterglow.ViewModels.Components.Settings;

public partial class ScheduleSettingsTabViewModel : SettingsTabViewModelBase
{
    private readonly IDisposable _eventSubscription;
    private GeoLocation? _lastLocation;
    private bool _isDisposed;

    public ScheduleSettingsTabViewModel(
        SettingsService settingsService,
        LocalizationManager localizationManager,
        // (left out in tests that don't need them)
        DashboardViewModel? dashboard = null,
        LocationService? locationService = null
    )
        : base(settingsService, localizationManager, 1)
    {
        _dashboard = dashboard;
        _locationService = locationService;
        _locationSubscription = locationService?.WatchProperties(
            [o => o.IsDetecting, o => o.HasFailed],
            () =>
            {
                OnPropertyChanged(nameof(IsDetecting));
                IsLocationError = locationService.HasFailed;
            }
        );
        _lastLocation = settingsService.Location;
        _lastLocationName = settingsService.LocationName;
        LocationQuery = LocationDisplayText;

        // The box shows the location (by name, if it has one) whenever it changes, but isn't
        // reset while the settings are saved, which announces every setting at once
        _eventSubscription = settingsService.WatchProperties(
            [o => o.Location, o => o.LocationName],
            () =>
            {
                if (
                    settingsService.Location == _lastLocation
                    && settingsService.LocationName == _lastLocationName
                )
                    return;

                _lastLocation = settingsService.Location;
                _lastLocationName = settingsService.LocationName;
                LocationQuery = LocationDisplayText;
            }
        );
    }

    public override string DisplayName => LocalizationManager.ScheduleTabName;

    protected override void ResetTabSettings(SettingsService defaults)
    {
        SettingsService.IsManualSunriseSunsetEnabled = defaults.IsManualSunriseSunsetEnabled;
        SettingsService.Location = defaults.Location;
        SettingsService.LocationName = defaults.LocationName;
        SettingsService.IsLocationFollowed = defaults.IsLocationFollowed;
        SettingsService.ManualSunrise = defaults.ManualSunrise;
        SettingsService.ManualSunset = defaults.ManualSunset;
        IsLocationError = false;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDetecting))]
    [NotifyCanExecuteChangedFor(nameof(ResolveLocationCommand))]
    public partial bool IsBusy { get; set; }

    // Times currently in effect: either the manual ones or the ones calculated from the location
    private SolarTimes EffectiveSolarTimes =>
        SettingsService is { IsManualSunriseSunsetEnabled: false, Location: { } location }
            ? SolarTimes.Calculate(location, DateTimeOffset.Now)
            : new SolarTimes(SettingsService.ManualSunrise, SettingsService.ManualSunset);

    // (a dash on a day the sun doesn't rise or set, near the poles)
    public string SunriseSummaryText =>
        EffectiveSolarTimes is { Kind: SolarDayKind.Normal } times
            ? times.Sunrise.ToString("t", CultureInfo.CurrentCulture)
            : "—";

    public string SunsetSummaryText =>
        EffectiveSolarTimes is { Kind: SolarDayKind.Normal } times
            ? times.Sunset.ToString("t", CultureInfo.CurrentCulture)
            : "—";

    // A note for a day the sun doesn't rise or set (null on any other day)
    private string? PolarDayNote =>
        EffectiveSolarTimes.Kind switch
        {
            SolarDayKind.MidnightSun => LocalizationManager.NotTodaySunDoesntSetText,
            SolarDayKind.PolarNight => LocalizationManager.NotTodaySunDoesntRiseText,
            _ => null,
        };

    private readonly DashboardViewModel? _dashboard;

    // Bedtime (when night starts), the same as on the Cycle & colors page
    public TimeOnly NightStartTime
    {
        get => SettingsService.NightStartTime;
        set => SettingsService.NightStartTime = value;
    }

    public bool IsEveningConfigurationEnabled => SettingsService.IsEveningConfigurationEnabled;

    // Under bedtime: night begins then, or at sunset without an evening, or why it's left out today
    public string BedtimeNoteText =>
        !SettingsService.IsEveningConfigurationEnabled ? LocalizationManager.BedtimeEveningOffNote
        : PolarDayNote is { } polarNote ? polarNote
        : _dashboard is { Schedule.IsEveningIncluded: false } dashboard
            ? EveningSkipNote.Format(
                LocalizationManager,
                SettingsService.NightStartTime,
                dashboard.Schedule
            )
        : LocalizationManager.BedtimeNote;

    public bool IsEveningSkipped =>
        SettingsService.IsEveningConfigurationEnabled
        && (PolarDayNote is not null || _dashboard is { Schedule.IsEveningIncluded: false });

    // Where sunrise and sunset come from (or that they're set by hand)
    public string SolarTimesSourceText =>
        SettingsService.IsManualSunriseSunsetEnabled ? LocalizationManager.SetByYouNote
        : PolarDayNote is { } polarNote ? polarNote
        : LocalizationManager.FromYourLocationNote;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void UseLocationBasedTimes() => SettingsService.IsManualSunriseSunsetEnabled = false;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void UseManualTimes() => SettingsService.IsManualSunriseSunsetEnabled = true;

    public string NightStartSummaryText =>
        SettingsService.IsEveningConfigurationEnabled
            ? SettingsService.NightStartTime.ToString("t", CultureInfo.CurrentCulture)
            : LocalizationManager.OffLabel;

    private string? _lastLocationName;

    private readonly LocationService? _locationService;
    private readonly IDisposable? _locationSubscription;

    // Whether the location follows wherever this PC is (the Detect button is lit up meanwhile)
    public bool IsLocationFollowed => SettingsService.IsLocationFollowed;

    // Whether the location is being found from the internet connection right now
    public bool IsDetecting => _locationService?.IsDetecting ?? IsBusy;

    // What the location is called, if it was found by name or detected
    private string? LocationName => Location is null ? null : SettingsService.LocationName;

    // The location as the box shows it: its name, or its coordinates
    private string? LocationDisplayText => LocationName ?? Location?.ToString();

    // e.g. "Using Seattle (47.6062, -122.3321)", or "Using 47.6062, -122.3321"
    public string LocationStatusText =>
        Location is { } location
            ? LocationName is { } name
                ? string.Format(
                    LocalizationManager.LocationInUseNamedText,
                    name,
                    location.Latitude.ToString("0.####", CultureInfo.CurrentCulture),
                    location.Longitude.ToString("0.####", CultureInfo.CurrentCulture)
                )
                : string.Format(
                    LocalizationManager.LocationInUseText,
                    location.Latitude.ToString("0.####", CultureInfo.CurrentCulture),
                    location.Longitude.ToString("0.####", CultureInfo.CurrentCulture)
                )
            : LocalizationManager.LocationNotSetText;

    // The location and what it's called change together, so that a name never stays with other
    // coordinates
    private void SetLocation(GeoLocation location, string? name)
    {
        SettingsService.LocationName = name;
        SettingsService.Location = location;
        LocationQuery = LocationDisplayText;
    }

    public bool IsManualSunriseSunsetEnabled
    {
        get => SettingsService.IsManualSunriseSunsetEnabled;
        set => SettingsService.IsManualSunriseSunsetEnabled = value;
    }

    public TimeOnly ManualSunrise
    {
        get => SettingsService.ManualSunrise;
        set => SettingsService.ManualSunrise = value;
    }

    public TimeOnly ManualSunset
    {
        get => SettingsService.ManualSunset;
        set => SettingsService.ManualSunset = value;
    }

    [ObservableProperty]
    public partial bool IsLocationError { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResolveLocationCommand))]
    public partial string? LocationQuery { get; set; }

    public GeoLocation? Location
    {
        get => SettingsService.Location;
        set => SettingsService.Location = value;
    }

    // Detect turns following the location on (finding it right away) and off (keeping the
    // location it found)
    [RelayCommand]
    private async Task ToggleLocationFollowingAsync()
    {
        if (SettingsService.IsLocationFollowed)
        {
            SettingsService.IsLocationFollowed = false;
            return;
        }

        IsLocationError = false;

        if (_locationService is not null)
        {
            // (which finds the location right away)
            SettingsService.IsLocationFollowed = true;
            return;
        }

        // (without the service, e.g. in tests: found once)
        IsBusy = true;
        try
        {
            var (resolved, name) = await GeoLocation.GetCurrentWithNameAsync();
            if (!_isDisposed)
                SetLocation(resolved, name);
        }
        catch
        {
            if (!_isDisposed)
                IsLocationError = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanResolveLocation() =>
        !IsBusy
        && !string.IsNullOrWhiteSpace(LocationQuery)
        && LocationQuery != LocationDisplayText;

    [RelayCommand(CanExecute = nameof(CanResolveLocation))]
    private async Task ResolveLocationAsync()
    {
        if (
            IsBusy
            || string.IsNullOrWhiteSpace(LocationQuery)
            || LocationQuery == LocationDisplayText
        )
            return;

        IsBusy = true;
        IsLocationError = false;

        try
        {
            // (coordinates typed in have no name; a place searched for has the one it's found by)
            (GeoLocation Location, string? Name) result = GeoLocation.TryParse(LocationQuery)
                is { } typed
                ? (typed, null)
                : await GeoLocation.SearchWithNameAsync(
                    LocationQuery,
                    LocalizationManager.GetLanguageTag()
                );
            if (!_isDisposed)
            {
                // (a place chosen by hand stays, rather than being replaced by the next detection)
                SettingsService.IsLocationFollowed = false;
                SetLocation(result.Location, result.Name);
            }
        }
        catch
        {
            if (!_isDisposed)
                IsLocationError = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _isDisposed = true;
            _eventSubscription.Dispose();
            _locationSubscription?.Dispose();
        }

        base.Dispose(disposing);
    }
}
