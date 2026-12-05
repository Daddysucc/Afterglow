using System;
using System.Runtime.InteropServices;
using Afterglow.Core;
using Afterglow.Services;
using Afterglow.Utils;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Afterglow.Views;

/// <summary>
/// Windows 11's Mica backdrop for the app's windows: a faint tint of the desktop behind the window,
/// which the window, its title bar and the settings sidebar are see-through onto (the "mica"
/// class), as native apps' are, while the cards on it stay solid.
/// </summary>
/// <remarks>
/// It's made here, with Windows' own Mica recipe and colors (see MicaRecipe), from what's on the
/// desktop: the sky while the sky wallpaper is drawn, and otherwise the wallpaper picture on the
/// display the window is on (Windows' own Mica isn't available to the app, as it draws its windows
/// without the compositor that Mica needs, which would keep waking the system up). Like Mica,
/// the window is a solid color while it's not the active one, while transparency effects are off,
/// and while energy saver is on.
/// </remarks>
internal static class MicaBackdrop
{
    /// <summary>
    /// Whether the sky wallpaper is drawn (set by App).
    /// </summary>
    public static Func<bool>? IsSkyDrawn { get; set; }

    /// <summary>
    /// The sky as the wallpaper draws it now, or <c>null</c> if it isn't known yet (e.g. while
    /// waiting for the weather) (set by App).
    /// </summary>
    public static Func<SkyGradient?>? SkySource { get; set; }

    private static event EventHandler? DesktopChanged;

    static MicaBackdrop() => WallpaperSampler.Changed += NotifyDesktopChanged;

    /// <summary>
    /// Tells the windows that what's on the desktop changed (e.g. the sky was turned on or off,
    /// or stepped to another time of day, or the wallpaper picture changed), rather than them
    /// waiting for their next refresh.
    /// </summary>
    public static void NotifyDesktopChanged() => DesktopChanged?.Invoke(null, EventArgs.Empty);

    public static void Apply(Window window) => _ = new Backdrop(window);

    private sealed class Backdrop
    {
        // The size the sky is drawn at for it (it's stretched over the display, which blurs it,
        // as Mica's wallpaper is)
        private const int SkyWidth = WallpaperSampler.Width;
        private const int SkyHeight = 90;

        // How often the backdrop is made again while the window is the active one (the sky
        // changes slowly, and the wallpaper picture rarely)
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);

        // (changes in a row, e.g. while stepping through the day, are drawn together)
        private static readonly TimeSpan DesktopChangedDelay = TimeSpan.FromMilliseconds(150);

        private readonly Window _window;
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _desktopChangedTimer;

        private bool _isOpen;

        // The sky last worked out, and when (worked out again once a minute, or when the desktop
        // is said to have changed)
        private SkyGradient? _sky;
        private DateTimeOffset _skyComputedAt = DateTimeOffset.MinValue;

        // What was last drawn (the sky, or a wallpaper sample's key), and for which theme (drawn
        // again only if either changed); and whether it's what the window shows now, and for
        // which display
        private object? _drawnKey;
        private bool _drawnIsLight;
        private WriteableBitmap? _backdrop;
        private bool _isBackdropShown;
        private PixelRect? _shownOnDisplay;

        public Backdrop(Window window)
        {
            _window = window;

            // (see-through onto the backdrop, or onto its solid color: the window's background
            // is always set here)
            window.Classes.Set("mica", true);

            _refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = RefreshInterval,
            };
            _refreshTimer.Tick += (_, _) =>
            {
                _sky = null;
                Refresh();
            };

