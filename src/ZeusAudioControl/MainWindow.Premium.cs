using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NAudio.CoreAudioApi;

namespace ZeusAudioControl;

public partial class MainWindow
{
    private bool _dashboardRefreshBusy;
    private MMDevice? _formattedOutput, _formattedInput;
    private readonly CancellationTokenSource _premiumLifetime = new();

    private void ToggleNavigation_Click(object sender, RoutedEventArgs e)
    {
        var compact = NavCollapsed.IsChecked == true;
        Sidebar.Width = compact ? 62 : 228;
        OfficialLogo.Width = compact ? 38 : 132;
        OfficialLogo.Height = compact ? 38 : 120;
        NavCollapsed.Content = compact ? "›" : "‹";
    }

    private void UpdatePremiumNavigation()
    {
        PageTitle.Text = _page switch { "Visão geral" => "Dashboard", "Áudio" => L("Equalizador", "Equalizer"), _ => T(_page) };
        PageDescription.Text = _page switch
        {
            "Visão geral" => L("Visão geral do seu áudio, dispositivos e desempenho", "Audio, devices and performance at a glance"),
            "Áudio" => L("Ajuste o ganho real das dez bandas do ZEUS", "Adjust the gain of the ten ZEUS bands"),
            "Audio Mixer" => L("Controle das sessões ativas na saída selecionada", "Control active sessions on the selected output"),
            "Smart Voice" => L("Presets e processamento de voz compartilhado", "Voice presets and shared processing"),
            "Meus Perfis" => L("Biblioteca local de equalização e voz", "Local voice and EQ library"),
            "Dispositivos" => L("Selecione os endpoints de áudio do Windows", "Select Windows audio endpoints"),
            "Battery Monitor" => L("Leitura de bateria e compatibilidade", "Battery readings and compatibility"),
            _ => ""
        };
        GuideSummary.Text = L("Primeira configuração · o ZEUS monta tudo pra ti em 5 passos.", "First setup · ZEUS sets everything up in 5 steps.");
        OpenGuide.Content = L("Configurar comigo", "Set up with me");
        DismissGuide.Content = L("Dispensar", "Dismiss");
        foreach (var group in NavigationItems.Children.OfType<TextBlock>())
            group.Text = T(group.Uid);
        foreach (var button in NavigationItems.Children.OfType<Button>())
        {
            if (!string.IsNullOrWhiteSpace(button.Uid) && button.Content is StackPanel content &&
                content.Children.OfType<TextBlock>().LastOrDefault() is { } title)
            {
                var label = T(button.Uid);
                button.ToolTip = label;
                AutomationProperties.SetName(button, label);
                title.Text = label;
            }
            if (Equals(button.Tag, _page))
            {
                button.SetResourceReference(BackgroundProperty, "ActiveSurface");
                button.SetResourceReference(BorderBrushProperty, "Accent");
            }
            else
            {
                button.ClearValue(BackgroundProperty);
                button.ClearValue(BorderBrushProperty);
            }
        }
    }

