using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Afterglow.Core;
using Afterglow.Models;
using Afterglow.Utils;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;

namespace Afterglow.Views.Controls;

/// <summary>
/// The dashboard's 24-hour cycle: the color temperature over the day as a glowing curve, with
/// sunrise, sunset and bedtime marked, a sun or moon where the day is now, and the stages of the
/// day in a bar underneath. It's drawn on a fixed 680-wide canvas that's scaled to fit.
/// </summary>
public class CycleChart : UserControl
{
    // Canvas coordinates: the plot runs from x = 20 to 660, with its baseline at y = 145
    private const double CanvasWidth = 680;
    private const double CanvasHeight = 221;
    private const double PlotLeft = 20;
    private const double PlotWidth = 640;
    private const double Baseline = 145;
    private const double BarTop = 195;
    private const double BarHeight = 26;

    // Where sunrise and sunset are before they're known
    private const double DesignSunrise = (7 + 32 / 60.0) / 24;
    private const double DesignSunset = (16 + 21 / 60.0) / 24;

    public static readonly StyledProperty<CycleCurve?> CurveProperty = AvaloniaProperty.Register<
        CycleChart,
        CycleCurve?
    >(nameof(Curve));

    // Fractions of the day, where 0 is 00:00 and 1 is 24:00
    public static readonly StyledProperty<double> NowProperty = AvaloniaProperty.Register<
        CycleChart,
        double
    >(nameof(Now));

    public static readonly StyledProperty<double> SunriseProperty = AvaloniaProperty.Register<
        CycleChart,
        double
    >(nameof(Sunrise), DesignSunrise);

    public static readonly StyledProperty<double> SunsetProperty = AvaloniaProperty.Register<
        CycleChart,
        double
    >(nameof(Sunset), DesignSunset);

    // Whether the sun rises and sets today, or stays up (or down) all day near the poles, which
    // the cycle then treats as all day or all night
    public static readonly StyledProperty<SolarDayKind> DayKindProperty = AvaloniaProperty.Register<
        CycleChart,
        SolarDayKind
    >(nameof(DayKind));

    public SolarDayKind DayKind
    {
        get => GetValue(DayKindProperty);
        set => SetValue(DayKindProperty, value);
    }

    // Null without an evening stage (night then starts at sunset)
    public static readonly StyledProperty<double?> BedtimeProperty = AvaloniaProperty.Register<
        CycleChart,
        double?
    >(nameof(Bedtime));

    // The stages' color temperatures, which color their parts of the bar under the curve
    public static readonly StyledProperty<double> DayTemperatureProperty =
        AvaloniaProperty.Register<CycleChart, double>(nameof(DayTemperature), 6600);

    public static readonly StyledProperty<double> EveningTemperatureProperty =
        AvaloniaProperty.Register<CycleChart, double>(nameof(EveningTemperature), 5500);

    public static readonly StyledProperty<double> NightTemperatureProperty =
        AvaloniaProperty.Register<CycleChart, double>(nameof(NightTemperature), 4500);

    public double DayTemperature
    {
        get => GetValue(DayTemperatureProperty);
        set => SetValue(DayTemperatureProperty, value);
    }

    public double EveningTemperature
    {
        get => GetValue(EveningTemperatureProperty);
        set => SetValue(EveningTemperatureProperty, value);
    }

    public double NightTemperature
    {
        get => GetValue(NightTemperatureProperty);
        set => SetValue(NightTemperatureProperty, value);
    }

    public static readonly StyledProperty<string> SunriseLabelProperty = AvaloniaProperty.Register<
        CycleChart,
        string
    >(nameof(SunriseLabel), "Sunrise");

    public static readonly StyledProperty<string> SunsetLabelProperty = AvaloniaProperty.Register<
        CycleChart,
        string
    >(nameof(SunsetLabel), "Sunset");

    public static readonly StyledProperty<string> BedtimeLabelProperty = AvaloniaProperty.Register<
        CycleChart,
        string
    >(nameof(BedtimeLabel), "Bedtime");