            _desktopChangedTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = DesktopChangedDelay,
            };
            _desktopChangedTimer.Tick += (_, _) =>
            {
                _desktopChangedTimer.Stop();
                _sky = null;
                Refresh();
            };

            window.Opened += (_, _) =>
            {
                _isOpen = true;
                DesktopChanged += OnDesktopChanged;
                Refresh();
            };
            window.Closed += (_, _) =>
            {
                _isOpen = false;
                DesktopChanged -= OnDesktopChanged;
                _refreshTimer.Stop();
                _desktopChangedTimer.Stop();
            };
            window.ActualThemeVariantChanged += (_, _) => Refresh();
            window.PositionChanged += (_, _) => OnMoved();

            // (after the window has taken in that it's active or not)
            window.Activated += (_, _) => Dispatcher.UIThread.Post(Refresh);
            window.Deactivated += (_, _) => Dispatcher.UIThread.Post(Refresh);

            Refresh();
        }

        // (may be raised from any thread; the window is updated on the UI thread)
        private void OnDesktopChanged(object? sender, EventArgs args) =>
            Dispatcher.UIThread.Post(() =>
            {
                if (_isOpen)
                    _desktopChangedTimer.Start();
            });

        private bool IsLight => _window.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;

        private PixelRect? Display => _window.Screens.ScreenFromWindow(_window)?.Bounds;

        private void Refresh()
        {
            var isShown =
                _window.IsActive
                && PlatformInterop.AccentColor.AreTransparencyEffectsEnabled()
                && !PlatformInterop.SystemPower.IsEnergySaverOn();

            if (isShown && Draw())
            {
                _isBackdropShown = true;
                Place();
            }
            else
            {
                _isBackdropShown = false;
                _window.Background = new SolidColorBrush(
                    IsLight ? MicaRecipe.LightTint : MicaRecipe.DarkTint
                );
            }

            // (while it's shown, it's made again as the desktop changes; that's also when it's
            // tried again if it couldn't be made yet, e.g. while waiting for the weather or the
            // wallpaper picture)
            if (isShown)
                _refreshTimer.Start();
            else
                _refreshTimer.Stop();
        }

        // Draws the backdrop (if what it's made from, or the theme, changed), and returns
        // whether there's one
        private bool Draw()
        {
            object key;
            int width,
                height;
            Func<byte[]> getPixels;

            if (IsSkyDrawn?.Invoke() == true)
            {
                if (GetSky() is not { } sky)
                    return false;

                (key, width, height) = (sky, SkyWidth, SkyHeight);
                getPixels = () => WallpaperService.RenderGradientPixels(sky, SkyWidth, SkyHeight);
            }
            else
            {
                if (
                    Display is not { } display
                    || WallpaperSampler.TryGet(display) is not { } sample
                )
                    return false;

                (key, width, height) = (sample.Key, sample.Width, sample.Height);
                getPixels = () => (byte[])sample.Pixels.Clone();
            }

            var isLight = IsLight;
            if (_backdrop is null || !Equals(_drawnKey, key) || _drawnIsLight != isLight)
            {
                _backdrop = Render(getPixels(), width, height, isLight);
                _drawnKey = key;
                _drawnIsLight = isLight;
            }

            return true;
        }

        private SkyGradient? GetSky()
        {
            var now = DateTimeOffset.UtcNow;
            if (_sky is null || now - _skyComputedAt >= RefreshInterval || now < _skyComputedAt)
            {
                _sky = SkySource?.Invoke();
                _skyComputedAt = now;
            }

            return _sky;
        }

        // The desktop's colors given Mica's tint, as a picture
        private static WriteableBitmap Render(byte[] pixels, int width, int height, bool isLight)
        {
            var (tint, tintOpacity) = isLight
                ? (MicaRecipe.LightTint, MicaRecipe.LightTintOpacity)
                : (MicaRecipe.DarkTint, MicaRecipe.DarkTintOpacity);

            for (var i = 0; i < pixels.Length; i += 4)
            {
                var color = MicaRecipe.Apply(
                    Color.FromRgb(pixels[i], pixels[i + 1], pixels[i + 2]),
                    tint,
                    tintOpacity
                );
                pixels[i] = color.R;
                pixels[i + 1] = color.G;
                pixels[i + 2] = color.B;
                pixels[i + 3] = 255;
            }

            var bitmap = new WriteableBitmap(
                new PixelSize(width, height),
                new Vector(96, 96),
                PixelFormat.Rgba8888,
                AlphaFormat.Opaque
            );
            using var buffer = bitmap.Lock();
            for (var y = 0; y < height; y++)
                Marshal.Copy(
                    pixels,
                    y * width * 4,
                    buffer.Address + y * buffer.RowBytes,
                    width * 4
                );

            return bitmap;
        }

        // (the wallpaper picture differs from one display to another, so moving to another one
        // makes the backdrop again)
        private void OnMoved()
        {
            if (_isBackdropShown && Display != _shownOnDisplay && IsSkyDrawn?.Invoke() != true)
                Refresh();
            else
                Place();
        }

        // The backdrop is laid over the whole display the window is on, and the window shows the
        // part of it that's behind it (as Mica does, it stays put as the window moves). A new
        // brush is made each time, which redraws the window (the picture isn't drawn again).
        private void Place()
        {
            if (!_isBackdropShown || _backdrop is null)
                return;

            var brush = new ImageBrush(_backdrop) { Stretch = Stretch.Fill };
            if (_window.Screens.ScreenFromWindow(_window) is { } screen)
            {
                var scaling = screen.Scaling > 0 ? screen.Scaling : 1;
                var bounds = screen.Bounds;
                brush.DestinationRect = new RelativeRect(
                    (bounds.X - _window.Position.X) / scaling,
                    (bounds.Y - _window.Position.Y) / scaling,
                    bounds.Width / scaling,
                    bounds.Height / scaling,
                    RelativeUnit.Absolute
                );
                _shownOnDisplay = bounds;
            }

            _window.Background = brush;
        }
    }
}
