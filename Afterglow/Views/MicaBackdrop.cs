using System;
using System.Runtime.InteropServices;
using Afterglow.Core;
using Afterglow.Services;
using Afterglow.Utils;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Afterglow.Views;

/// <summary>
/// Windows 11's Mica backdrop for the app's windows: a faint tint of what's on the desktop behind
/// the window, which the window, its title bar and the settings sidebar are see-through onto (the
/// "mica" class), as native apps' are, while the cards on it stay solid.
/// </summary>
/// <remarks>
/// Windows' own Mica takes its tint from the picture set as the wallpaper, which the sky wallpaper
/// covers. So while the sky is drawn, the backdrop is made here instead, from the part of the sky
/// the window is in front of, with Windows' own Mica recipe and colors (see MicaRecipe); while it
/// isn't, Windows' own Mica is used. Like Mica, the window is solid while it's not the active one,
/// and where Windows has no Mica (e.g. Windows 10) and the sky isn't drawn.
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

    private static event EventHandler? SkyChanged;

    /// <summary>
    /// Tells the windows that the sky changed (e.g. it was turned on or off, or stepped to another
    /// time of day), rather than them waiting for their next refresh.
    /// </summary>
    public static void NotifySkyChanged() => SkyChanged?.Invoke(null, EventArgs.Empty);

    public static void Apply(Window window) => _ = new Backdrop(window);

    private sealed class Backdrop
    {
        // The size the sky is drawn at for it (it's stretched over the screen, which blurs it,
        // as Mica's wallpaper is)
        private const int SkyWidth = 160;
        private const int SkyHeight = 90;

        // How often the sky is drawn again while the window is the active one (it changes slowly)
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);

        // (changes in a row, e.g. while stepping through the day, are drawn together)
        private static readonly TimeSpan SkyChangedDelay = TimeSpan.FromMilliseconds(150);

        private readonly Window _window;
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _skyChangedTimer;

        private bool _isOpen;
        private bool _isSkyBackdrop;
        private bool? _isMicaHinted;

        // The sky last worked out, and when (it changes slowly, so it's worked out again only
        // once a minute, or when it's said to have changed)
        private SkyGradient? _sky;
        private DateTimeOffset _skyComputedAt = DateTimeOffset.MinValue;

        // The sky last drawn, and for which theme (drawn again only if either changed), and
        // whether it's what the window shows now
        private SkyGradient? _drawnSky;
        private bool _drawnIsLight;
        private WriteableBitmap? _skyBitmap;
        private bool _isSkyShown;

        public Backdrop(Window window)
        {
            _window = window;

            _refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = RefreshInterval,
            };
            _refreshTimer.Tick += (_, _) =>
            {
                _sky = null;
                Refresh();
            };

            _skyChangedTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = SkyChangedDelay,
            };
            _skyChangedTimer.Tick += (_, _) =>
            {
                _skyChangedTimer.Stop();
                _sky = null;
                Refresh();
            };

            window.Opened += (_, _) =>
            {
                _isOpen = true;
                SkyChanged += OnSkyChanged;
                Refresh();
            };
            window.Closed += (_, _) =>
            {
                _isOpen = false;
                SkyChanged -= OnSkyChanged;
                _refreshTimer.Stop();
                _skyChangedTimer.Stop();
            };
            window.ActualThemeVariantChanged += (_, _) => Refresh();
            window.PositionChanged += (_, _) => PlaceSky();
            window.PropertyChanged += (_, args) =>
            {
                if (args.Property == WindowBase.IsActiveProperty)
                    Refresh();
                else if (args.Property == TopLevel.ActualTransparencyLevelProperty)
                    UpdateClass();
            };

            Refresh();
        }

        // (may be raised from anywhere; the window is updated on the UI thread)
        private void OnSkyChanged(object? sender, EventArgs args) =>
            Dispatcher.UIThread.Post(() =>
            {
                if (_isOpen)
                    _skyChangedTimer.Start();
            });

        private bool IsLight => _window.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light;

        private void Refresh()
        {
            if (IsSkyDrawn?.Invoke() == true)
            {
                // Windows' own Mica would show the picture the sky covers
                SetMicaHinted(false);
                _isSkyBackdrop = true;

                // (the sky is only worked out while it's shown: while the window is the active
                // one and transparency effects are on, as with Mica)
                var isShown =
                    _window.IsActive && PlatformInterop.AccentColor.AreTransparencyEffectsEnabled();
                if (isShown && GetSky() is { } sky)
                {
                    DrawSky(sky);
                    _isSkyShown = true;
                    PlaceSky();
                }
                else
                {
                    _isSkyShown = false;
                    _window.Background = new SolidColorBrush(
                        IsLight ? MicaRecipe.LightTint : MicaRecipe.DarkTint
                    );
                }

                // (while it's shown, it's drawn again as the sky changes; that's also when it's
                // tried again if it wasn't known yet, e.g. while waiting for the weather)
                if (isShown)
                    _refreshTimer.Start();
                else
                    _refreshTimer.Stop();
            }
            else
            {
                _isSkyBackdrop = false;
                _isSkyShown = false;
                _refreshTimer.Stop();
                _window.ClearValue(TemplatedControl.BackgroundProperty);
                SetMicaHinted(true);
            }

            UpdateClass();
        }

        // (set only when it changes, as setting it applies it to the window again)
        private void SetMicaHinted(bool isHinted)
        {
            if (_isMicaHinted == isHinted)
                return;

            _isMicaHinted = isHinted;
            _window.TransparencyLevelHint = isHinted
                ? [WindowTransparencyLevel.Mica, WindowTransparencyLevel.None]
                : [WindowTransparencyLevel.None];
        }

        private void UpdateClass() =>
            _window.Classes.Set(
                "mica",
                _isSkyBackdrop || _window.ActualTransparencyLevel == WindowTransparencyLevel.Mica
            );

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

        private void DrawSky(SkyGradient sky)
        {
            var isLight = IsLight;
            if (_skyBitmap is not null && Equals(_drawnSky, sky) && _drawnIsLight == isLight)
                return;

            _skyBitmap = RenderSky(sky, isLight);
            _drawnSky = sky;
            _drawnIsLight = isLight;
        }

        private static WriteableBitmap RenderSky(SkyGradient sky, bool isLight)
        {
            var (tint, tintOpacity) = isLight
                ? (MicaRecipe.LightTint, MicaRecipe.LightTintOpacity)
                : (MicaRecipe.DarkTint, MicaRecipe.DarkTintOpacity);
            var pixels = WallpaperService.RenderGradientPixels(sky, SkyWidth, SkyHeight);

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
                new PixelSize(SkyWidth, SkyHeight),
                new Vector(96, 96),
                PixelFormat.Rgba8888,
                AlphaFormat.Opaque
            );
            using var buffer = bitmap.Lock();
            for (var y = 0; y < SkyHeight; y++)
            {
                Marshal.Copy(
                    pixels,
                    y * SkyWidth * 4,
                    buffer.Address + y * buffer.RowBytes,
                    SkyWidth * 4
                );
            }

            return bitmap;
        }

        // The sky is laid over the whole screen the window is on, and the window shows the part
        // of it that's behind it (as Mica does, it moves with the window). A new brush is made
        // each time, which redraws the window (the picture itself isn't drawn again).
        private void PlaceSky()
        {
            if (!_isSkyShown || _skyBitmap is null)
                return;

            var brush = new ImageBrush(_skyBitmap) { Stretch = Stretch.Fill };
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
            }

            _window.Background = brush;
        }
    }
}
