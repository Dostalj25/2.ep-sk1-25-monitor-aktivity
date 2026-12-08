using System.Collections.ObjectModel;
using ActivityMonitor.Services;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace ActivityMonitor.ViewModels;

/// <summary>
/// Rolling history (last 60 s) for one or more line series with a filled area,
/// colored by the current accent color.
/// </summary>
public sealed class ChartData
{
    private static readonly SKColor SecondColor = new(0xE8, 0x8B, 0x2E);
    private static readonly SKColor AxisColor = new(0x80, 0x80, 0x80);

    private readonly ObservableCollection<double?>[] _values;
    private readonly LineSeries<double?>[] _series;

    /// <summary>Number of samples that cover 60 seconds at the current refresh interval.</summary>
    public static int Capacity { get; private set; } = 61;

    public static void SetInterval(int seconds) => Capacity = 60 / Math.Max(1, seconds) + 1;

    public ISeries[] Series { get; }
    public Axis[] XAxes { get; }
    public Axis[] YAxes { get; }
    public SolidColorPaint LegendPaint { get; } = new(AxisColor);

    /// <param name="names">One name per series.</param>
    /// <param name="maxY">Fixed maximum of the Y axis (100 for percentages) or null for auto scale.</param>
    /// <param name="showYAxis">Large charts show the Y axis with labels; mini charts do not.</param>
    /// <param name="labeler">Y axis label formatter.</param>
    public ChartData(string[] names, double? maxY = 100, bool showYAxis = false, Func<double, string>? labeler = null)
    {
        _values = names.Select(_ => new ObservableCollection<double?>(Enumerable.Repeat<double?>(null, Capacity))).ToArray();
        _series = names.Select((name, i) => new LineSeries<double?>
        {
            Name = name,
            Values = _values[i],
            GeometrySize = 0,
            GeometryFill = null,
            GeometryStroke = null,
            LineSmoothness = 0.35,
        }).ToArray();
        Series = _series;

        XAxes = [new Axis { IsVisible = false, MinLimit = 0, MaxLimit = Capacity - 1 }];
        YAxes =
        [
            new Axis
            {
                IsVisible = showYAxis,
                MinLimit = 0,
                MaxLimit = maxY,
                Labeler = labeler ?? (v => $"{v:0}"),
                TextSize = 11,
                LabelsPaint = new SolidColorPaint(AxisColor),
                SeparatorsPaint = new SolidColorPaint(AxisColor.WithAlpha(0x30)) { StrokeThickness = 1 },
            },
        ];

        ThemeService.AccentChanged += _ => ApplyColors();
        ApplyColors();
    }

    public ChartData(string name, double? maxY = 100, bool showYAxis = false, Func<double, string>? labeler = null)
        : this([name], maxY, showYAxis, labeler) { }

    /// <summary>Appends one value per series and drops values older than 60 s.</summary>
    public void Push(params double[] values)
    {
        for (int i = 0; i < _values.Length && i < values.Length; i++)
        {
            var list = _values[i];
            list.Add(values[i]);
            while (list.Count > Capacity) list.RemoveAt(0);
            while (list.Count < Capacity) list.Insert(0, null); // interval got shorter: pad history
        }
        XAxes[0].MaxLimit = Capacity - 1;
    }

    private void ApplyColors()
    {
        var a = ThemeService.Accent;
        var accent = new SKColor(a.R, a.G, a.B);
        for (int i = 0; i < _series.Length; i++)
        {
            var c = i == 0 ? accent : SecondColor;
            byte top = _series.Length > 1 ? (byte)0x50 : (byte)0x90;
            _series[i].Stroke = new SolidColorPaint(c) { StrokeThickness = 2 };
            _series[i].Fill = new LinearGradientPaint(
                [c.WithAlpha(top), c.WithAlpha(0x08)],
                new SKPoint(0.5f, 0), new SKPoint(0.5f, 1));
        }
    }
}