    public static readonly StyledProperty<string> DayLabelProperty = AvaloniaProperty.Register<
        CycleChart,
        string
    >(nameof(DayLabel), "Day");

    public static readonly StyledProperty<string> EveningLabelProperty = AvaloniaProperty.Register<
        CycleChart,
        string
    >(nameof(EveningLabel), "Evening");

    public static readonly StyledProperty<string> NightLabelProperty = AvaloniaProperty.Register<
        CycleChart,
        string
    >(nameof(NightLabel), "Night");

    public CycleCurve? Curve
    {
        get => GetValue(CurveProperty);
        set => SetValue(CurveProperty, value);
    }

    public double Now
    {
        get => GetValue(NowProperty);
        set => SetValue(NowProperty, value);
    }

    public double Sunrise
    {
        get => GetValue(SunriseProperty);
        set => SetValue(SunriseProperty, value);
    }

    public double Sunset
    {
        get => GetValue(SunsetProperty);
        set => SetValue(SunsetProperty, value);
    }

    public double? Bedtime
    {
        get => GetValue(BedtimeProperty);
        set => SetValue(BedtimeProperty, value);
    }

    public string SunriseLabel
    {
        get => GetValue(SunriseLabelProperty);
        set => SetValue(SunriseLabelProperty, value);
    }

    public string SunsetLabel
    {
        get => GetValue(SunsetLabelProperty);
        set => SetValue(SunsetLabelProperty, value);
    }

    public string BedtimeLabel
    {
        get => GetValue(BedtimeLabelProperty);
        set => SetValue(BedtimeLabelProperty, value);
    }

    public string DayLabel
    {
        get => GetValue(DayLabelProperty);
        set => SetValue(DayLabelProperty, value);
    }

    public string EveningLabel
    {
        get => GetValue(EveningLabelProperty);
        set => SetValue(EveningLabelProperty, value);
    }

    public string NightLabel
    {
        get => GetValue(NightLabelProperty);
        set => SetValue(NightLabelProperty, value);
    }

    private readonly Rectangle _ambient;
    private readonly Path _fill;
    private readonly Path _bloom;
    private readonly Path _stroke;
    private readonly Guide _sunriseGuide;
    private readonly Guide _sunsetGuide;
    private readonly Guide _bedtimeGuide;
    private readonly Canvas _marker;
    private readonly Ellipse _markerOuter;
    private readonly Ellipse _markerMiddle;
    private readonly Ellipse _sun;
    private readonly Path _moon;
    private readonly Grid _stageBar;

