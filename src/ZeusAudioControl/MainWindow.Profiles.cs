using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZeusAudioControl;

public partial class MainWindow
{
    private readonly (string Name, string Id)[] _voicePresets =
    [
        ("WhatsApp — Voz equilibrada", "whatsapp"), ("Google Meet — Comunicação", "meet"),
        ("OBS Studio — Gravação", "obs"), ("Discord — Comunicação", "discord"), ("Gaming Voice", "gaming"), ("Personalizado", "custom")
    ];
    private string? _activeVoicePreset;
    private bool _voicePollBusy;
    private int _voiceRevision;
    private TextBlock? _smartStatus, _smartMeter;
    private ProgressBar? _smartInputLevel, _smartOutputLevel;
    private SignalHistory? _smartHistory;
    private string ProfilesDirectory => Path.Combine(Path.GetDirectoryName(_settingsPath)!, "Profiles");

    private void MixerPage_Click(object sender, RoutedEventArgs e) => Navigate("Audio Mixer");
    private void ProfilesPage_Click(object sender, RoutedEventArgs e) => Navigate("Meus Perfis");
    private void SmartVoice_Click(object sender, RoutedEventArgs e) => Navigate("Smart Voice");

    private void BuildManagedPages()
    {
        BuildHomeModes();
        MixerPanel.Children.Add(BuildMixerPanel());
        BuildProfilesPage();
        BuildVoicePage();
    }

    private Button PageAction(Panel panel, string label, RoutedEventHandler action)
    {
        var button = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += action;
        panel.Children.Add(button);
        return button;
    }

