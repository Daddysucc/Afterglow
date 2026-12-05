using System;
using System.Threading.Tasks;
using Afterglow.Core;
using Afterglow.PlatformInterop;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PowerKit.Extensions;

namespace Afterglow.Services;

/// <summary>
/// Finds where this PC is from its internet connection: when asked to, and, while the location is
/// followed, at startup and whenever the PC wakes up (e.g. after travelling to another city).
/// </summary>
public partial class LocationService(SettingsService settingsService)
    : ObservableObject,
        IDisposable
{
    // A woken PC can take a moment to be back online, so a failed attempt is tried again a few
    // times, a little later each time
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(15),
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
    ];

    private IDisposable? _subscription;
    private bool _wasFollowed;
    private int _attempt;

    [ObservableProperty]
    public partial bool IsDetecting { get; private set; }

    // Whether the last attempt couldn't find the location
    [ObservableProperty]
    public partial bool HasFailed { get; private set; }

    public void Start()
    {
        _wasFollowed = settingsService.IsLocationFollowed;

        _subscription = PowerKit.Disposable.Merge(
            SessionEvents.RegisterUserPresentResume(() =>
                Dispatcher.UIThread.Post(() => FollowNow())
            ),
            // Turning following on finds the location right away (only an actual change: saving
            // the settings announces every setting at once, which isn't one)
            settingsService.WatchProperty(
                o => o.IsLocationFollowed,
                isFollowed =>
                {
                    var wasFollowed = _wasFollowed;
                    _wasFollowed = isFollowed;

                    if (isFollowed && !wasFollowed)
                        FollowNow();
                }
            )
        );

        FollowNow();
    }

    private void FollowNow()
    {
        if (!settingsService.IsLocationFollowed)
            return;

        _attempt = 0;
        _ = DetectAsync(isFollowing: true);
    }

    /// <summary>
    /// Finds where this PC is now and uses that location (with its name), returning whether it
    /// could be found.
    /// </summary>
    public async Task<bool> DetectAsync(bool isFollowing = false)
    {
        if (IsDetecting)
            return false;

        IsDetecting = true;
        try
        {
            var (location, name) = await GeoLocation.GetCurrentWithNameAsync();

            // (following may have been turned off, or another location chosen, meanwhile)
            if (isFollowing && !settingsService.IsLocationFollowed)
                return false;

            settingsService.LocationName = name;
            settingsService.Location = location;
            HasFailed = false;
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Location: {ex.Message}");
            HasFailed = true;

            if (isFollowing && _attempt < RetryDelays.Length)
            {
                var delay = RetryDelays[_attempt++];
                _ = Task.Delay(delay)
                    .ContinueWith(
                        _ =>
                            Dispatcher.UIThread.Post(() =>
                            {
                                if (settingsService.IsLocationFollowed)
                                    _ = DetectAsync(isFollowing: true);
                            }),
                        TaskScheduler.Default
                    );
            }

            return false;
        }
        finally
        {
            IsDetecting = false;
        }
    }

    public void Dispose() => _subscription?.Dispose();
}