    public CycleChart()
    {
        var canvas = new Canvas { Width = CanvasWidth, Height = CanvasHeight };

        // Warm wash behind the night and evening, fading out at the top and bottom
        _ambient = new Rectangle
        {
            Width = PlotWidth,
            Height = 114,
            OpacityMask = CreateVerticalBrush(34, 148, (0, 0), (0.38, 0.75), (0.92, 0.85), (1, 0)),
        };
        Canvas.SetLeft(_ambient, PlotLeft);
        Canvas.SetTop(_ambient, 34);
        canvas.Children.Add(_ambient);

        _sunriseGuide = new Guide(canvas);
        _sunsetGuide = new Guide(canvas);
        _bedtimeGuide = new Guide(canvas);

        // Velvety area under the curve, fading towards the baseline
        _fill = new Path
        {
            OpacityMask = CreateVerticalBrush(
                0,
                Baseline,
                (0, 1),
                (0.55, 0.58),
                (0.92, 0.10),
                (1, 0.02)
            ),
        };
        canvas.Children.Add(_fill);

        // Soft bloom around the curve, and the sharp curve itself
        _bloom = new Path
        {
            StrokeThickness = 4.5,
            Opacity = 0.45,
            Effect = new BlurEffect { Radius = 7 },
        };
        canvas.Children.Add(_bloom);

        _stroke = new Path { StrokeThickness = 2.4, StrokeLineCap = PenLineCap.Round };
        canvas.Children.Add(_stroke);

        // Baseline, ticks every 2 hours (longer every 6), and the hours under them
        // (in the palette's colors, dark or light, as are the labels and guides)
        canvas.Children.Add(
            WithBrush(
                new Line
                {
                    StartPoint = new Point(PlotLeft, Baseline),
                    EndPoint = new Point(PlotLeft + PlotWidth, Baseline),
                    StrokeThickness = 1,
                },
                Shape.StrokeProperty,
                "ChartAxisBrush"
            )
        );

        for (var hour = 0; hour <= 24; hour += 2)
        {
            var x = Math.Round(PlotLeft + hour / 24.0 * PlotWidth);
            canvas.Children.Add(
                WithBrush(
                    new Line
                    {
                        StartPoint = new Point(x, Baseline),
                        EndPoint = new Point(x, Baseline + (hour % 6 == 0 ? 7 : 4)),
                        StrokeThickness = 1,
                    },
                    Shape.StrokeProperty,
                    "ChartTickBrush"
                )
            );

            if (hour % 6 == 0)
            {
                canvas.Children.Add(
                    CreateLabel(
                        new TimeOnly(hour % 24, 0)
                            .ToString("HH:mm", CultureInfo.InvariantCulture)
                            .Replace("00:00", hour == 24 ? "24:00" : "00:00"),
                        x,
                        157,
                        "ChartLabelBrush"
                    )
                );
            }
        }

        // Where the day is now: a glowing sun by day, a crescent moon by night
        _markerOuter = new Ellipse
        {
            Width = 30,
            Height = 30,
            Effect = new BlurEffect { Radius = 8 },
        };
        _markerMiddle = new Ellipse { Width = 16, Height = 16 };
        _sun = new Ellipse { Width = 9.6, Height = 9.6 };
        _moon = new Path
        {
            Data = Geometry.Parse("M 1.5 -5.8 A 6 6 0 1 0 1.5 5.8 A 5.9 5.9 0 0 1 1.5 -5.8 Z"),
            RenderTransform = new RotateTransform(-20),
            RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Absolute),
        };

        _marker = new Canvas();
        PlaceCentered(_markerOuter, 0, 0);
        PlaceCentered(_markerMiddle, 0, 0);
        PlaceCentered(_sun, 0, 0);
        _marker.Children.Add(_markerOuter);
        _marker.Children.Add(_markerMiddle);
        _marker.Children.Add(_sun);
        _marker.Children.Add(_moon);
        canvas.Children.Add(_marker);

        // The stages of the day, lined up under the curve
        _stageBar = new Grid
        {
            Width = PlotWidth,
            Height = BarHeight,
            ColumnSpacing = 4,
        };
        Canvas.SetLeft(_stageBar, PlotLeft);
        Canvas.SetTop(_stageBar, BarTop);
        canvas.Children.Add(_stageBar);

        Content = new Viewbox { Stretch = Stretch.Uniform, Child = canvas };

        IsHitTestVisible = false;
        UpdateAll();