    private void BuildProfilesPage()
    {
        var library = new StackPanel();
        ProfilesPanel.Children.Add(new Border { Style = (Style)FindResource("Card"), Child = library });
        library.Children.Add(new TextBlock
        {
            Text = L("Carregue um perfil, edite os controles de Áudio e Microfone e salve sobre a seleção. Para criar, digite um novo nome.",
                "Load a profile, edit Audio and Microphone controls, and save over the selection. Enter a new name to create a profile."),
            TextWrapping = TextWrapping.Wrap
        });
        var names = new ListBox { MinHeight = 118, MaxHeight = 228, Background = (Brush)FindResource("ChartSurface"), Foreground = (Brush)FindResource("Primary"), DisplayMemberPath = nameof(ProfileTile.Label) };
        var name = new TextBox { MaxLength = 70 };
        var results = new TextBlock { TextWrapping = TextWrapping.Wrap };
        library.Children.Add(names);
        library.Children.Add(new TextBlock { Text = L("Nome do perfil", "Profile name"), Margin = new Thickness(0, 8, 0, 2) });
        System.Windows.Automation.AutomationProperties.SetName(name, L("Nome do perfil", "Profile name"));
        library.Children.Add(name);
        var actions = new WrapPanel();
        library.Children.Add(actions);
        library.Children.Add(results);
        void Refresh(string? selected = null)
        {
            var favorites = _intelligence.FavoriteProfiles.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var tiles = Directory.Exists(ProfilesDirectory)
                ? Directory.EnumerateFiles(ProfilesDirectory, "*.json").Select(file => Path.GetFileNameWithoutExtension(file))
                    .Select(title => new ProfileTile(title, favorites.Contains(title)))
                    .OrderByDescending(tile => tile.Favorite).ThenBy(tile => tile.Title, StringComparer.CurrentCultureIgnoreCase).ToArray()
                : [];
            names.ItemsSource = tiles;
            names.SelectedItem = tiles.FirstOrDefault(tile => string.Equals(tile.Title, selected, StringComparison.OrdinalIgnoreCase));
        }
        names.SelectionChanged += (_, _) => { if (names.SelectedItem is ProfileTile tile) name.Text = tile.Title; };
        PageAction(actions, L("Salvar perfil atual", "Save current profile"), (_, _) =>
        {
            try
            {
                var title = name.Text.Trim();
                if (!ValidProfileName(title)) throw new InvalidDataException(L("Escolha um nome válido para o perfil.", "Choose a valid profile name."));
                var file = Path.Combine(ProfilesDirectory, title + ".json");
                if (File.Exists(file) && MessageBox.Show(this, L("Sobrescrever este perfil?", "Overwrite this profile?"),
                        "ZEUS", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                ProfileFile.Write(file, new ExportedProfile(1, CurrentStudio(), CurrentEq()));
                Refresh(title);
                results.Text = L("Perfil salvo.", "Profile saved.");
            }
            catch (Exception error) { results.Text = error.Message; }
        });
        PageAction(actions, L("Carregar selecionado", "Load selected"), (_, _) =>
        {
            try
            {
                if (names.SelectedItem is not ProfileTile tile || !ValidProfileName(tile.Title)) return;
                var profile = ExportedProfile.Load(ProfilePath(tile.Title));
                ApplyStudio(profile.Voice);
                if (profile.Equalizer is { } eq) ApplyEq(eq);
                _voiceProfile = _eqProfile = "custom";
                UpdatePlaybackEq();
                RefreshVoiceRoutes();
                UpdateDashboard();
                PersistIfChanged();
                results.Text = L("Perfil carregado.", "Profile loaded.");
            }
            catch (Exception error) { results.Text = error.Message; }
        });
        void EditSelected(string label, Action<ProfileTile> action) => PageAction(actions, label, (_, _) =>
        {
            if (names.SelectedItem is not ProfileTile tile || !ValidProfileName(tile.Title)) return;
            try { action(tile); }
            catch (Exception error) { results.Text = error.Message; }
        });

        string TargetName()
        {
            var title = name.Text.Trim();
            if (!ValidProfileName(title)) throw new InvalidDataException(L("Escolha um nome válido para o perfil.", "Choose a valid profile name."));
            return title;
        }

        EditSelected(L("Duplicar", "Duplicate"), tile =>
        {
            var title = TargetName();
            File.Copy(ProfilePath(tile.Title), ProfilePath(title), overwrite: false);
            Refresh(title);
        });
        EditSelected(L("Renomear", "Rename"), tile =>
        {
            var title = TargetName();
            var source = ProfilePath(tile.Title);
            var destination = ProfilePath(title);
            if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase)) return;
            File.Move(source, destination);
            for (var i = 0; i < _intelligence.Profiles.Count; i++)
            {
                var rule = _intelligence.Profiles[i];
                if (string.Equals(rule.File, source, StringComparison.OrdinalIgnoreCase))
                    _intelligence.Profiles[i] = rule with { File = destination };
            }
            if (_intelligence.FavoriteProfiles.RemoveAll(item => string.Equals(item, tile.Title, StringComparison.OrdinalIgnoreCase)) > 0)
                _intelligence.FavoriteProfiles.Add(title);
            ResetAutomaticProfile();
            SaveIntelligence();
            Refresh(title);
        });
        EditSelected(L("Excluir", "Delete"), tile =>
        {
            if (MessageBox.Show(this, L($"Excluir o perfil {tile.Title}?", $"Delete profile {tile.Title}?"), "ZEUS",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            var file = ProfilePath(tile.Title);
            File.Delete(file);
            _intelligence.Profiles.RemoveAll(rule => string.Equals(rule.File, file, StringComparison.OrdinalIgnoreCase));
            _intelligence.FavoriteProfiles.RemoveAll(item => string.Equals(item, tile.Title, StringComparison.OrdinalIgnoreCase));
            ResetAutomaticProfile();
            SaveIntelligence();
            name.Clear();
            Refresh();
        });
        EditSelected(L("Alternar favorito", "Toggle favorite"), tile =>
        {
            if (_intelligence.FavoriteProfiles.RemoveAll(item => string.Equals(item, tile.Title, StringComparison.OrdinalIgnoreCase)) == 0)
            {
                if (_intelligence.FavoriteProfiles.Count >= 100) throw new InvalidOperationException(L("Limite de favoritos atingido.", "Favorites limit reached."));
                _intelligence.FavoriteProfiles.Add(tile.Title);
            }
            SaveIntelligence();
            Refresh(tile.Title);
        });
        EditSelected(L("Associar a aplicativo", "Associate with app"), tile =>
        {
            var profile = ProfilePath(tile.Title);
            if (ExportedProfile.Load(profile).Equalizer is null)
                throw new InvalidDataException(L("Carregue e salve o perfil com EQ antes de associá-lo.", "Load and save the profile with EQ before associating it."));
            var app = new OpenFileDialog { Filter = "Windows executable|*.exe" };
            if (app.ShowDialog(this) != true) return;
            var executable = Path.GetFullPath(app.FileName);
            var existing = _intelligence.Profiles.FindIndex(rule => string.Equals(rule.Executable, executable, StringComparison.OrdinalIgnoreCase));
            if (existing < 0 && _intelligence.Profiles.Count >= 50) throw new InvalidOperationException(L("Limite de associações atingido.", "Association limit reached."));
            if (existing < 0) _intelligence.Profiles.Add(new AppProfile(executable, profile, 0));
            else _intelligence.Profiles[existing] = _intelligence.Profiles[existing] with { File = profile };
            ResetAutomaticProfile();
            PollForeground();
            SaveIntelligence();
            results.Text = L("Associação salva. A automação é opcional no Intelligence Pack.", "Association saved. Automation is optional in Intelligence Pack.");
        });
        EditSelected(L("Exportar selecionado", "Export selected"), tile =>
        {
            var export = new SaveFileDialog { Filter = "ZEUS profile|*.json", FileName = tile.Title };
            if (export.ShowDialog(this) == true) File.Copy(ProfilePath(tile.Title), export.FileName, overwrite: true);
        });
        PageAction(actions, L("Exportar atual", "Export current"), Export_Click);
        PageAction(actions, L("Importar para a biblioteca", "Import into library"), (_, _) =>
        {
            try
            {
                var import = new OpenFileDialog { Filter = "ZEUS profile|*.json" };
                if (import.ShowDialog(this) != true) return;
                ExportedProfile.Load(import.FileName);
                var title = Path.GetFileNameWithoutExtension(import.FileName);
                if (!ValidProfileName(title)) throw new InvalidDataException(L("O arquivo precisa de um nome válido.", "The file needs a valid name."));
                Directory.CreateDirectory(ProfilesDirectory);
                File.Copy(import.FileName, ProfilePath(title), overwrite: false);
                Refresh(title);
            }
            catch (Exception error) { results.Text = error.Message; }
        });
        PageAction(actions, L("Aplicar perfil de um arquivo", "Apply profile from file"), Import_Click);
        try { Refresh(); }
        catch (Exception error) { results.Text = error.Message; }
    }

    private string ProfilePath(string title) => Path.Combine(ProfilesDirectory, title + ".json");

    private sealed record ProfileTile(string Title, bool Favorite)
    {
        public string Label => Favorite ? "★  " + Title : Title;
    }

    private static bool ValidProfileName(string name)
    {
        if (name.Length is 0 or > 70 || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
        var prefix = name.Split('.')[0].Trim().ToUpperInvariant();
        return prefix is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") &&
            !(prefix.Length == 4 && (prefix.StartsWith("COM", StringComparison.Ordinal) ||
               prefix.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(prefix[3]));
    }

    private void BuildVoicePage()
    {
        var scope = new TextBlock
        {
            Text = L("Aplicativos que selecionam a mesma entrada virtual compartilham o processamento. A associação de maior prioridade entre os executáveis em execução controla a rota de microfone já iniciada.",
                "Apps using the same virtual input share processing. The highest-priority running association controls the microphone route you have already started."),
            TextWrapping = TextWrapping.Wrap
        };
        var selectedPreset = _voicePresets.FirstOrDefault(preset => preset.Id == _voiceProfile).Id ?? "custom";
        var presetButtons = new Dictionary<string, Button>();
        var presetGroup = new StackPanel();
        var workspace = new Grid();
        workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });
        workspace.ColumnDefinitions.Add(new ColumnDefinition());
        var controls = new StackPanel();
        Grid.SetColumn(controls, 1);
        workspace.Children.Add(new Border { Style = (Style)FindResource("Card"), Child = presetGroup, Margin = new Thickness(0, 0, 8, 10), Padding = new Thickness(10), VerticalAlignment = VerticalAlignment.Top });
        workspace.Children.Add(controls);
        SmartVoicePanel.Children.Add(workspace);
        presetGroup.Children.Add(new TextBlock { Text = L("Presets de voz", "Voice presets"), FontWeight = FontWeights.SemiBold });
        void UpdatePresetStyles()
        {
            foreach (var (key, card) in presetButtons)
                card.Style = (Style)FindResource(key == selectedPreset ? typeof(Button) : "SecondaryButton");
        }
        foreach (var (label, key) in _voicePresets)
        {
            var preset = PageAction(presetGroup, label.Split('—')[0].Trim(), (_, _) =>
            {
                var target = VoiceRules.Preset(key, CurrentStudio());
                if (_voiceProfile == "custom" && CurrentStudio() != target &&
                    !ConfirmReplaceCustomSettings(L("este preset de voz", "this voice preset")))
                    return;
                selectedPreset = key;
                ApplyStudio(target);
                _voiceProfile = key;
                RefreshVoiceRoutes();
                MarkSessionDirty();
                UpdateDashboard();
                PersistIfChanged();
                UpdatePresetStyles();
            });
            preset.HorizontalAlignment = HorizontalAlignment.Stretch;
            preset.HorizontalContentAlignment = HorizontalAlignment.Left;
            presetButtons.Add(key, preset);
        }
        UpdatePresetStyles();
        var actions = new WrapPanel();
        controls.Children.Add(actions);
        PageAction(actions, L("Editar controles de voz", "Edit voice controls"), (_, _) => Navigate("Microfone"));
        PageAction(actions, L("Calibração avançada", "Advanced calibration"), Calibration_Click);
        var visual = new StackPanel();
        _smartStatus = new TextBlock { TextWrapping = TextWrapping.Wrap };
        _smartMeter = new TextBlock { TextWrapping = TextWrapping.Wrap };
        _smartInputLevel = new ProgressBar { Height = 5, Maximum = 100 };
        _smartInputLevel.SetResourceReference(ProgressBar.ForegroundProperty, "Accent");
        _smartOutputLevel = new ProgressBar { Height = 5, Maximum = 100, Foreground = (Brush)FindResource("Signal") };
        _smartHistory = new SignalHistory { Height = 34, Foreground = (Brush)FindResource("Signal") };
        visual.Children.Add(_smartStatus);
        visual.Children.Add(_smartMeter);
        visual.Children.Add(new TextBlock { Text = L("Entrada da rota", "Route input") });
        visual.Children.Add(_smartInputLevel);
        visual.Children.Add(new TextBlock { Text = L("Saída da rota", "Route output"), Margin = new Thickness(0, 5, 0, 0) });
        visual.Children.Add(_smartOutputLevel);
        visual.Children.Add(_smartHistory);
        controls.Children.Add(new Border { Style = (Style)FindResource("Card"), Child = visual });

        var tuning = new StackPanel();
        BindVoiceSlider(tuning, NoiseReduction, L("Supressão adaptativa de ruído", "Adaptive noise suppression"), "{0:0}%");
        BindVoiceSlider(tuning, TestGain, L("Ganho do microfone no DSP", "DSP microphone gain"), "{0:0} dB");
        BindVoiceSlider(tuning, VoiceLimiter, L("Teto do limitador", "Limiter ceiling"), "{0:0}% FS");
        var switches = new WrapPanel();
        foreach (var setting in new[] { StudioEnabled, GamingVoiceAgc, GateEnabled, CompressorEnabled, VoiceShield })
        {
            var toggle = new CheckBox { Margin = new Thickness(0, 0, 14, 4) };
            toggle.SetBinding(ContentControl.ContentProperty, new Binding(nameof(ContentControl.Content)) { Source = setting });
            toggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(ToggleButton.IsChecked)) { Source = setting, Mode = BindingMode.TwoWay });
            toggle.Click += (_, _) => setting.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            switches.Children.Add(toggle);
        }
        tuning.Children.Add(switches);
        var comparison = new WrapPanel();
        PageAction(comparison, L("Comparação antes e depois", "Before and after comparison"), (_, _) => Navigate("Microfone"));
        PageAction(comparison, L("Restaurar voz padrão", "Restore default voice"), (_, _) =>
        {
            Preset_Click(new Button { Tag = "studio" }, new RoutedEventArgs());
            PersistIfChanged();
        });
        tuning.Children.Add(comparison);
        controls.Children.Add(new Border { Style = (Style)FindResource("Card"), Child = tuning });
        SmartVoicePanel.Children.Add(scope);
        var consent = new CheckBox
        {
            IsChecked = _intelligence.VoiceAutomation, Content = L("Autorizo detectar os executáveis associados quando a rota de voz estiver ativa.",
                "Allow detection of associated executables while the voice route is active.")
        };
        consent.Click += (_, _) =>
        {
            _intelligence.VoiceAutomation = consent.IsChecked == true;
            ResetVoiceAssociations();
        };
        SmartVoicePanel.Children.Add(consent);
        var entries = new ListBox { Height = 105, Background = System.Windows.Media.Brushes.Black, Foreground = System.Windows.Media.Brushes.White };
        SmartVoicePanel.Children.Add(entries);
        var priority = new TextBox { Width = 65, Text = "0", MaxLength = 4 };
        SmartVoicePanel.Children.Add(new TextBlock { Text = L("Prioridade (−100 a 100)", "Priority (−100 to 100)") });
        var editor = new WrapPanel { Children = { priority } };
        SmartVoicePanel.Children.Add(editor);
        void Reload() => entries.ItemsSource = _intelligence.VoiceAssociations.Select(item =>
            $"{Path.GetFileName(item.Executable)} · {item.Preset} · {item.Priority}").ToArray();
        PageAction(editor, L("Associar executável", "Associate executable"), (_, _) =>
        {
            if (!int.TryParse(priority.Text, out var rank) || rank is < -100 or > 100) return;
            var file = new OpenFileDialog { Filter = "Windows executable|*.exe" };
            if (file.ShowDialog(this) != true) return;
            var executable = Path.GetFullPath(file.FileName);
            var existing = _intelligence.VoiceAssociations.FindIndex(rule => string.Equals(rule.Executable, executable, StringComparison.OrdinalIgnoreCase));
            if (existing < 0 && _intelligence.VoiceAssociations.Count >= 30) return;
            var rule = new VoiceAssociation(executable, selectedPreset, rank);
            if (existing < 0) _intelligence.VoiceAssociations.Add(rule);
            else _intelligence.VoiceAssociations[existing] = rule;
            ResetVoiceAssociations();
            Reload();
        });
        PageAction(editor, L("Remover associação", "Remove association"), (_, _) =>
        {
            if (entries.SelectedIndex < 0) return;
            _intelligence.VoiceAssociations.RemoveAt(entries.SelectedIndex);
            ResetVoiceAssociations();
            Reload();
        });
        Reload();
        RefreshVoiceRoutes();
    }