    private void InitializePremiumPages()
    {
        PaintEqCurve();
        DashboardMixer.Children.Add(BuildMixerPanel(compact: true));
        AddSettingsBackups();
        PageAction(SettingsPanel, L("Refazer configuração guiada", "Redo guided setup"), SetupWizard_Click);
        FirstRunGuide.Visibility = !_intelligence.SetupGuideDismissed && Environment.GetEnvironmentVariable("ZEUS_UI_SMOKE_PROFILE") is null
            ? Visibility.Visible : Visibility.Collapsed;

        AddSelector(DevicesPanel, OutputDevices, L("Saída de áudio", "Audio output"), Audio_Click);
        AddSelector(DevicesPanel, InputDevices, L("Microfone", "Microphone"), Microphone_Click);
        PageAction(DevicesPanel, L("Atualizar dispositivos", "Refresh devices"), Refresh_Click);
        PageAction(DevicesPanel, L("Configurar rotas virtuais", "Configure virtual routes"), Routes_Click);
        PageAction(DevicesPanel, L("Salvar seleção", "Save selection"), Save_Click);

        var battery = new TextBlock { TextWrapping = TextWrapping.Wrap };
        battery.SetBinding(TextBlock.TextProperty, new Binding(nameof(TextBlock.Text)) { Source = DashboardBattery, Mode = BindingMode.OneWay });
        BatteryPanel.Children.Add(battery);
        var paired = new ComboBox { DisplayMemberPath = nameof(BatteryDevice.Name), Margin = new Thickness(0, 6, 0, 8) };
        AutomationProperties.SetName(paired, L("Dispositivos Bluetooth LE pareados", "Paired Bluetooth LE devices"));
        BatteryPanel.Children.Add(paired);
        var buttons = new WrapPanel();
        BatteryPanel.Children.Add(buttons);
        PageAction(buttons, L("Listar dispositivos BLE", "List BLE devices"), async (source, _) =>
        {
            var button = (Button)source;
            button.IsEnabled = false;
            try
            {
                var devices = await PairedBatteryDevices(_premiumLifetime.Token);
                if (_closing) return;
                paired.ItemsSource = devices;
                paired.SelectedItem = devices.FirstOrDefault(device => device.Id == _intelligence.BatteryId);
                if (devices.Length == 0) DashboardBattery.Text = L("Nenhum dispositivo BLE pareado disponível.", "No paired BLE devices available.");
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                if (!_closing) DashboardBattery.Text = L("Não foi possível listar dispositivos BLE.", "Could not list BLE devices.");
            }
            finally { button.IsEnabled = true; }
        });
        PageAction(buttons, L("Ler bateria", "Read battery"), async (source, _) =>
        {
            if (paired.SelectedItem is BatteryDevice device)
            {
                _intelligence.BatteryId = device.Id;
                SaveIntelligence();
            }
            var button = (Button)source;
            button.IsEnabled = false;
            try { await ShowBatteryStatus(DashboardBattery, _premiumLifetime.Token); }
            finally { button.IsEnabled = true; }
        });
        PageAction(buttons, "H510-PRO · USB/HID", H510Diagnostics_Click);
        BatteryPanel.Children.Add(new TextBlock
        {
            Text = L("H510-PRO Wireless (040B:0897, 0x002A, HID 0xF100) · protocolo de bateria ainda não identificado.",
                "H510-PRO Wireless (040B:0897, 0x002A, HID 0xF100) · battery protocol not yet identified."),
            TextWrapping = TextWrapping.Wrap
        });
        Closed += (_, _) => _premiumLifetime.Cancel();
        UpdatePremiumNavigation();
        Loaded += async (_, _) => await RefreshDashboardBattery();
    }

    private void AddSettingsBackups()
    {
        var data = Path.GetDirectoryName(_settingsPath)!;
        var group = new StackPanel();
        group.Children.Add(new TextBlock { Text = L("Backup local dos dados do ZEUS", "Local backup of ZEUS data"), FontWeight = FontWeights.SemiBold });
        var actions = new WrapPanel();
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        group.Children.Add(actions);
        group.Children.Add(status);
        SettingsPanel.Children.Add(new Border { Style = (Style)FindResource("Card"), Child = group });

        PageAction(actions, L("Criar backup", "Create backup"), async (_, _) =>
        {
            var folder = new OpenFolderDialog { Title = L("Escolha onde salvar o backup", "Choose where to save the backup") };
            if (folder.ShowDialog(this) != true) return;
            var destination = Path.Combine(folder.FolderName, "ZEUS-Backup-" + Guid.NewGuid().ToString("N"));
            actions.IsEnabled = false;
            try
            {
                PersistIfChanged();
                if (_intelligenceDirty) SaveIntelligence();
                await UpdateFiles.Backup(null, data, destination, _premiumLifetime.Token);
                status.Text = L($"Backup criado em {destination}", $"Backup created in {destination}");
                Process.Start(new ProcessStartInfo(destination) { UseShellExecute = true });
            }
            catch (Exception error) when (error is not OutOfMemoryException) { if (!_closing) status.Text = error.Message; }
            finally { actions.IsEnabled = true; }
        });

        PageAction(actions, L("Preparar restauração", "Prepare restore"), async (_, _) =>
        {
            var folder = new OpenFolderDialog { Title = L("Selecione a pasta de backup", "Select the backup folder") };
            if (folder.ShowDialog(this) != true) return;
            var destination = Path.Combine(data, "Recovered-" + Guid.NewGuid().ToString("N"));
            actions.IsEnabled = false;
            try
            {
                await UpdateFiles.Recover(folder.FolderName, destination, _premiumLifetime.Token, includeExecutable: false);
                status.Text = L($"Cópia verificada em {destination}. Feche o ZEUS pela bandeja antes de copiar os arquivos para {data}.",
                    $"Verified copy in {destination}. Exit ZEUS from the tray before copying the files into {data}.");
                Process.Start(new ProcessStartInfo(destination) { UseShellExecute = true });
            }
            catch (Exception error) when (error is not OutOfMemoryException) { if (!_closing) status.Text = error.Message; }
            finally { actions.IsEnabled = true; }
        });
    }