        // The colors drawn from the temperatures are deeper on the light palette
        ActualThemeVariantChanged += (_, _) =>
        {
            _builtStages = null;
            _markerTemperature = double.NaN;
            UpdateGradients();
            UpdateMarker();
            UpdateStageBar();
        };
    }

    // Whether the chart is on the light palette (rather than the dark one)
    private bool IsLight => ActualThemeVariant == ThemeVariant.Light;

    // The color a temperature is drawn in on the palette the chart is on
    private Color GetColor(double temperature)
    {
        var color = TemperatureColors.GetAccent(temperature);
        return IsLight ? TemperatureColors.ForLightBackground(color) : color;
    }

    // Has a brush of the control follow a brush of the palette (dark or light)
    private static T WithBrush<T>(T control, AvaloniaProperty property, string key)
        where T : Control
    {
        control.Bind(property, control.GetResourceObservable(key));
        return control;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == NowProperty)
        {
            UpdateMarker();
            UpdateStageBar();
        }
        else if (
            change.Property == CurveProperty
            || change.Property == DayKindProperty
            || change.Property == SunriseProperty
            || change.Property == SunsetProperty
            || change.Property == BedtimeProperty
            || change.Property == SunriseLabelProperty
            || change.Property == SunsetLabelProperty
            || change.Property == BedtimeLabelProperty
            || change.Property == DayLabelProperty
            || change.Property == EveningLabelProperty
            || change.Property == NightLabelProperty
        )
        {
            UpdateAll();
        }
        else if (
            change.Property == DayTemperatureProperty
            || change.Property == EveningTemperatureProperty
            || change.Property == NightTemperatureProperty
        )
        {
            UpdateStageBar();
        }
    }

    private static double ToX(double fraction) => PlotLeft + Math.Clamp(fraction, 0, 1) * PlotWidth;

    private static double ToY(double temperature) =>
        126 - Math.Clamp((temperature - 1900) / (6600 - 1900), 0, 1) * 80;

    private double GetTemperatureAt(double fraction) =>
        Curve?.GetValueAt(fraction).Temperature ?? 6600;

    private void UpdateAll()
    {
        UpdateCurve();
        UpdateGuides();
        UpdateGradients();
        UpdateMarker();
        UpdateStageBar();
    }

    private void UpdateCurve()
    {
        const int steps = 240;

        var line = new StreamGeometry();
        var area = new StreamGeometry();

        using (var lineContext = line.Open())
        using (var areaContext = area.Open())
        {
            for (var i = 0; i <= steps; i++)
            {
                var fraction = (double)i / steps;
                var point = new Point(ToX(fraction), ToY(GetTemperatureAt(fraction)));

                if (i == 0)
                {
                    lineContext.BeginFigure(point, false);
                    areaContext.BeginFigure(new Point(PlotLeft, Baseline), true);
                    areaContext.LineTo(point);
                }
                else
                {
                    lineContext.LineTo(point);
                    areaContext.LineTo(point);
                }
            }

            areaContext.LineTo(new Point(PlotLeft + PlotWidth, Baseline));
            lineContext.EndFigure(false);
            areaContext.EndFigure(true);
        }

        _stroke.Data = line;
        _bloom.Data = line;
        _fill.Data = area;
    }

    private void UpdateGuides()
    {
        _sunriseGuide.Update(Sunrise, SunriseLabel);
        _sunsetGuide.Update(Sunset, SunsetLabel);
        _bedtimeGuide.Update(Bedtime ?? 0, BedtimeLabel);

        // (a day the sun doesn't rise or set has none of these: the cycle stays as it is all day)
        var isNormalDay = DayKind == SolarDayKind.Normal;
        _sunriseGuide.IsVisible = isNormalDay;
        _sunsetGuide.IsVisible = isNormalDay;
        _bedtimeGuide.IsVisible = isNormalDay && Bedtime is not null;
        if (!isNormalDay)
            return;

        // Times close together (e.g. bedtime soon after sunset, or after midnight shortly before
        // sunrise) would have their labels drawn over each other: the lines stay where the times
        // are, and the labels above them move apart just enough to be read
        var guides = new List<Guide> { _sunriseGuide, _sunsetGuide };
        if (Bedtime is not null)
            guides.Add(_bedtimeGuide);

        guides.Sort((a, b) => a.X.CompareTo(b.X));
        var centers = guides.Select(g => g.X).ToArray();

        const double minimumGap = 78;
        const double minimumCenter = 45;
        const double maximumCenter = CanvasWidth - 45;

        // (pushed right where they're too close, then back left from the edge, keeping the gaps)
        for (var i = 1; i < centers.Length; i++)
            centers[i] = Math.Max(centers[i], centers[i - 1] + minimumGap);

        centers[^1] = Math.Min(centers[^1], maximumCenter);
        for (var i = centers.Length - 2; i >= 0; i--)
            centers[i] = Math.Min(centers[i], centers[i + 1] - minimumGap);

        centers[0] = Math.Max(centers[0], minimumCenter);
        for (var i = 1; i < centers.Length; i++)
            centers[i] = Math.Max(centers[i], centers[i - 1] + minimumGap);

        for (var i = 0; i < guides.Count; i++)
            guides[i].PlaceLabels(centers[i]);
    }

    // How many points along the day the curve's colors are taken at (every 15 minutes)
    private const int GradientSteps = 96;

    // The curve, the area under it and the wash behind it take the color of the color
    // temperature at each moment of the day, as the accent does (amber while it's warm, a soft
    // beige in between, blue at 6600 K), so that they fade into each other as the cycle does
    private void UpdateGradients()
    {
        var stroke = NewHorizontalBrush(PlotLeft, PlotLeft + PlotWidth);
        var fill = NewHorizontalBrush(PlotLeft, PlotLeft + PlotWidth);
        var ambient = NewHorizontalBrush(0, PlotWidth);

        for (var i = 0; i <= GradientSteps; i++)
        {
            var fraction = (double)i / GradientSteps;
            var temperature = GetTemperatureAt(fraction);
            var color = GetColor(temperature);

            // (0 while it's warm, 1 once it's cool: the blue of the day fills a little more
            // strongly, and the warm wash behind the curve fades out)
            var coolness = SmoothStep(4800, 6400, temperature);

            stroke.GradientStops.Add(new GradientStop(color, fraction));
            // (where it's warm, the area under the curve glows a deeper, stronger orange than the
            // curve itself)
            var fillColor = TemperatureColors.Mix(
                TemperatureColors.Mix(color, WarmGlow, 0.4 * (1 - coolness)),
                Colors.Black,
                0.06
            );
            fill.GradientStops.Add(
                new GradientStop(
                    WithOpacity(fillColor, (IsLight ? 0.4 : 0.56) + 0.15 * coolness),
                    fraction
                )
            );
            ambient.GradientStops.Add(
                new GradientStop(WithOpacity(color, 0.18 - 0.15 * coolness), fraction)
            );
        }

        _stroke.Stroke = stroke;
        _bloom.Stroke = stroke;
        _fill.Fill = fill;
        _ambient.Fill = ambient;
    }

    // The orange the warm parts of the day glow with under the curve
    private static readonly Color WarmGlow = Color.Parse("#E8853A");

    private static Color WithOpacity(Color color, double opacity) =>
        Color.FromArgb(
            (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255),
            color.R,
            color.G,
            color.B
        );

    private static LinearGradientBrush NewHorizontalBrush(double fromX, double toX) =>
        new()
        {
            StartPoint = new RelativePoint(fromX, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(toX, 0, RelativeUnit.Absolute),
        };

    private void UpdateMarker()
    {
        var now = Math.Clamp(Now, 0, 1);
        Canvas.SetLeft(_marker, ToX(now));
        Canvas.SetTop(_marker, ToY(GetTemperatureAt(now)));

        var moon = GetMoonAmount(now * 24, Sunrise * 24, Sunset * 24, DayKind);
        _sun.Opacity = 1 - moon;
        _moon.Opacity = moon;

        // The glow takes the curve's color where it is (rounded, as steps smaller than this can't
        // be seen and would only redraw it)
        var temperature = Math.Round(GetTemperatureAt(now) / 25) * 25;
        if (temperature.Equals(_markerTemperature))
            return;

        _markerTemperature = temperature;

        var halo = GetColor(temperature);

        if (IsLight)
        {
            // The same glow as on the dark palette, but stronger, as a faint glow vanishes on
            // white, and with its middle softened too, as a sharp edge there looks gray on white
            var glow = TemperatureColors.GetAccent(temperature);
            _markerMiddle.Effect = LightMiddleBlur;
            _markerMiddle.Fill = new SolidColorBrush(glow, 0.9);
            _markerOuter.Fill = new SolidColorBrush(glow, 0.6);
            _sun.Fill = Brushes.White;
            _moon.Fill = Brushes.White;
        }
        else
        {
            _markerMiddle.Effect = null;
            _markerMiddle.Fill = new SolidColorBrush(halo, 0.34);
            _markerOuter.Fill = new SolidColorBrush(halo, 0.28);
            _sun.Fill = new SolidColorBrush(TemperatureColors.Mix(Colors.White, halo, 0.45));
            _moon.Fill = MoonBrush;
        }
    }

    private static readonly IBrush MoonBrush = new SolidColorBrush(Color.Parse("#F6DCB0"));
    private static readonly BlurEffect LightMiddleBlur = new() { Radius = 3 };

    /// <summary>
    /// How much the marker is the moon rather than the sun (from 0 to 1) at an hour of the day:
    /// the sun fades into the moon around sunset, and back around sunrise. Times are in hours,
    /// and sunset may come before sunrise on the clock (e.g. after midnight, for a place far
    /// to the west).
    /// </summary>
    internal static double GetMoonAmount(
        double hour,
        double sunrise,
        double sunset,
        SolarDayKind kind = SolarDayKind.Normal
    )
    {
        if (kind == SolarDayKind.MidnightSun)
            return 0;
        if (kind == SolarDayKind.PolarNight)
            return 1;

        // (how far it is past each, around the clock: from -12 to 12 hours)
        static double Around(double hours) => ((hours % 24) + 36) % 24 - 12;

        var sinceSunrise = Around(hour - sunrise);
        if (sinceSunrise is > -0.233 and < 0.217)
            return 1 - SmoothStep(-0.233, 0.217, sinceSunrise);

        var sinceSunset = Around(hour - sunset);
        if (sinceSunset is > -0.2 and < 0.25)
            return SmoothStep(-0.2, 0.25, sinceSunset);

        // (the sun is up from sunrise until sunset, even when that's past midnight)
        var dayLength = ((sunset - sunrise) % 24 + 24) % 24;
        var intoDay = ((hour - sunrise) % 24 + 24) % 24;
        return intoDay < dayLength ? 0 : 1;
    }

    // The color temperature the marker's glow was last colored for
    private double _markerTemperature = double.NaN;

    private static double SmoothStep(double from, double to, double x)
    {
        var t = Math.Clamp((x - from) / (to - from), 0, 1);
        return 0.5 - 0.5 * Math.Cos(Math.PI * t);
    }

    // (a stage that runs past midnight is split in two, both parts having the same occurrence)
    private readonly record struct Stage(
        double Start,
        double End,
        CycleStageKind Kind,
        int Occurrence
    );

    private enum CycleStageKind
    {
        Day,
        Evening,
        Night,
    }

    // The stages of the day between sunrise, sunset and bedtime, split at midnight
    private IReadOnlyList<Stage> GetStages()
    {
        // (all day or all night, as the cycle is, when the sun doesn't rise or set)
        if (DayKind == SolarDayKind.MidnightSun)
            return [new Stage(0, 1, CycleStageKind.Day, 0)];
        if (DayKind == SolarDayKind.PolarNight)
            return [new Stage(0, 1, CycleStageKind.Night, 0)];

        var events = new List<(double At, CycleStageKind Kind)>
        {
            (Sunrise, CycleStageKind.Day),
            (Sunset, Bedtime is null ? CycleStageKind.Night : CycleStageKind.Evening),
        };

        if (Bedtime is { } bedtime)
            events.Add((bedtime, CycleStageKind.Night));

        // (in order through the day; times that are the same keep the order of the day)
        events = events.OrderBy(e => e.At).ToList();

        var stages = new List<Stage>();
        for (var i = 0; i < events.Count; i++)
        {
            var (start, kind) = events[i];
            var end = i + 1 < events.Count ? events[i + 1].At : events[0].At + 1;

            if (end <= 1)
            {
                stages.Add(new Stage(start, end, kind, i));
            }
            else
            {
                stages.Add(new Stage(start, 1, kind, i));
                stages.Add(new Stage(0, end - 1, kind, i));
            }
        }

        return stages.Where(s => s.End - s.Start > 0.0001).OrderBy(s => s.Start).ToArray();
    }

    private static readonly Color SegmentBase = Color.Parse("#1F232A");
    private static readonly Color SegmentText = Color.Parse("#9AA4B2");
    private static readonly Color LightSegmentBase = Color.Parse("#F4F6F9");
    private static readonly Color LightSegmentText = Color.Parse("#5A6370");
    private static readonly Color LightSegmentActiveText = Color.Parse("#1A1F27");
    private static readonly Typeface SegmentTypeface = new(
        "Segoe UI Variable Text, Segoe UI",
        FontStyle.Normal,
        FontWeight.Medium
    );

    // What the stage bar was last built for (it's rebuilt only when that changes)
    private IReadOnlyList<Stage>? _builtStages;
    private int _builtActiveIndex = -1;
    private (string, string, string) _builtLabels;

    private void UpdateStageBar()
    {
        var stages = GetStages();
        var now = Math.Clamp(Now, 0, 1);

        // (the stage the day is in now: both its parts, if it runs past midnight)
        var activeIndex = -1;
        for (var i = 0; i < stages.Count; i++)
        {
            if (now >= stages[i].Start && now < stages[i].End)
                activeIndex = stages[i].Occurrence;
        }

        var labels = (
            DayLabel + "|" + DayTemperature,
            EveningLabel + "|" + EveningTemperature,
            NightLabel + "|" + NightTemperature
        );
        if (
            _builtStages is not null
            && _builtStages.SequenceEqual(stages)
            && _builtActiveIndex == activeIndex
            && _builtLabels == labels
        )
            return;

        _builtStages = stages;
        _builtActiveIndex = activeIndex;
        _builtLabels = labels;

        _stageBar.Children.Clear();
        _stageBar.ColumnDefinitions.Clear();

        for (var i = 0; i < stages.Count; i++)
        {
            var stage = stages[i];
            _stageBar.ColumnDefinitions.Add(
                new ColumnDefinition(stage.End - stage.Start, GridUnitType.Star)
            );

            var isActive = stage.Occurrence == activeIndex;

            // Colored by the stage's temperature, as the curve above it is (e.g. blue for a 6600 K
            // day, amber for a warm night)
            var stageColor = GetColor(
                stage.Kind switch
                {
                    CycleStageKind.Day => DayTemperature,
                    CycleStageKind.Evening => EveningTemperature,
                    _ => NightTemperature,
                }
            );
            var isLight = IsLight;
            var segmentBase = isLight ? LightSegmentBase : SegmentBase;
            var background = TemperatureColors.Mix(segmentBase, stageColor, isActive ? 0.28 : 0.17);
            var border = TemperatureColors.Mix(segmentBase, stageColor, isActive ? 0.9 : 0.42);
            var foreground = isLight
                ? isActive
                    ? TemperatureColors.Mix(LightSegmentActiveText, stageColor, 0.3)
                    : TemperatureColors.Mix(LightSegmentText, stageColor, 0.45)
                : isActive
                    ? TemperatureColors.Mix(Colors.White, stageColor, 0.45)
                    : TemperatureColors.Mix(SegmentText, stageColor, 0.7);

            // A name that doesn't fit is left out (rather than cut short), as the colors already
            // tell the stages apart
            var name = stage.Kind switch
            {
                CycleStageKind.Day => DayLabel,
                CycleStageKind.Evening => EveningLabel,
                _ => NightLabel,
            };
            var segmentWidth =
                (stage.End - stage.Start)
                * (PlotWidth - _stageBar.ColumnSpacing * (stages.Count - 1));
            double nameWidth;
            using (var nameLayout = new TextLayout(name, SegmentTypeface, 12, null))
                nameWidth = nameLayout.Width;
            var isNameShown = nameWidth + 12 <= segmentWidth;

            var cornerRadius = new CornerRadius(
                i == 0 ? 6 : 0,
                i == stages.Count - 1 ? 6 : 0,
                i == stages.Count - 1 ? 6 : 0,
                i == 0 ? 6 : 0
            );

            var segment = new Border
            {
                Background = new SolidColorBrush(background),
                BorderBrush = new SolidColorBrush(border),
                BorderThickness = new Thickness(1),
                CornerRadius = cornerRadius,
                BoxShadow = isActive
                    ? new BoxShadows(
                        new BoxShadow
                        {
                            Spread = 1,
                            Color = Color.FromArgb(0x66, stageColor.R, stageColor.G, stageColor.B),
                        }
                    )
                    : default,
                ClipToBounds = true,
                Child = isNameShown
                    ? new TextBlock
                    {
                        Text = name,
                        FontSize = 12,
                        FontWeight = FontWeight.Medium,
                        Foreground = new SolidColorBrush(foreground),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    }
                    : null,
            };

            Grid.SetColumn(segment, i);
            _stageBar.Children.Add(segment);
        }
    }

    // (colored by a brush of the palette)
    private static TextBlock CreateLabel(string text, double centerX, double top, string brushKey)
    {
        var label = WithBrush(
            new TextBlock
            {
                Text = text,
                Width = 90,
                FontSize = 12,
                TextAlignment = TextAlignment.Center,
            },
            TextBlock.ForegroundProperty,
            brushKey
        );

        Canvas.SetLeft(label, centerX - 45);
        Canvas.SetTop(label, top);

        return label;
    }

    private static void PlaceCentered(Control control, double x, double y)
    {
        Canvas.SetLeft(control, x - control.Width / 2);
        Canvas.SetTop(control, y - control.Height / 2);
    }

    private static LinearGradientBrush CreateVerticalBrush(
        double fromY,
        double toY,
        params (double Offset, double Opacity)[] stops
    )
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, fromY, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(0, toY, RelativeUnit.Absolute),
        };

        foreach (var (offset, opacity) in stops)
        {
            brush.GradientStops.Add(
                new GradientStop(
                    Color.FromArgb((byte)Math.Round(opacity * 255), 255, 255, 255),
                    offset
                )
            );
        }

        return brush;
    }

    // A dashed line up from the baseline at a time of day, with its name and time above it
    private sealed class Guide
    {
        private readonly Line _line;
        private readonly TextBlock _name;
        private readonly TextBlock _time;

        public Guide(Canvas canvas)
        {
            _line = WithBrush(
                new Line { StrokeThickness = 1, StrokeDashArray = [3, 3] },
                Shape.StrokeProperty,
                "ChartGuideBrush"
            );
            _name = CreateLabel(string.Empty, 0, 1, "ChartGuideNameBrush");
            _time = CreateLabel(string.Empty, 0, 14, "ChartGuideTimeBrush");

            canvas.Children.Add(_line);
            canvas.Children.Add(_name);
            canvas.Children.Add(_time);
        }

        public bool IsVisible
        {
            set
            {
                _line.IsVisible = value;
                _name.IsVisible = value;
                _time.IsVisible = value;
            }
        }

        // Where the line is
        public double X { get; private set; }

        public void PlaceLabels(double centerX)
        {
            Canvas.SetLeft(_name, centerX - 45);
            Canvas.SetLeft(_time, centerX - 45);
        }

        public void Update(double fraction, string name)
        {
            var x = Math.Round(ToX(fraction)) + 0.5;
            X = x;
            _line.StartPoint = new Point(x, 30);
            _line.EndPoint = new Point(x, Baseline);

            _name.Text = name;
            Canvas.SetLeft(_name, x - 45);

            var time = TimeOnly.FromTimeSpan(TimeSpan.FromDays(Math.Clamp(fraction, 0, 0.99999)));
            _time.Text = time.ToString("t", CultureInfo.CurrentCulture);
            Canvas.SetLeft(_time, x - 45);
        }
    }
}