    private static void BindVoiceSlider(Panel panel, Slider source, string label, string format)
    {
        var line = new DockPanel();
        var reading = new TextBlock();
        reading.SetBinding(TextBlock.TextProperty, new Binding(nameof(Slider.Value)) { Source = source, StringFormat = format });
        DockPanel.SetDock(reading, Dock.Right);
        line.Children.Add(reading);
        line.Children.Add(new TextBlock { Text = label });
        panel.Children.Add(line);
        var slider = new Slider { Minimum = source.Minimum, Maximum = source.Maximum, MaxWidth = double.PositiveInfinity };
        System.Windows.Automation.AutomationProperties.SetName(slider, label);
        slider.SetBinding(Slider.ValueProperty, new Binding(nameof(Slider.Value)) { Source = source, Mode = BindingMode.TwoWay });
        panel.Children.Add(slider);
    }

    private void ResetVoiceAssociations()
    {
        _voiceRevision++;
        _activeVoicePreset = null;
        RefreshVoiceRoutes();
        SaveIntelligence();
        PollSmartVoice();
    }

    private void RefreshVoiceRoutes()
    {
        foreach (var route in _routes.Values)
        {
            if (route.Endpoints.Kind == RouteKind.Playback || !route.Running) continue;
            var profile = CurrentStudio();
            // Modo da home: camada reversivel somente na rota, derivada do
            // ajuste atual; nunca reescreve controles nem perfis salvos.
            // No Jogar, a voz vem da opcao 1/2/3 resolvida (perfil salvo
            // mapeado ou preset derivado). A automacao Smart Voice continua
            // tendo prioridade quando ativa.
            if (route.Endpoints.Kind == RouteKind.Microphone)
                profile = _homeMode == HomeMode.Jogar
                    ? ResolvedJogar().Voice
                    : HomeModes.VoiceFor(_homeMode, profile);
            if (route.Endpoints.Kind == RouteKind.Microphone && _intelligence.VoiceAutomation && _activeVoicePreset is { } key)
                profile = VoiceRules.Preset(key, CurrentStudio());
            if (route.AppliedVoice == profile || Volatile.Read(ref route.Audio.Voice) is not { } voice) continue;
            voice.Set(profile);
            route.AppliedVoice = profile;
        }
        if (_smartStatus is not null)
        {
            var active = _routes.GetValueOrDefault(RouteKind.Microphone)?.Running == true;
            _smartStatus.Text = !active ? L("Rota de microfone inativa.", "Microphone route inactive.")
                : _activeVoicePreset is { } key && _intelligence.VoiceAutomation
                    ? L($"Preset automático ativo: {key}", $"Automatic preset active: {key}")
                    : L("Rota ativa · perfil manual.", "Route active · manual profile.");
        }
    }

