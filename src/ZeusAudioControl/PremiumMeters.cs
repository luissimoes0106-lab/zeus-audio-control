using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZeusAudioControl;

public sealed class SignalHistory : Control
{
    private readonly float[] _values = new float[48];
    private int _next, _nonZero;

    public void Push(float peak)
    {
        var value = float.IsFinite(peak) ? Math.Clamp(peak, 0, 1) : 0;
        if (value == 0 && _nonZero == 0) return;
        if (_values[_next] > 0) _nonZero--;
        if (value > 0) _nonZero++;
        _values[_next] = value;
        _next = (_next + 1) % _values.Length;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_nonZero == 0)
        {
            drawingContext.DrawRectangle(Foreground, null, new Rect(0, Math.Max(0, (ActualHeight - 1) / 2), ActualWidth, 1));
            return;
        }
        var step = ActualWidth / _values.Length;
        for (var i = 0; i < _values.Length; i++)
        {
            var peak = _values[(_next + i) % _values.Length];
            var height = Math.Max(1, Math.Sqrt(peak) * Math.Max(0, ActualHeight - 2));
            drawingContext.DrawRectangle(Foreground, null, new Rect(i * step, (ActualHeight - height) / 2, step * .62, height));
        }
    }
}

public sealed class EqualizerPreview : FrameworkElement
{
    private double[] _gains = [];
    private static readonly Pen GridLine = new(Brushes.DimGray, .5);
    private static readonly string[] Frequencies = ["31", "62", "125", "250", "500", "1k", "2k", "4k", "8k", "16k"];

    public void SetGains(IEnumerable<double> gains)
    {
        _gains = gains.ToArray();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_gains.Length < 2 || ActualWidth <= 0 || ActualHeight <= 0) return;
        var bounds = new Rect(RenderSize);
        var plotHeight = Math.Max(1, ActualHeight - 18);
        drawingContext.DrawRectangle((Brush)FindResource("ChartSurface"), null, bounds);
        for (var i = 0; i < 5; i++)
        {
            var y = i * plotHeight / 4;
            drawingContext.DrawLine(GridLine, new Point(0, y), new Point(ActualWidth, y));
        }
        var step = ActualWidth / _gains.Length;
        var points = _gains.Select((gain, index) => new Point((index + .5) * step, plotHeight * (12 - gain) / 24)).ToArray();
        var area = new StreamGeometry();
        using (var geometry = area.Open())
        {
            geometry.BeginFigure(new Point(points[0].X, plotHeight), true, true);
            geometry.PolyLineTo(points, true, false);
            geometry.LineTo(new Point(points[^1].X, plotHeight), true, false);
        }
        drawingContext.DrawGeometry((Brush)FindResource("ChartFill"), null, area);
        var accent = (Brush)FindResource("Accent");
        var line = new Pen(accent, 2);
        for (var i = 0; i < points.Length; i++)
        {
            drawingContext.DrawLine(GridLine, new Point(points[i].X, 0), new Point(points[i].X, plotHeight));
            if (i > 0) drawingContext.DrawLine(line, points[i - 1], points[i]);
            drawingContext.DrawEllipse(Brushes.White, line, points[i], 3, 3);
            if (step >= 24 && i < Frequencies.Length)
            {
                var label = new FormattedText(Frequencies[i], System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, (Brush)FindResource("Secondary"), VisualTreeHelper.GetDpi(this).PixelsPerDip);
                drawingContext.DrawText(label, new Point(points[i].X - label.Width / 2, plotHeight + 3));
            }
        }
    }
}
