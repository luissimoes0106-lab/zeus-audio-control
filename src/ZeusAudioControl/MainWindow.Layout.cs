using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZeusAudioControl;

public partial class MainWindow
{
    internal void VerifyLayout()
    {
        if (OfficialLogo.Source is not System.Windows.Media.Imaging.BitmapSource logo || logo.PixelWidth != logo.PixelHeight ||
            Icon is not System.Windows.Media.Imaging.BitmapSource)
            throw new InvalidOperationException("Official branding resources did not load.");
        var (brandingDialog, _) = BrandWindow("ZEUS Quick Control");
        brandingDialog.ApplyTemplate();
        if (brandingDialog.Icon is null) throw new InvalidOperationException("Branded dialog icon did not load.");
        brandingDialog.Close();
        VerifyDialog("ZEUS Intelligence Pack", Intelligence_Click, "intelligence-pack");
        VerifyDialog("ZEUS Audio Mixer", Mixer_Click);
        VerifyDialog("ZEUS Gaming Mode", Gaming_Click, "gaming-mode");
        VerifyDialog("H510-PRO · USB/HID", H510Diagnostics_Click);
        var hidReport = H510Diagnostics.Inspect();
        if (!hidReport.Contains("040B:0897", StringComparison.Ordinal) ||
            !hidReport.Contains("Battery percentage unavailable", StringComparison.Ordinal))
            throw new InvalidOperationException("Safe HID inspection did not report an unavailable battery value.");
        if (GameExecutable(Environment.ProcessId) is null)
            throw new InvalidOperationException("The limited Windows executable-path query failed for ZEUS.");
        VerifyDialog("ZEUS Quick Control", QuickControl_Click, "quick-control");
        var sizes = new[] { new Size(630, 500), new Size(1366, 768), new Size(1920, 1080), new Size(2560, 1440) };
        var pages = new (string Page, FrameworkElement Panel, string Id)[]
        {
            ("Visão geral", OverviewPanel, "dashboard"), ("Dispositivos", DevicesPanel, "devices"),
            ("Battery Monitor", BatteryPanel, "battery"), ("Áudio", AudioPanel, "equalizer"),
            ("Microfone", MicPanel, "microphone"), ("Rotas", RoutesPanel, "routes"),
            ("Configurações", SettingsPanel, "settings"), ("Audio Mixer", MixerPanel, "mixer"),
            ("Meus Perfis", ProfilesPanel, "profiles"), ("Smart Voice", SmartVoicePanel, "smart-voice")
        };
        foreach (var size in sizes)
        {
            Width = size.Width;
            Height = size.Height;
            foreach (var (page, panel, id) in pages)
            {
                Navigate(page);
                UpdateLayout();
                PremiumShell.Measure(size);
                PremiumShell.Arrange(new Rect(size));
                if (Math.Abs(PremiumShell.ActualWidth - size.Width) > 1 || Math.Abs(PremiumShell.ActualHeight - size.Height) > 1)
                    throw new InvalidOperationException($"WPF did not arrange the requested viewport {size}.");
                if (size.Width >= 1366 && (id == "dashboard" || size.Width == 1920))
                    CapturePremiumPage(PremiumShell, $"{id}-{size.Width:0}x{size.Height:0}");
                // ScrollViewer.ViewportWidth synchronizes through LayoutUpdated. The arranged presenter
                // gives the usable width immediately after the detached-size layout pass.
                var viewport = MainScroll.Template.FindName("PART_ScrollContentPresenter", MainScroll) as FrameworkElement;
                var viewportWidth = viewport?.ActualWidth ?? MainScroll.ActualWidth;
                if (!panel.IsVisible || panel.ActualWidth <= 0 || panel.ActualWidth > viewportWidth + 1)
                    throw new InvalidOperationException($"Layout of {page} at {size}: panel {panel.ActualWidth}, viewport {viewportWidth}, visible {panel.IsVisible}.");
            }
        }

        VerifyPremiumShell();
        VerifyHeadsetPreview();
        Navigate("Áudio");
        UpdateLayout();
        if (VolumeSlider.Template.FindName("PART_Track", VolumeSlider) is not System.Windows.Controls.Primitives.Track ||
            OutputDevices.Template.FindName("PART_Popup", OutputDevices) is not System.Windows.Controls.Primitives.Popup)
            throw new InvalidOperationException("The slider or selector template is missing a required part.");

        Navigate("Rotas");
        UpdateLayout();
        for (var i = 0; i < RouteMode.Items.Count; i++)
        {
            RouteMode.SelectedIndex = i;
            if (string.IsNullOrWhiteSpace(RouteHelp.Text))
                throw new InvalidOperationException($"Missing route help for mode {i}.");
        }

        EnglishToggle.IsChecked = true;
        ApplyPreferences();
        if (PageTitle.Text != "Routes" || RouteHelp.Text.Length == 0)
            throw new InvalidOperationException("Route language resources did not update.");
    }