    private async void PollSmartVoice()
    {
        if (_closing || _voicePollBusy) return;
        if (!_intelligence.VoiceAutomation || _intelligence.VoiceAssociations.Count == 0 ||
            _routes.GetValueOrDefault(RouteKind.Microphone)?.Running != true)
        {
            if (_activeVoicePreset is not null) { _activeVoicePreset = null; RefreshVoiceRoutes(); }
            return;
        }
        var revision = _voiceRevision;
        var bindings = _intelligence.VoiceAssociations.ToArray();
        _voicePollBusy = true;
        try
        {
            var match = await Task.Run(() => VoiceRules.Match(bindings, RunningExecutables(bindings.Select(rule => rule.Executable))));
            if (_closing || revision != _voiceRevision || _routes.GetValueOrDefault(RouteKind.Microphone)?.Running != true) return;
            if (_activeVoicePreset == match?.Preset) return;
            _activeVoicePreset = match?.Preset;
            RefreshVoiceRoutes();
            UpdateDashboard();
        }
        catch (Exception error) { if (!_closing) Footer.Text = error.Message; }
        finally { _voicePollBusy = false; }
    }

    private void PollSmartVoiceMeters()
    {
        if (_smartMeter is null || _smartInputLevel is null || _smartOutputLevel is null || _smartHistory is null) return;
        var route = _routes.GetValueOrDefault(RouteKind.Microphone)?.Audio;
        if (route is null || Volatile.Read(ref route.Before) is not { } before || Volatile.Read(ref route.After) is not { } after)
        {
            _smartInputLevel.Value = _smartOutputLevel.Value = 0;
            _smartHistory.Push(0);
            _smartMeter.Text = L("Picos da rota · — dBFS", "Route peaks · — dBFS");
            return;
        }
        var input = ToDb(before.ReadSnapshot(_drySamples));
        var outputPeak = after.ReadSnapshot(_wetSamples);
        var output = ToDb(outputPeak);
        _smartInputLevel.Value = Math.Clamp((input + 60) / 60 * 100, 0, 100);
        _smartOutputLevel.Value = Math.Clamp((output + 60) / 60 * 100, 0, 100);
        _smartHistory.Push(outputPeak);
        _smartMeter.Text = L($"Pico de entrada {input:0.0} dBFS · saída {output:0.0} dBFS",
            $"Input peak {input:0.0} dBFS · output {output:0.0} dBFS");
        static double ToDb(float level) => 20 * Math.Log10(Math.Max(1e-6f, level));
    }
}
