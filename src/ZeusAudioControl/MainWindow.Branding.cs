using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZeusAudioControl;

public partial class MainWindow
{
    // Imagem de marca nunca pode derrubar a abertura (bug 0.13.1: PNG RGB
    // sem alfa no .ico fez o decodificador do Windows rejeitar a imagem no
    // XAML e o app fechava antes de mostrar a janela). Decodifica ja aqui;
    // se falhar, volta null e a janela abre sem logo/icone.
    private static BitmapImage? BrandImage(string name)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri($"pack://application:,,,/{name}", UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) image.DecodePixelWidth = 256;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch { return null; }
    }

    private (Window Window, StackPanel Body) BrandWindow(string title)
    {
        var body = new StackPanel { Margin = new Thickness(20) };
        body.Children.Add(new Image
        {
            Source = BrandImage("ZEUS-Logo.png"), Width = 112, Height = 112, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12)
        });
        var window = new Window
        {
            Title = title, Icon = BrandImage("Zeus.ico"), Owner = this, ShowInTaskbar = false,
            Width = 410, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.FromRgb(15, 15, 18)), Foreground = Foreground,
            ResizeMode = ResizeMode.NoResize, FontFamily = FontFamily, FontSize = FontSize, Content = body
        };
        window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/ZeusAudioControl;component/Theme.xaml", UriKind.Absolute) });
        return (window, body);
    }

    private void QuickControl_Click(object sender, RoutedEventArgs e)
    {
        if (_quickControl is { } existing) { existing.Activate(); return; }
        if (!IsVisible) RestoreWindow();
        var (window, body) = BrandWindow("ZEUS Quick Control");
        foreach (var source in new[] { OverviewProfile, OverviewFilters })
        {
            var summary = new TextBlock { TextWrapping = TextWrapping.Wrap };
            summary.SetBinding(TextBlock.TextProperty, new Binding(nameof(TextBlock.Text)) { Source = source });
            body.Children.Add(summary);
        }
        AddVolume(L("Saída", "Output"), VolumeSlider, MuteToggle);
        AddVolume(L("Microfone", "Microphone"), MicSlider, MicMute);
        var routing = new Button { Content = L("Abrir rotas", "Open routes"), Margin = new Thickness(0, 10, 0, 0) };
        routing.Click += (_, _) => { window.Close(); Navigate("Rotas"); };
        var stop = new Button { Content = L("Parar todas as rotas", "Stop all routes"), IsEnabled = _routes.Count > 0 };
        stop.Click += (_, _) => { foreach (var active in _routes.Values) active.Audio.Stop(); stop.IsEnabled = false; };
        body.Children.Add(routing);
        body.Children.Add(stop);
        var mixer = new Button { Content = "ZEUS Audio Mixer" };
        mixer.Click += Mixer_Click;
        body.Children.Add(mixer);
        var gaming = new Button { Content = "ZEUS Gaming Mode" };
        gaming.Click += Gaming_Click;
        body.Children.Add(gaming);
        PageAction(body, "Smart Voice", (_, _) => { window.Close(); Navigate("Smart Voice"); });
        PageAction(body, L("Abrir painel principal", "Open dashboard"), (_, _) => { window.Close(); RestoreWindow(); Navigate("Visão geral"); });
        var presets = new WrapPanel();
        foreach (var (label, key) in new[] { ("Gaming FPS", "fps"), (L("Gaming Imersivo", "Gaming Immersive"), "immersive"), (L("Música", "Music"), "music"), (L("Filmes", "Movies"), "movie"), ("Flat", "flat") })
        {
            var preset = new Button { Content = label, Tag = key };
            preset.Click += EqPreset_Click;
            presets.Children.Add(preset);
        }
        body.Children.Add(presets);
        var battery = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var cancel = new CancellationTokenSource();
        body.Children.Add(battery);
        var batteryTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        bool batteryBusy = false;
        async Task RefreshBattery()
        {
            if (batteryBusy || !window.IsVisible) return;
            batteryBusy = true;
            try { await ShowBatteryStatus(battery, cancel.Token); }
            finally { batteryBusy = false; }
        }
        batteryTimer.Tick += async (_, _) => await RefreshBattery();
        window.Loaded += async (_, _) => { batteryTimer.Start(); await RefreshBattery(); };
        _quickControl = window;
        window.Closed += (_, _) => { batteryTimer.Stop(); cancel.Cancel(); _quickControl = null; };
        window.Topmost = _intelligence.FloatingPanel;
        if (_intelligence.FloatingPanel) window.Show();
        else window.ShowDialog();

        void AddVolume(string label, Slider source, CheckBox mute)
        {
            body.Children.Add(new TextBlock { Text = label });
            var level = new Slider { Minimum = source.Minimum, Maximum = source.Maximum };
            level.SetBinding(Slider.ValueProperty, new Binding(nameof(Slider.Value)) { Source = source, Mode = BindingMode.TwoWay });
            level.SetBinding(IsEnabledProperty, new Binding(nameof(IsEnabled)) { Source = source });
            body.Children.Add(level);
            var toggle = new CheckBox { Content = L("Silenciar", "Mute") };
            toggle.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(CheckBox.IsChecked)) { Source = mute, Mode = BindingMode.TwoWay });
            toggle.SetBinding(IsEnabledProperty, new Binding(nameof(IsEnabled)) { Source = mute });
            body.Children.Add(toggle);
        }
    }

    private void AboutZeus_Click(object sender, RoutedEventArgs e)
    {
        var (window, body) = BrandWindow(L("Atualizações do ZEUS", "ZEUS updates"));
        body.Children.Add(new TextBlock { Text = $"ZEUS Audio Control · Beta {InstalledDisplay} " + L("(versão instalada)", "(installed version)"), FontWeight = FontWeights.SemiBold });
        var releases = new Button
        {
            Content = L("Ver versões no GitHub (opcional)", "View releases on GitHub (optional)"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0)
        };
        releases.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://github.com/luissimoes0106-lab/zeus-audio-control/releases") { UseShellExecute = true });
            }
            catch (Exception error) { MessageBox.Show(window, error.Message, window.Title); }
        };
        var updates = new Button
        {
            Content = L("Verificar e atualizar (1 clique)", "Check and update (one click)"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0)
        };
        updates.Click += (_, _) => ShowUpdates(window, releases.RaiseEvent);
        body.Children.Add(updates);
        releases.Margin = new Thickness(0, 8, 0, 0);
        releases.Opacity = 0.75;
        body.Children.Add(releases);
        window.ShowDialog();
    }
    private void ShowUpdates(Window owner, Action<RoutedEventArgs> openReleases)
    {
        var (window, body) = BrandWindow(L("Atualizações do ZEUS", "ZEUS updates"));
        window.Owner = owner;
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L("Consultando versões públicas…", "Checking public releases…") };
        body.Children.Add(status);
        var auto = new CheckBox
        {
            Content = L("Verificar automaticamente ao abrir o ZEUS", "Check automatically when ZEUS opens"),
            IsChecked = AutoUpdateEnabled, Margin = new Thickness(0, 10, 0, 0)
        };
        auto.Click += (_, _) => AutoUpdateEnabled = auto.IsChecked == true;
        body.Children.Add(auto);
        var download = new Button { IsEnabled = false, Content = L("Atualizar agora (1 clique)", "Update now (one click)"), Margin = new Thickness(0, 10, 0, 0), FontWeight = FontWeights.SemiBold };
        var open = new Button { Content = L("Abrir GitHub Releases (opcional)", "Open GitHub Releases (optional)"), Opacity = 0.75 };
        open.Click += (_, _) => openReleases(new RoutedEventArgs(Button.ClickEvent));
        var recover = new Button { Content = L("Recuperar cópia anterior", "Recover previous copy") };
        body.Children.Add(download);
        body.Children.Add(recover);
        body.Children.Add(open);
        var updateRoot = Path.Combine(Path.GetDirectoryName(_settingsPath)!, "Updates");
        var cancellation = new CancellationTokenSource();
        UpdateCheck.Release? release = null;
        download.Click += async (_, _) =>
        {
            if (release is null) return;
            download.IsEnabled = recover.IsEnabled = false;
            await DownloadAndInstallUpdate(release, message => status.Text = message);
            download.IsEnabled = release?.CanInstall == true; recover.IsEnabled = true;
        };
        recover.Click += async (_, _) =>
        {
            var picker = new Microsoft.Win32.OpenFolderDialog
            {
                Title = L("Selecione a pasta Backup", "Select the Backup folder"),
                InitialDirectory = Directory.Exists(updateRoot) ? updateRoot : ""
            };
            if (picker.ShowDialog(window) != true) return;
            download.IsEnabled = recover.IsEnabled = false;
            try
            {
                var destination = Path.Combine(updateRoot, "Recovered-" + Guid.NewGuid().ToString("N"));
                await Task.Run(() => UpdateFiles.Recover(picker.FolderName, destination, cancellation.Token), cancellation.Token);
                status.Text = L("Cópia verificada recuperada em pasta separada.", "Verified copy recovered to a separate folder.");
                Process.Start(new ProcessStartInfo(destination) { UseShellExecute = true });
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                if (!cancellation.IsCancellationRequested) status.Text = error.Message;
            }
            finally { download.IsEnabled = release?.CanInstall == true; recover.IsEnabled = true; }
        };
        window.Loaded += async (_, _) =>
        {
            try
            {
                var (newer, latest) = await FetchReleaseInfo(cancellation.Token);
                release = newer;
                _availableUpdate = release;
                download.IsEnabled = release?.CanInstall == true;
                if (release is not null)
                {
                    download.Content = L($"Atualizar pra Beta {release.DisplayVersion} (1 clique)",
                                         $"Update to Beta {release.DisplayVersion} (one click)");
                    status.Text = DescribeUpdate(release);
                }
                else
                {
                    status.Text = latest is not null
                        ? L($"Você já está na versão mais recente publicada: Beta {InstalledDisplay} instalada, Beta {latest.DisplayVersion} é a última no GitHub. Nada pra atualizar — não precisa abrir página nenhuma.",
                            $"You are already on the latest published version: Beta {InstalledDisplay} installed, Beta {latest.DisplayVersion} is the latest on GitHub. Nothing to update — no page to open.")
                        : L($"Beta {InstalledDisplay} instalada. Nenhuma versão pública encontrada no GitHub ainda.",
                            $"Beta {InstalledDisplay} installed. No public version found on GitHub yet.");
                }
            }
            catch (Exception error) when (error is System.Net.Http.HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
            {
                status.Text = L("Não foi possível consultar o GitHub. Tente novamente com acesso à internet.",
                    "Could not check GitHub. Try again with an internet connection.");
            }
        };
        window.Closed += (_, _) => cancellation.Cancel();
        window.ShowDialog();
    }
}
