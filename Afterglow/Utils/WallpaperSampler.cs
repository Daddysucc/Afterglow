using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Afterglow.PlatformInterop;
using Avalonia;
using SkiaSharp;
using Rect = Afterglow.PlatformInterop.Rect;

namespace Afterglow.Utils;

/// <summary>
/// The desktop wallpaper as a display shows it (the picture laid out as Windows lays it out, or
/// the background color), small and blurred, as Windows' Mica samples it.
/// </summary>
/// <remarks>
/// It's looked up in the background (asking the shell can take a moment) and kept, and looked up
/// again at most once a minute, when it's asked for.
/// </remarks>
internal static class WallpaperSampler
{
    /// <summary>The width a sample is made at (its height follows the display's shape).</summary>
    public const int Width = 160;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    // (a big picture is decoded at about this width, which is plenty for a blurred sample)
    private const int DecodeWidth = 640;

    // How blurred a sample is, in its own pixels (Mica's blur is very wide)
    private const float BlurSigma = 3;

    // DESKTOP_WALLPAPER_POSITION
    private const int CenterPosition = 0;
    private const int TilePosition = 1;
    private const int StretchPosition = 2;
    private const int FitPosition = 3;
    private const int SpanPosition = 5;

    /// <summary>
    /// A sample: its pixels (RGBA, row by row from the top), and a key that changes whenever
    /// what it shows does.
    /// </summary>
    public sealed record Sample(string Key, int Width, int Height, byte[] Pixels);

    private sealed record Entry(Sample? Sample, DateTime CheckedAt);

    private static readonly object Lock = new();
    private static readonly Dictionary<PixelRect, Entry> Entries = new();
    private static readonly HashSet<PixelRect> Loading = new();

    /// <summary>
    /// Raised (on any thread) when a sample was looked up and turned out different.
    /// </summary>
    public static event Action? Changed;

    /// <summary>
    /// The wallpaper on the display with the given bounds (in pixels), or <c>null</c> if it
    /// isn't known (yet: it's looked up in the background, and <see cref="Changed" /> raised).
    /// </summary>
    public static Sample? TryGet(PixelRect displayBounds)
    {
        lock (Lock)
        {
            Entries.TryGetValue(displayBounds, out var entry);
            var isDue =
                entry is null
                || DateTime.UtcNow - entry.CheckedAt >= CheckInterval
                || DateTime.UtcNow < entry.CheckedAt;

            if (isDue && Loading.Add(displayBounds))
                _ = Task.Run(() => Load(displayBounds));

            return entry?.Sample;
        }
    }

    private static void Load(PixelRect displayBounds)
    {
        // (whatever goes wrong, it's only the backdrop: it's left plain, and tried again later)
        Sample? previousSample;
        lock (Lock)
            previousSample = Entries.TryGetValue(displayBounds, out var entry)
                ? entry.Sample
                : null;

        Sample? sample = null;
        try
        {
            sample = Make(displayBounds, previousSample);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Couldn't sample the wallpaper: {ex}");
        }

        bool isChanged;
        lock (Lock)
        {
            Entries.TryGetValue(displayBounds, out var previous);
            isChanged = previous?.Sample?.Key != sample?.Key;
            Entries[displayBounds] = new Entry(sample, DateTime.UtcNow);
            Loading.Remove(displayBounds);
        }

        if (isChanged)
            Changed?.Invoke();
    }

    // (the picture is only decoded again if it, or how it's laid out, changed since the
    // previous sample)
    private static Sample? Make(PixelRect displayBounds, Sample? previous)
    {
        using var wallpaper = DesktopWallpaper.TryCreate();
        if (wallpaper is null)
            return null;

        var monitors = wallpaper.GetMonitors();
        var monitor = monitors.FirstOrDefault(m =>
            m.Bounds.Left == displayBounds.X
            && m.Bounds.Top == displayBounds.Y
            && m.Bounds.Right == displayBounds.Right
            && m.Bounds.Bottom == displayBounds.Bottom
        );
        if (monitor.Id is null || wallpaper.TryGetWallpaper(monitor.Id) is not { } path)
            return null;

        var position = wallpaper.Position;
        var colorRef = wallpaper.BackgroundColor;
        var background = new SKColor(
            (byte)(colorRef & 0xFF),
            (byte)((colorRef >> 8) & 0xFF),
            (byte)((colorRef >> 16) & 0xFF)
        );

        var width = Width;
        var height = Math.Max(
            1,
            (int)Math.Round(Width * (double)displayBounds.Height / displayBounds.Width)
        );

        // (a span lays the picture over all the displays together)
        var desktop = monitors
            .Select(m => m.Bounds)
            .Aggregate(
                (a, b) =>
                    new Rect(
                        Math.Min(a.Left, b.Left),
                        Math.Min(a.Top, b.Top),
                        Math.Max(a.Right, b.Right),
                        Math.Max(a.Bottom, b.Bottom)
                    )
            );

        var modified =
            path.Length > 0 && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
        var key =
            $"{path}|{modified.Ticks}|{position}|{colorRef}|{width}x{height}|{displayBounds}|{desktop}";
        if (previous?.Key == key)
            return previous;

        using var laidOut = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(laidOut))
        {
            canvas.Clear(background);
            if (modified != default && Decode(path) is { } picture)
            {
                using (picture.Image)
                    Draw(canvas, picture, position, displayBounds, desktop, width);
            }
        }

