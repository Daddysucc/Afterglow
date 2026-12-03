using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Afterglow.Core;
using Afterglow.Core.Utils;
using Afterglow.PlatformInterop;
using Avalonia.Threading;
using PowerKit.Extensions;
using PowerKit.Json.Extensions;

namespace Afterglow.Services;

/// <summary>
/// Keeps a hyperlocal forecast and observation state for the dynamic wallpaper's sky while
/// dynamic wallpaper is turned on and a valid location is configured: Open-Meteo 15-min
/// and instantaneous irradiance, air quality, 110 km cardinal horizon cloud ring, Open-Meteo DEM
/// topographic ridge profile, NOAA geomagnetic Kp index, and live NOAA METAR observations.
/// </summary>
public class WeatherService : IDisposable
{
    private const string NoaaKpUrl =
        "https://services.swpc.noaa.gov/products/noaa-planetary-k-index.json";

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan UnsettledRefreshInterval = TimeSpan.FromMinutes(30);

    private TimeSpan GetRefreshInterval() =>
        _forecast?.IsUnsettled(DateTimeOffset.Now) == true
            ? UnsettledRefreshInterval
            : RefreshInterval;

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan MinRetryInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan FadeTime = TimeSpan.FromHours(6);
    private static readonly TimeSpan WaitTime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan FreshTime = TimeSpan.FromMinutes(15);

    private readonly SettingsService _settingsService;
    private readonly IDisposable _settingsSubscription;
    private readonly string _filePath;
    private readonly string _horizonProfilePath;
    private IDisposable? _sessionSubscription;

    private DispatcherTimer? _timer;
    private bool _isStarted;
    private bool _isFetching;
    private int _failureCount;
    private DateTimeOffset _nextFetch = DateTimeOffset.MinValue;
    private DateTimeOffset _lastFetch = DateTimeOffset.MinValue;
    private DateTimeOffset? _waitUntil;

    private WeatherForecast? _forecast;
    private HorizonProfile? _horizonProfile;
    private MetarObservation? _latestMetar;
    private double _geomagneticKp;
    private string? _forecastUrl;
    private double _altitude;

    private DateTimeOffset _fetchedAt = DateTimeOffset.MinValue;
    private bool _isShowRequested;
    private bool _isEvaluated;
    private bool _isNetworkListened;

    public event EventHandler? ShowRequested;
    public event EventHandler? Updated;

    public WeatherService(SettingsService settingsService)
    {
        _settingsService = settingsService;
        var baseDir =
            Path.GetDirectoryName(StartOptions.Current.SettingsPath) ?? AppContext.BaseDirectory;
        _filePath = Path.Combine(baseDir, "Weather forecast.json");
        _horizonProfilePath = Path.Combine(baseDir, "Horizon profile.json");

        _settingsSubscription = settingsService.WatchProperties(
            [o => o.IsDynamicWallpaperEnabled, o => o.Location],
            Evaluate
        );
    }

    private string? Url =>
        _isStarted
        && _settingsService
            is { IsDynamicWallpaperEnabled: true, Location: { IsValid: true } location }
            ? WeatherForecast.GetUrl(location)
            : null;

    private IReadOnlyList<string> WeatherUrls =>
        _settingsService.Location is { IsValid: true } location
            ? WeatherForecast.GetWeatherUrls(location)
            : [];

    private IReadOnlyList<string> AirQualityUrls =>
        _settingsService.Location is { IsValid: true } location
            ? WeatherForecast.GetAirQualityUrls(location)
            : [];

    public bool IsWaiting =>
        Url is not null && _waitUntil is { } until && DateTimeOffset.Now < until;

    public SkyConditions? GetAt(DateTimeOffset instant) => GetAt(instant, null);

