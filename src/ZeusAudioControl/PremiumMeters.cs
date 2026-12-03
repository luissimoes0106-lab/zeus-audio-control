using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZeusAudioControl;

public sealed class SignalHistory : Control
{
    private readonly float[] _values = new float[48];
    private int _next;

    public void Push(float peak)
    {
        _values[_next] = float.IsFinite(peak) ? Math.Clamp(peak, 0, 1) : 0;
        _next = (_next + 1) % _values.Length;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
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

    public void SetGains(IEnumerable<double> gains)
    {
        _gains = gains.ToArray();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_gains.Length < 2 || ActualWidth <= 0 || ActualHeight <= 0) return;
        var bounds = new Rect(RenderSize);
        drawingContext.DrawRectangle((Brush)FindResource("ChartSurface"), null, bounds);
        for (var i = 0; i < 5; i++)
        {
            var y = i * ActualHeight / 4;
            drawingContext.DrawLine(GridLine, new Point(0, y), new Point(ActualWidth, y));
        }
        var step = ActualWidth / _gains.Length;
        var points = _gains.Select((gain, index) => new Point((index + .5) * step, ActualHeight * (12 - gain) / 24)).ToArray();
        var area = new StreamGeometry();
        using (var geometry = area.Open())
        {
            geometry.BeginFigure(new Point(points[0].X, ActualHeight), true, true);
            geometry.PolyLineTo(points, true, false);
            geometry.LineTo(new Point(points[^1].X, ActualHeight), true, false);
        }
        drawingContext.DrawGeometry((Brush)FindResource("ChartFill"), null, area);
        var accent = (Brush)FindResource("Accent");
        var line = new Pen(accent, 2);
        for (var i = 0; i < points.Length; i++)
        {
            drawingContext.DrawLine(GridLine, new Point(points[i].X, 0), new Point(points[i].X, ActualHeight));
            if (i > 0) drawingContext.DrawLine(line, points[i - 1], points[i]);
            drawingContext.DrawEllipse(Brushes.White, line, points[i], 3, 3);
        }
    }
}