        // Blurred, with its edges carried on (rather than faded to black)
        using var blurred = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(blurred))
        using (var paint = new SKPaint())
        {
            paint.ImageFilter = SKImageFilter.CreateBlur(
                BlurSigma,
                BlurSigma,
                SKShaderTileMode.Clamp
            );
            canvas.DrawBitmap(laidOut, 0, 0, paint);
        }

        return new Sample(key, width, height, blurred.Bytes);
    }

    private sealed record Picture(SKBitmap Image, int OriginalWidth, int OriginalHeight);

    // The picture, decoded at a fraction of its size where it's big (which JPEG decodes quickly)
    private static Picture? Decode(string path)
    {
        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete
        );
        using var codec = SKCodec.Create(stream);
        if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0)
            return null;

        var scale = Math.Min(1f, (float)DecodeWidth / codec.Info.Width);
        var size = codec.GetScaledDimensions(scale);
        var info = new SKImageInfo(
            size.Width,
            size.Height,
            SKColorType.Rgba8888,
            SKAlphaType.Premul
        );
        var image = new SKBitmap(info);
        var result = codec.GetPixels(info, image.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            image.Dispose();
            return null;
        }

        return new Picture(image, codec.Info.Width, codec.Info.Height);
    }

    // Lays the picture out on the display as Windows does (in the sample's pixels, which are the
    // display's scaled down)
    private static void Draw(
        SKCanvas canvas,
        Picture picture,
        int position,
        PixelRect display,
        Rect desktop,
        int sampleWidth
    )
    {
        var toSample = (double)sampleWidth / display.Width;
        double pictureWidth = picture.OriginalWidth;
        double pictureHeight = picture.OriginalHeight;

        // (where the picture goes, in the display's pixels from its top left)
        SKRect Centered(double scale) =>
            SKRect.Create(
                (float)((display.Width - pictureWidth * scale) / 2 * toSample),
                (float)((display.Height - pictureHeight * scale) / 2 * toSample),
                (float)(pictureWidth * scale * toSample),
                (float)(pictureHeight * scale * toSample)
            );

        using var paint = new SKPaint();
        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
        using var image = SKImage.FromBitmap(picture.Image);

        switch (position)
        {
            case CenterPosition:
                canvas.DrawImage(image, Centered(1), sampling, paint);
                break;

            case TilePosition:
                var tileWidth = (float)(pictureWidth * toSample);
                var tileHeight = (float)(pictureHeight * toSample);
                if (tileWidth < 0.5f || tileHeight < 0.5f)
                    break;
                for (var y = 0f; y < canvas.DeviceClipBounds.Height; y += tileHeight)
                for (var x = 0f; x < canvas.DeviceClipBounds.Width; x += tileWidth)
                    canvas.DrawImage(
                        image,
                        SKRect.Create(x, y, tileWidth, tileHeight),
                        sampling,
                        paint
                    );
                break;

            case StretchPosition:
                canvas.DrawImage(
                    image,
                    SKRect.Create(
                        0,
                        0,
                        canvas.DeviceClipBounds.Width,
                        canvas.DeviceClipBounds.Height
                    ),
                    sampling,
                    paint
                );
                break;

            case FitPosition:
                canvas.DrawImage(
                    image,
                    Centered(
                        Math.Min(display.Width / pictureWidth, display.Height / pictureHeight)
                    ),
                    sampling,
                    paint
                );
                break;

            case SpanPosition:
                // (filling the whole desktop, of which this display shows its part)
                var desktopWidth = desktop.Right - desktop.Left;
                var desktopHeight = desktop.Bottom - desktop.Top;
                var spanScale = Math.Max(
                    desktopWidth / pictureWidth,
                    desktopHeight / pictureHeight
                );
                var left = desktop.Left + (desktopWidth - pictureWidth * spanScale) / 2 - display.X;
                var top = desktop.Top + (desktopHeight - pictureHeight * spanScale) / 2 - display.Y;
                canvas.DrawImage(
                    image,
                    SKRect.Create(
                        (float)(left * toSample),
                        (float)(top * toSample),
                        (float)(pictureWidth * spanScale * toSample),
                        (float)(pictureHeight * spanScale * toSample)
                    ),
                    sampling,
                    paint
                );
                break;

            default:
                // Fill (the default): covering the display, cropped evenly
                canvas.DrawImage(
                    image,
                    Centered(
                        Math.Max(display.Width / pictureWidth, display.Height / pictureHeight)
                    ),
                    sampling,
                    paint
                );
                break;
        }
    }
}