    /// <summary>
    /// Gets the hyperlocal weather, horizon cloud ring, topographic ridge angle, geomagnetic Kp,
    /// and live METAR observation (near the current time) for the given instant and sun azimuth.
    /// </summary>
    public SkyConditions? GetAt(DateTimeOffset instant, double? sunAzimuthDeg)
    {
        if (Url is null)
            return null;

        var ridgeDeg =
            sunAzimuthDeg is { } az && _horizonProfile is { } profile
                ? profile.GetRidgeAngleAt(az)
                : 0.0;

        if (_forecast?.GetAt(instant, FadeTime) is { } conditions)
        {
            var resolved = conditions with
            {
                Altitude = _altitude,
                HorizonSunClearness = sunAzimuthDeg is { } ringAz
                    ? _forecast.GetHorizonClearnessAt(instant, ringAz)
                        ?? conditions.HorizonSunClearness
                    : conditions.HorizonSunClearness,
                HorizonRidgeAngleDeg = ridgeDeg,
                GeomagneticKp = _geomagneticKp,
            };

            if (
                _latestMetar is { } metar
                && Math.Abs((instant - DateTimeOffset.Now).TotalMinutes) <= 45.0
            )
            {
                resolved = metar.BlendInto(resolved, instant.ToUniversalTime());
            }

            return resolved;
        }

        if (_altitude > 0 || ridgeDeg > 0 || _geomagneticKp > 0)
        {
            return SkyConditions.Clear with
            {
                Altitude = _altitude,
                HorizonRidgeAngleDeg = ridgeDeg,
                GeomagneticKp = _geomagneticKp,
            };
        }

        return null;
    }

    public (SkyConditions Conditions, double? Temperature)? GetForecastAt(DateTimeOffset instant) =>
        Url is not null && _forecast?.GetAt(instant) is { } conditions
            ? (conditions, _forecast.GetTemperatureAt(instant))
            : null;

    public void Start()
    {
        _isStarted = true;

        _sessionSubscription = PowerKit.Disposable.Merge(
            SessionEvents.RegisterLock(isLocked =>
            {
                if (!isLocked)
                    Dispatcher.UIThread.Post(Check);
            }),
            SessionEvents.RegisterSleep(isSuspending =>
            {
                if (!isSuspending)
                    Dispatcher.UIThread.Post(OnWokenUp);
            })
        );
        TryLoad();
        Evaluate();
    }

    private void OnWokenUp()
    {
        if (Url is not null && DateTimeOffset.Now - _fetchedAt >= FreshTime)
        {
            _nextFetch = DateTimeOffset.MinValue;
            _waitUntil = DateTimeOffset.Now + WaitTime;
        }

        Check();
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs args)
    {
        if (!args.IsAvailable)
            return;

        Dispatcher.UIThread.Post(() =>
        {
            if (
                Url is null
                || (_failureCount == 0 && _forecast is not null && !IsWaiting)
                || (!IsWaiting && DateTimeOffset.Now - _lastFetch < MinRetryInterval)
            )
                return;

            _nextFetch = DateTimeOffset.MinValue;
            Check();
        });
    }

