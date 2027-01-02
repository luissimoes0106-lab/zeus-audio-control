using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace ZeusAudioControl;

public sealed class HeadsetView3D : Grid
{
    // Câmera em perspectiva (não ortográfica): dá profundidade real ao
    // modelo em vez do aspecto chapado de desenho frontal.
    private readonly PerspectiveCamera _camera = new(
        new Point3D(0, .18, 9.6), new Vector3D(0, -.02, -1), new Vector3D(0, 1, 0), 30);
    private readonly ModelVisual3D _model = new();
    // Ângulo inicial de vitrine: frente-três-quartos leve, para as
    // almofadas e a parte interna do arco aparecerem como na foto
    // do produto, sem esconder a concha de trás.
    private readonly AxisAngleRotation3D _yaw = new(new Vector3D(0, 1, 0), -18);
    private readonly AxisAngleRotation3D _pitch = new(new Vector3D(1, 0, 0), -6);
    private (HeadsetForm Form, bool IsH510, Color Shell, Color Accent)? _appearance;
    private HeadsetIdentity? _identity;
    private Color? _themeAccent;
    private Point _last;
    private bool _dragging;
    private TimeSpan _lastFrame;
    private bool _autoRotate = true;
    private double _distance = 9.6;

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

        // Iluminação de estúdio: ambiente baixo, luz principal quente,
        // preenchimento frio, contorno (rim) rosado por trás e ponto
        // frontal para o brilho especular nas conchas e no metal.
        var lights = new Model3DGroup();
        lights.Children.Add(new AmbientLight(Color.FromRgb(72, 72, 80)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(238, 240, 252), new Vector3D(-.65, -1.1, -1)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(120, 140, 190), new Vector3D(.9, -.2, -.7)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(150, 150, 160), new Vector3D(.2, -.35, 1)));
        lights.Children.Add(new PointLight(Color.FromRgb(255, 244, 230), new Point3D(-3.2, 3.4, 5.2))
        {
            Range = 22,
            ConstantAttenuation = .55,
            LinearAttenuation = .06
        });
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
        if (arrangeSize.Width > 0 && arrangeSize.Height > 0)
        {
            // Enquadra o modelo inteiro com respiro: altura visível
            // de ~5.05 e largura de ~5.35 (o fone mede ~3.7 de altura
            // e ~4.2 de largura; o excedente é margem para o topo do
            // arco e a espuma do microfone nunca cortarem no cartão,
            // mesmo girando e com a perspectiva aproximando a frente).
            var halfTan = Math.Tan(_camera.FieldOfView * Math.PI / 360);
            var aspect = arrangeSize.Width / arrangeSize.Height;
            _distance = Math.Max(5.05 / (2 * halfTan), 5.35 / (aspect * 2 * halfTan));
            _camera.Position = new Point3D(0, .18, _distance);
        }
        return base.ArrangeOverride(arrangeSize);
    }

    internal bool IncludesFullHeight =>
        ActualWidth > 0 && ActualHeight > 0 &&
        2 * _distance * Math.Tan(_camera.FieldOfView * Math.PI / 360) >= 4.85;

    internal bool HasModel => _model.Content is Model3DGroup;
    internal double Heading => _yaw.Angle;
    internal int PartCount => (_model.Content as Model3DGroup)?.Children.Count ?? 0;

    internal void ShowModel(HeadsetIdentity? identity)
    {
        // 3D e cosmetico: se geometria/material falhar, abre sem modelo
        // em vez de derrubar o Dashboard.
        try { ShowModelCore(identity); }
        catch { _model.Content = null; _appearance = null; }
    }

    /// <summary>Detalhe do fone segue a segunda cor do tema (preto + cor),
    /// sem anel vermelho fixo ao trocar pra roxo/amarelo/azul/verde.</summary>
    internal void SetThemeAccent(Color accent)
    {
        if (_themeAccent == accent) return;
        _themeAccent = accent;
        _appearance = null;
        if (_identity is not null) ShowModel(_identity);
    }

    private void ShowModelCore(HeadsetIdentity? identity)
    {
        _identity = identity;
        if (identity is null)
        {
            _model.Content = null;
            _appearance = null;
            return;
        }
        var shell = (Color)ColorConverter.ConvertFromString(identity.ShellHex);
        var accent = _themeAccent ?? (Color)ColorConverter.ConvertFromString(identity.AccentHex);
        var appearance = (identity.Form, identity.IsH510, shell, accent);
        if (_appearance == appearance) return;
        var group = new Model3DGroup();
        foreach (var (surface, mesh) in HeadsetGeometry.For(identity))
        {
            var material = surface switch
            {
                // Plástico fosco com brilho suave, detalhe da marca com
                // leve emissão, metal bem especular, almofada quase sem
                // brilho (couro sintético) e interior escuro.
                HeadsetGeometry.Surface.Shell => Material(shell, 34, 80),
                HeadsetGeometry.Surface.Trim => Material(accent, 52, 105, .18),
                HeadsetGeometry.Surface.Metal => Material(Color.FromRgb(98, 104, 114), 92, 170),
                HeadsetGeometry.Surface.Cushion => Material(Color.FromRgb(33, 33, 39), 6, 20),
                _ => Material(Color.FromRgb(15, 16, 20), 5, 16)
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

    private static Material Material(Color color, double gloss, byte specularAlpha,
        double emissiveFactor = 0)
    {
        var group = new MaterialGroup();
        group.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
        if (gloss > 0)
            group.Children.Add(new SpecularMaterial(
                new SolidColorBrush(Color.FromArgb(specularAlpha, 226, 232, 252)), gloss));
        if (emissiveFactor > 0)
            group.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(
                (byte)(color.R * emissiveFactor),
                (byte)(color.G * emissiveFactor),
                (byte)(color.B * emissiveFactor)))));
        group.Freeze();
        return group;
    }

    internal void ResetView()
    {
        _yaw.Angle = -18;
        _pitch.Angle = -6;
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