    private void VerifyHeadsetPreview()
    {
        var headset = HeadsetCatalog.BuiltInModels[0];
        var palette = HeadsetCatalog.BuiltInColors[0];
        var originalName = HeadsetName.Text;
        HeadsetName.Text = headset.Name + " (prévia de teste)";
        HeadsetModelStatus.Text = "Modelo 3D de teste";
        HeadsetPlaceholder.Visibility = Visibility.Collapsed;
        HeadsetOrbitHelp.Visibility = Visibility.Visible;
        HeadsetVisual.Visibility = Visibility.Visible;
        HeadsetVisual.ShowModel(headset.Variant, palette);
        if (!HeadsetVisual.HasModel || HeadsetVisual.PartCount != 5 ||
            HeadsetGeometry.For(headset.Variant).Values.Any(mesh => !mesh.IsFrozen || mesh.TriangleIndices.Count < 3))
            throw new InvalidOperationException("The headset scene did not contain frozen, renderable parts.");
        var yaw = HeadsetVisual.Heading;
        HeadsetVisual.Orbit(65, 12);
        if (HeadsetVisual.Heading == yaw) throw new InvalidOperationException("The headset camera did not rotate.");
        HeadsetVisual.ResetView();
        if (HeadsetVisual.Heading != yaw) throw new InvalidOperationException("The headset camera did not reset.");
        var size = new Size(1366, 768);
        PremiumShell.Measure(size);
        PremiumShell.Arrange(new Rect(size));
        if (!HeadsetVisual.IncludesFullHeight) throw new InvalidOperationException("The headset viewport clips the top or bottom of the model.");
        CapturePremiumPage(PremiumShell, "headset-h510-3d-preview");
        HeadsetVisual.Orbit(105, 2);
        HeadsetVisual.ShowModel(headset.Variant, HeadsetCatalog.BuiltInColors[2]);
        CapturePremiumPage(PremiumShell, "headset-h510-3d-rotated");
        HeadsetVisual.ResetView();
        HeadsetName.Text = originalName;
        RefreshHeadsetVisual();
    }

    private void CapturePremiumPage(FrameworkElement element, string name)
    {
        var destination = Environment.GetEnvironmentVariable("ZEUS_UI_SMOKE_CAPTURES");
        if (string.IsNullOrWhiteSpace(destination)) return;
        Directory.CreateDirectory(destination);
        var dpi = VisualTreeHelper.GetDpi(element);
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(element.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var backdrop = new DrawingVisual();
        using (var drawing = backdrop.RenderOpen())
        {
            var area = new Rect(element.RenderSize);
            drawing.DrawRectangle(Background, null, area);
            var client = new VisualBrush(element)
            {
                Viewbox = area,
                ViewboxUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.None,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top
            };
            drawing.DrawRectangle(client, null, area);
        }
        bitmap.Render(backdrop);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(destination, name + ".png"));
        encoder.Save(file);
    }

    private void VerifyDialog(string title, RoutedEventHandler open, string? capture = null)
    {
        Exception? issue = null;
        var visited = false;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, () =>
        {
            var popup = Application.Current.Windows.OfType<Window>().FirstOrDefault(window => window.Title == title);
            if (popup is null) { issue = new InvalidOperationException($"{title} did not open."); return; }
            visited = true;
            if (popup.Icon is null || popup.Content is not FrameworkElement content || content.ActualHeight <= 0)
                issue = new InvalidOperationException($"{title} did not render its content and icon.");
            try
            {
                if (capture is not null && popup.Content is FrameworkElement view) CapturePremiumPage(view, capture);
            }
            catch (Exception error) { issue = error; }
            finally { popup.Close(); }
        });
        open(this, new RoutedEventArgs());
        if (issue is not null) throw issue;
        if (!visited) throw new InvalidOperationException($"{title} did not enter its modal loop.");
    }
}