    private void Evaluate()
    {
        if (!_isStarted)
            return;

        var url = Url;
        if (url != _forecastUrl)
        {
            if (_isEvaluated)
                _isShowRequested = true;

            _forecast = null;
            _latestMetar = null;
            _altitude = 0;
            _forecastUrl = null;
            _nextFetch = DateTimeOffset.MinValue;
            _failureCount = 0;
            _waitUntil = url is not null ? DateTimeOffset.Now + WaitTime : null;

            if (url is not null)
                TryLoad();

            if (
                _settingsService.Location is not { IsValid: true } loc
                || _horizonProfile?.IsNear(loc) != true
            )
            {
                _horizonProfile = null;
                TryDelete(_horizonProfilePath);
            }
        }

        _isEvaluated = true;

        SetNetworkListened(url is not null);

        if (url is null)
        {
            _timer?.Stop();
            _timer = null;

            if (_isShowRequested)
            {
                _isShowRequested = false;
                ShowRequested?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        Check();
    }

    private void SetNetworkListened(bool isListened)
    {
        if (isListened == _isNetworkListened)
            return;

        if (isListened)
            NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        else
            NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;

        _isNetworkListened = isListened;
    }

    private void Check()
    {
        if (Url is not { } url || _isFetching)
            return;

        var now = DateTimeOffset.Now;
        if (now < _nextFetch)
        {
            Schedule(_nextFetch - now);
            return;
        }

        if (InputDesktop.IsLocked())
        {
            Schedule(RefreshInterval);
            return;
        }

        if (!NetworkInterface.GetIsNetworkAvailable())
        {
            var wasWaiting = IsWaiting;
            if (_forecast?.GetAt(DateTimeOffset.Now) is not null)
            {
                _waitUntil = null;
                _isShowRequested = false;
                if (wasWaiting)
                    Updated?.Invoke(this, EventArgs.Empty);
            }

            Schedule(RetryInterval);
            return;
        }

        _ = FetchAsync(url);
    }

    private void Schedule(TimeSpan delay)
    {
        if (_timer is null)
        {
            _timer = new DispatcherTimer(DispatcherPriority.Background);
            _timer.Tick += (_, _) =>
            {
                _timer?.Stop();
                Check();
            };
        }

        _timer.Stop();
        _timer.Interval = delay > TimeSpan.Zero ? delay : TimeSpan.FromSeconds(1);
        _timer.Start();
    }

    private static async Task<(JsonElement? Json, bool IsRejected)> TryGetJsonAsync(string? url)
    {
        if (url is null)
            return (null, false);

        try
        {
            using var cancellation = new CancellationTokenSource(RequestTimeout);
            var json = await Http.Client.GetJsonAsync(url, cancellation.Token);

            if (json.ValueKind == JsonValueKind.Object && json.TryGetProperty("error", out _))
                return (null, true);

            return json.ValueKind is JsonValueKind.Object or JsonValueKind.Array
                ? (json, false)
                : (null, false);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            Debug.WriteLine($"Weather: {ex}");
            return (null, true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Weather: {ex}");
            return (null, false);
        }
    }

    private static async Task<JsonElement?> TryGetJsonFromLadderAsync(IReadOnlyList<string> urls)
    {
        for (var i = 0; i < urls.Count; i++)
        {
            var (json, isRejected) = await TryGetJsonAsync(urls[i]);
            if (json is not null)
                return json;

            if (!isRejected)
                break;
        }

        return null;
    }

    private static async Task<double?> TryFetchNoaaKpAsync()
    {
        var (json, _) = await TryGetJsonAsync(NoaaKpUrl);
        if (json is not { ValueKind: JsonValueKind.Array } arr || arr.GetArrayLength() < 2)
            return null;

        var lastRow = arr[arr.GetArrayLength() - 1];
        if (lastRow.ValueKind != JsonValueKind.Array || lastRow.GetArrayLength() < 2)
            return null;

        var cell = lastRow[1];
        if (
            cell.ValueKind == JsonValueKind.Number
            && cell.TryGetDouble(out var num)
            && double.IsFinite(num)
        )
            return Math.Clamp(num, 0.0, 9.0);

        if (
            cell.ValueKind == JsonValueKind.String
            && double.TryParse(
                cell.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsed
            )
            && double.IsFinite(parsed)
        )
            return Math.Clamp(parsed, 0.0, 9.0);

        return null;
    }

    private async Task<HorizonProfile?> TryFetchHorizonProfileAsync(GeoLocation location)
    {
        if (_horizonProfile is { } existing && existing.IsNear(location))
            return existing;

        var (json, _) = await TryGetJsonAsync(HorizonProfile.BuildElevationUrl(location));
        if (json is not { } root)
            return null;

        var parsed = HorizonProfile.Parse(location, root);
        parsed?.TrySave(_horizonProfilePath);
        return parsed;
    }

    private static async Task<MetarObservation?> TryFetchMetarAsync(GeoLocation location)
    {
        var (json, _) = await TryGetJsonAsync(MetarObservation.BuildBboxUrl(location));
        return json is { } root
            ? MetarObservation.ParseNearest(location, DateTimeOffset.UtcNow, root)
            : null;
    }

    private async Task FetchAsync(string url)
    {
        _isFetching = true;
        _lastFetch = DateTimeOffset.Now;
        var isUpdated = false;

        try
        {
            var location = _settingsService.Location;
            var weatherTask = TryGetJsonFromLadderAsync(WeatherUrls);
            var airTask = TryGetJsonFromLadderAsync(AirQualityUrls);

            var weather = await weatherTask;
            var air = await airTask;

            var isWeatherKnown =
                weather is { ValueKind: JsonValueKind.Object } w
                && (w.TryGetProperty("minutely_15", out _) || w.TryGetProperty("hourly", out _));

            JsonElement? ringJson = null;
            double? kp = null;
            HorizonProfile? profile = null;
            MetarObservation? metar = null;

            // Only fan out to optional enrichment endpoints when primary weather succeeded
            if (isWeatherKnown)
            {
                var ringTask = location is { IsValid: true } locRing
                    ? TryGetJsonAsync(WeatherForecast.GetHorizonRingUrl(locRing))
                    : Task.FromResult<(JsonElement? Json, bool IsRejected)>((null, false));
                var kpTask =
                    location is { IsValid: true } locKp
                    && Math.Abs(Astronomy.ComputeGeomagneticLatitude(locKp)) >= 42.0
                        ? TryFetchNoaaKpAsync()
                        : Task.FromResult<double?>(null);
                var profileTask = location is { IsValid: true } locProf
                    ? TryFetchHorizonProfileAsync(locProf)
                    : Task.FromResult<HorizonProfile?>(null);
                var metarTask = location is { IsValid: true } locMetar
                    ? TryFetchMetarAsync(locMetar)
                    : Task.FromResult<MetarObservation?>(null);

                (ringJson, _) = await ringTask;
                kp = await kpTask;
                profile = await profileTask;
                metar = await metarTask;
            }

            var forecast = WeatherForecast.Parse(weather, air, ringJson);

            var isUsable =
                forecast.Slots.Count > 0
                && (isWeatherKnown || _forecast?.GetAt(DateTimeOffset.Now) is null);

            if (isUsable && Url == url)
            {
                _forecast = forecast;
                if (profile is not null)
                    _horizonProfile = profile;
                _latestMetar = metar;
                if (kp is { } kpVal)
                    _geomagneticKp = kpVal;
                if (forecast.Altitude > 0 || isWeatherKnown)
                    _altitude = forecast.Altitude;
                else if (profile is { ObserverElevationM: > 0 })
                    _altitude = SkyConditions.GetAltitude(profile.ObserverElevationM);

                _forecastUrl = url;
                _fetchedAt = DateTimeOffset.Now;
                isUpdated = true;
                Save(forecast, url);
            }

            _failureCount = isWeatherKnown ? 0 : _failureCount + 1;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Weather: {ex}");
            _failureCount++;
        }
        finally
        {
            _isFetching = false;
        }

        if (isUpdated || !IsWaiting)
        {
            var isShown = isUpdated && _isShowRequested && IsWaiting && Url == url;
            _waitUntil = null;
            _isShowRequested = false;

            if (isShown)
                ShowRequested?.Invoke(this, EventArgs.Empty);
            else if (isUpdated && Url == url)
                Updated?.Invoke(this, EventArgs.Empty);
        }

        _forecastUrl ??= Url == url ? url : null;
        _nextFetch =
            DateTimeOffset.Now
            + (
                _failureCount == 0
                    ? GetRefreshInterval()
                    : TimeSpan.FromTicks(
                        Math.Min(
                            RetryInterval.Ticks * (1L << Math.Min(_failureCount - 1, 4)),
                            RefreshInterval.Ticks
                        )
                    )
            );

        Evaluate();
    }

    private void TryLoad()
    {
        if (Url is not { } url)
            return;

        if (_settingsService.Location is { IsValid: true } loc)
        {
            var loadedProfile = HorizonProfile.TryLoad(_horizonProfilePath);
            if (loadedProfile is not null && loadedProfile.IsNear(loc))
                _horizonProfile = loadedProfile;
        }

        if (!File.Exists(_filePath))
            return;

        try
        {
            if (
                WeatherForecast.TryRead(File.ReadAllText(_filePath))
                    is not var (forecast, source, fetchedAt)
                || source != url
            )
                return;

            _forecast = forecast;
            _forecastUrl = url;
            _altitude = forecast.Altitude;
            _fetchedAt = fetchedAt;

            var isFresh = DateTimeOffset.Now - fetchedAt < FreshTime;
            _nextFetch = isFresh ? fetchedAt + GetRefreshInterval() : DateTimeOffset.MinValue;
            if (!isFresh)
                _waitUntil = DateTimeOffset.Now + WaitTime;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Weather: {ex}");
        }
    }

    private void Save(WeatherForecast forecast, string url)
    {
        var json = forecast.Write(url, DateTimeOffset.Now);
        var filePath = _filePath;

        _ = Task.Run(() =>
        {
            var tempFilePath = $"{filePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tempFilePath, json);
                File.Move(tempFilePath, filePath, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Weather: {ex}");
                TryDelete(tempFilePath);
            }
        });
    }

    private static void TryDelete(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Weather: {ex}");
        }
    }

    public void Dispose()
    {
        _isStarted = false;
        SetNetworkListened(false);
        _settingsSubscription.Dispose();
        _sessionSubscription?.Dispose();
        _timer?.Stop();
    }
}
