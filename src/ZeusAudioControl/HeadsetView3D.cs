using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ZeusAudioControl;

public sealed class HeadsetView3D : Grid
{
    private readonly OrthographicCamera _camera = new(new Point3D(0, .21, 8), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 4.45);
    private readonly ModelVisual3D _model = new();
    private readonly AxisAngleRotation3D _yaw = new(new Vector3D(0, 1, 0), -34);
    private readonly AxisAngleRotation3D _pitch = new(new Vector3D(1, 0, 0), -8);
    private (HeadsetForm Form, bool IsH510, Color Shell, Color Accent)? _appearance;
    private Point _last;
    private bool _dragging;
    private TimeSpan _lastFrame;
    private bool _autoRotate = true;

    public HeadsetView3D()
    {
        Background = Brushes.Transparent;
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.SizeAll;
        AutomationProperties.SetName(this, "Visualização 3D do headset");
        AutomationProperties.SetHelpText(this, "Arraste para girar. No teclado, use as setas e Home para recentralizar.");
        var transforms = new Transform3DGroup();
        transforms.Children.Add(new RotateTransform3D(_pitch));
        transforms.Children.Add(new RotateTransform3D(_yaw));
        _model.Transform = transforms;

        var lights = new Model3DGroup();
        lights.Children.Add(new AmbientLight(Color.FromRgb(105, 104, 111)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(224, 229, 248), new Vector3D(-.8, -1.2, -1)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(188, 97, 113), new Vector3D(1, -.25, .75)));
        lights.Freeze();

        var viewport = new Viewport3D { Camera = _camera, IsHitTestVisible = false, ClipToBounds = true };
        viewport.Children.Add(new ModelVisual3D { Content = lights });
        viewport.Children.Add(_model);
        Children.Add(viewport);
        IsVisibleChanged += (_, _) => { if (!IsVisible && IsMouseCaptured) ReleaseMouseCapture(); };
        // Rotação suave só enquanto visível, sem arrastar e com animações
        // do Windows ligadas (respeita redução de movimento do sistema).
        CompositionTarget.Rendering += OnRendering;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs args)
    {
        if (args is not RenderingEventArgs rendering) return;
        var elapsed = rendering.RenderingTime - _lastFrame;
        _lastFrame = rendering.RenderingTime;
        if (!_autoRotate || _dragging || !IsVisible || !HasModel ||
            !SystemParameters.ClientAreaAnimation ||
            elapsed <= TimeSpan.Zero || elapsed > TimeSpan.FromMilliseconds(250))
            return;
        // ~14 graus/segundo: giro lento, sem pesar na UI.
        _yaw.Angle = Math.IEEERemainder(_yaw.Angle + elapsed.TotalSeconds * 14, 360);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (arrangeSize.Height > 0)
            _camera.Width = Math.Max(4.46, arrangeSize.Width / arrangeSize.Height * 4.15);
        return base.ArrangeOverride(arrangeSize);
    }

    internal bool IncludesFullHeight =>
        ActualWidth > 0 && ActualHeight > 0 && _camera.Width * ActualHeight / ActualWidth >= 4.14;

    internal bool HasModel => _model.Content is Model3DGroup;
    internal double Heading => _yaw.Angle;
    internal int PartCount => (_model.Content as Model3DGroup)?.Children.Count ?? 0;

    internal void ShowModel(HeadsetIdentity? identity)
    {
        if (identity is null)
        {
            _model.Content = null;
            _appearance = null;
            return;
        }
        var shell = (Color)ColorConverter.ConvertFromString(identity.ShellHex);
        var accent = (Color)ColorConverter.ConvertFromString(identity.AccentHex);
        var appearance = (identity.Form, identity.IsH510, shell, accent);
        if (_appearance == appearance) return;
        var group = new Model3DGroup();
        foreach (var (surface, mesh) in HeadsetGeometry.For(identity))
        {
            var material = surface switch
            {
                HeadsetGeometry.Surface.Shell => Material(shell, 18),
                HeadsetGeometry.Surface.Trim => Material(accent, 28),
                HeadsetGeometry.Surface.Metal => Material(Color.FromRgb(71, 76, 84), 40),
                HeadsetGeometry.Surface.Cushion => Material(Color.FromRgb(30, 30, 35), 0),
                _ => Material(Color.FromRgb(18, 19, 23), 0)
            };
            group.Children.Add(new GeometryModel3D(mesh, material) { BackMaterial = material });
        }
        group.Freeze();
        _model.Content = group;
        _appearance = appearance;
        _autoRotate = true;
        AutomationProperties.SetName(this,
            $"Visualização 3D de {identity.DisplayName}");
    }

    private static Material Material(Color color, double gloss)
    {
        var group = new MaterialGroup();
        group.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
        if (gloss > 0) group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(70, 218, 226, 254)), gloss));
        group.Freeze();
        return group;
    }

    internal void ResetView()
    {
        _yaw.Angle = -34;
        _pitch.Angle = -8;
        _autoRotate = true;
    }

    internal void Orbit(double horizontal, double vertical)
    {
        _yaw.Angle = Math.IEEERemainder(_yaw.Angle + horizontal, 360);
        _pitch.Angle = Math.Clamp(_pitch.Angle + vertical, -80, 80);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs args)
    {
        base.OnMouseLeftButtonDown(args);
        if (!HasModel) return;
        Focus();
        _autoRotate = false;
        _last = args.GetPosition(this);
        _dragging = CaptureMouse();
        args.Handled = _dragging;
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        if (!_dragging || !IsMouseCaptured) return;
        if (args.LeftButton != MouseButtonState.Pressed) { ReleaseMouseCapture(); return; }
        var current = args.GetPosition(this);
        Orbit((current.X - _last.X) * .75, (current.Y - _last.Y) * .65);
        _last = current;
        args.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs args)
    {
        base.OnMouseLeftButtonUp(args);
        if (!_dragging) return;
        ReleaseMouseCapture();
        args.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs args)
    {
        base.OnLostMouseCapture(args);
        _dragging = false;
    }

    protected override void OnKeyDown(KeyEventArgs args)
    {
        base.OnKeyDown(args);
        if (!HasModel) return;
        switch (args.Key)
        {
            case Key.Left: _autoRotate = false; Orbit(-12, 0); break;
            case Key.Right: _autoRotate = false; Orbit(12, 0); break;
            case Key.Up: _autoRotate = false; Orbit(0, -10); break;
            case Key.Down: _autoRotate = false; Orbit(0, 10); break;
            case Key.Home: ResetView(); break;
            default: return;
        }
        args.Handled = true;
    }
}