    private void AddSelector(Panel panel, ComboBox source, string title, RoutedEventHandler details)
    {
        var group = new StackPanel();
        group.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold });
        var selector = new ComboBox { DisplayMemberPath = source.DisplayMemberPath, Margin = new Thickness(0, 4, 0, 8) };
        AutomationProperties.SetName(selector, title);
        selector.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(ItemsControl.ItemsSource)) { Source = source });
        selector.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedItemProperty,
            new Binding(nameof(ComboBox.SelectedItem)) { Source = source, Mode = BindingMode.TwoWay });
        group.Children.Add(selector);
        PageAction(group, L("Controles do dispositivo", "Device controls"), details);
        panel.Children.Add(new Border { Style = (Style)FindResource("Card"), Child = group });
    }

    // Bateria automática do fone selecionado (Bluetooth clássico/BLE);
    // a seleção manual BLE continua na página Battery Monitor.
    private async Task RefreshDashboardBattery()
    {
        if (_dashboardRefreshBusy || _closing || !OverviewPanel.IsVisible) return;
        _dashboardRefreshBusy = true;
        try { await RefreshHeadsetBattery(); }
        finally { _dashboardRefreshBusy = false; }
    }

    private void DevicesPage_Click(object sender, RoutedEventArgs e) => Navigate("Dispositivos");
    private void BatteryPage_Click(object sender, RoutedEventArgs e) => Navigate("Battery Monitor");

    private void DismissSetupGuide_Click(object sender, RoutedEventArgs e)
    {
        FirstRunGuide.Visibility = Visibility.Collapsed;
        _intelligence.SetupGuideDismissed = true;
        SaveIntelligence();
    }

    private void Help_Click(object sender, RoutedEventArgs e)
    {
        var (window, body) = BrandWindow(L("Ajuda e suporte", "Help and support"));
        body.Children.Add(new TextBlock { Text = L("Escolha a saída e o microfone em Dispositivos. Ajuste os apps no Mixer. Para usar DSP em outros aplicativos, configure uma rota WASAPI e selecione a entrada ou saída virtual no aplicativo de destino.",
            "Select the output and microphone under Devices. Adjust apps in the Mixer. To use DSP in other applications, configure a WASAPI route and select the virtual endpoint in the target application."), TextWrapping = TextWrapping.Wrap });
        PageAction(body, L("Dispositivos", "Devices"), (_, _) => { window.Close(); Navigate("Dispositivos"); });
        PageAction(body, L("Rotas virtuais", "Virtual routes"), (_, _) => { window.Close(); Navigate("Rotas"); });
        PageAction(body, "Audio Doctor", AudioDoctor_Click);
        window.ShowDialog();
    }

    private void AboutSummary_Click(object sender, RoutedEventArgs e)
    {
        var (window, body) = BrandWindow(L("Sobre o ZEUS", "About ZEUS"));
        body.Children.Add(new TextBlock { Text = "ZEUS Audio Control · Beta 0.12", FontWeight = FontWeights.SemiBold });
        body.Children.Add(new TextBlock { Text = L("Controle de áudio e processamento para Windows · Licença MIT", "Windows audio control and processing · MIT License"), TextWrapping = TextWrapping.Wrap });
        body.Children.Add(new TextBlock { Text = L("A rota de microfone usa o VB-CABLE, da VB-Audio (www.vb-cable.com) — donationware: se for útil, apoie o autor com uma doação.", "The microphone route uses VB-CABLE by VB-Audio (www.vb-cable.com) — donationware: if it helps you, support the author with a donation."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        var donate = new Button
        {
            Content = L("Doar para a VB-Audio", "Donate to VB-Audio"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0)
        };
        donate.Click += (_, _) =>
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://vb-audio.com/Cable/") { UseShellExecute = true }); }
            catch (Exception error) { MessageBox.Show(window, error.Message, window.Title); }
        };
        body.Children.Add(donate);
        window.ShowDialog();
    }

    private void RefreshPremiumDashboard()
    {
        if (!OverviewPanel.IsVisible || WindowState == WindowState.Minimized) return;
        if (!ReferenceEquals(_formattedOutput, _output) || DashboardOutputFormat.Text.Length == 0)
        {
            DashboardOutputFormat.Text = EndpointFormat(_output);
            _formattedOutput = _output;
        }
        if (!ReferenceEquals(_formattedInput, _input) || DashboardInputFormat.Text.Length == 0)
        {
            DashboardInputFormat.Text = EndpointFormat(_input);
            _formattedInput = _input;
        }
        DashboardVolume.IsEnabled = _output is not null;
        DashboardMicrophone.IsEnabled = _input is not null;
        if (_ticks % 420 == 0) _ = RefreshDashboardBattery();
    }

    private string EndpointFormat(MMDevice? device)
    {
        if (device is null) return L("Dispositivo desconectado", "Device disconnected");
        try
        {
            using var audio = device.AudioClient;
            var format = audio.MixFormat;
            return $"{format.SampleRate:N0} Hz · {format.BitsPerSample} bits · {format.Channels} ch";
        }
        catch (System.Runtime.InteropServices.COMException) { return L("Formato indisponível", "Format unavailable"); }
    }

    private void VerifyPremiumShell()
    {
        var stored = System.IO.Path.Combine(ProfilesDirectory, "Compatibilidade.json");
        if (System.IO.File.Exists(stored))
        {
            var profile = ExportedProfile.Load(stored);
            var previous = CurrentStudio();
            ApplyStudio(profile.Voice);
            if (NoiseReduction.Value != 18 || profile.Equalizer is not null)
                throw new InvalidOperationException("The legacy voice profile did not restore 18% suppression.");
            ApplyStudio(previous);
        }
        var oldEq = CurrentEq();
        var oldProfile = _eqProfile;
        EqPreset_Click(new Button { Tag = "fps" }, new RoutedEventArgs());
        if (_eqProfile != "fps" || !CurrentEq().SequenceEqual(GamingRules.Preset("fps")))
            throw new InvalidOperationException("The dashboard preset did not update the existing equalizer.");
        ApplyEq(oldEq);
        _eqProfile = oldProfile;
        Navigate("Visão geral");
        UpdateLayout();
        var buttons = NavigationItems.Children.OfType<Button>().ToArray();
        if (buttons.Any(button => string.IsNullOrWhiteSpace(AutomationProperties.GetName(button)) ||
            string.IsNullOrWhiteSpace(button.ToolTip?.ToString())))
            throw new InvalidOperationException("A navigation item lost its accessible name or tooltip.");
        var dashboard = buttons.Single(button => Equals(button.Tag, "Visão geral"));
        if (PageTitle.Text != "Dashboard" || dashboard.Background != FindResource("ActiveSurface") ||
            DashboardMixer.Children.Count != 1 || DashboardEq.ActualHeight <= 0)
            throw new InvalidOperationException("The dashboard, page selection or mixer preview did not render.");
        if (HeadsetName.Text.Length == 0 || HeadsetBattery.Text.Length == 0)
            throw new InvalidOperationException("The headset card did not render on the dashboard.");
        // Ordem 0.13.4: hero Bem-vindo/saida/mic, Tema/Cor, assistente,
        // update, modos. Modos presentes, nao mais no topo.
        if (_homeModeButtons.Count != HomeModes.All.Length ||
            _jogarOptionButtons.Count != HomeModes.JogarOptions.Length || _homeStatus is null ||
            OverviewPanel.Children[0] is not Grid ||
            OverviewPanel.Children[1] is not Border ||
            OverviewPanel.Children.IndexOf(FirstRunGuide) < 2 ||
            OverviewPanel.Children.IndexOf(UpdateBanner) < OverviewPanel.Children.IndexOf(FirstRunGuide))
            throw new InvalidOperationException("The dashboard order (hero, theme, guide, update, modes) did not render.");
        NavCollapsed.IsChecked = true;
        ToggleNavigation_Click(NavCollapsed, new RoutedEventArgs());
        UpdateLayout();
        if (Sidebar.ActualWidth != 62 || dashboard.ToolTip is null)
            throw new InvalidOperationException("Collapsed navigation is missing its compact layout or label.");
        NavCollapsed.IsChecked = false;
        ToggleNavigation_Click(NavCollapsed, new RoutedEventArgs());
    }
}
