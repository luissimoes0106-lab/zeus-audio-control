using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace ZeusAudioControl;

// Passo 2/3: tela inicial de modos no topo do Dashboard (primeira tela).
// Um clique aplica, de forma reversivel e sem sobrescrever perfis salvos:
//  - voz: preset existente derivado do ajuste atual, somente na rota de
//    microfone em execucao (ver RefreshVoiceRoutes); no Jogar, as opcoes
//    1 Competitivo / 2 Equilibrado / 3 Imersivo mapeiam perfis salvos da
//    biblioteca (somente leitura) para a rota, com a origem mostrada na UI;
//  - EQ: overlay na rota de reprodução (ver UpdatePlaybackEq), sem mexer
//    nas bandas salvas;
//  - dispositivos: seleciona o headset quando ha um unico endpoint dele
//    por direção; com vários (ex.: USB + wireless) não adivinha, para nao
//    cair no endpoint mudo — deteccao cabo x wireless e o Passo 4;
//  - rota de microfone: se já estiver ativa, o modo vale na hora; se nao,
//    pre-seleciona tipo/endpoints (microfone atual -> CABLE Input) e pede
//    a confirmação de endpoints existente em Rotas. A confirmação de
//    seguranca nunca e fingida pelo modo.
public partial class MainWindow
{
    private HomeMode _homeMode = HomeMode.None;
    private JogarOption _jogarOption = JogarOption.Equilibrado;
    private double[]? _homeModeEq;
    private string _homeModeNote = "";
    private IReadOnlyList<SavedProfileSnapshot> _homeLibrary = [];
    private readonly Dictionary<HomeMode, Button> _homeModeButtons = new();
    private readonly Dictionary<JogarOption, Button> _jogarOptionButtons = new();
    private readonly Dictionary<JogarOption, TextBlock> _jogarOptionSources = new();
    private TextBlock? _homeTitle, _homeStatus, _homeRouteStatus, _homeMicPeak;
    private ProgressBar? _homeMicMeter;
    private Button? _homeClearButton, _homeRoutesButton;

    private void BuildHomeModes()
    {
        var panel = new StackPanel();
        _homeTitle = new TextBlock { FontSize = 20, FontWeight = FontWeights.SemiBold };
        panel.Children.Add(_homeTitle);
        panel.Children.Add(new TextBlock
        {
            Text = L("Um clique aplica voz, EQ, dispositivos e rota. Teus perfis salvos não são alterados.",
                "One click applies voice, EQ, devices and route. Your saved profiles are not changed."),
            Foreground = (Brush)FindResource("Secondary"),
            TextWrapping = TextWrapping.Wrap
        });

        var cards = new UniformGrid { Columns = 4, Margin = new Thickness(0, 8, 0, 4) };
        foreach (var definition in HomeModes.All)
        {
            var content = new StackPanel();
            var icon = new TextBlock
            {
                Text = HomeModeIcon(definition.Mode),
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 22
            };
            // Referencia dinamica: capturar o brush na criacao congelava
            // o vermelho inicial ao trocar de tema (0.13.4).
            icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            content.Children.Add(icon);
            content.Children.Add(new TextBlock
            {
                Text = HomeModeName(definition.Mode),
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 4, 0, 2)
            });
            content.Children.Add(new TextBlock
            {
                Text = HomeModeDescription(definition.Mode),
                Foreground = (Brush)FindResource("Secondary"),
                TextWrapping = TextWrapping.Wrap
            });
            var button = new Button
            {
                Content = content,
                Tag = definition.Id,
                Style = (Style)FindResource("SecondaryButton"),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                VerticalContentAlignment = VerticalAlignment.Top,
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 8, 8),
                MinHeight = 104
            };
            System.Windows.Automation.AutomationProperties.SetName(button,
                L("Modo ", "Mode ") + HomeModeName(definition.Mode));
            button.Click += (_, _) => ApplyHomeMode(definition.Mode);
            _homeModeButtons[definition.Mode] = button;
            cards.Children.Add(button);
        }
        panel.Children.Add(cards);
        panel.Children.Add(BuildJogarOptions());

        _homeStatus = new TextBlock { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(_homeStatus);
        _homeRouteStatus = new TextBlock
        {
            Foreground = (Brush)FindResource("Secondary"),
            TextWrapping = TextWrapping.Wrap
        };
        panel.Children.Add(_homeRouteStatus);
        panel.Children.Add(new TextBlock
        {
            Text = L("Discord/CS2: entrada de voz = CABLE Output (no Discord, perfil de entrada Estúdio). O ZEUS envia teu microfone tratado para o CABLE Input.",
                "Discord/CS2: voice input = CABLE Output (Discord input profile: Studio). ZEUS sends your processed microphone to CABLE Input."),
            Foreground = (Brush)FindResource("Secondary"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        });
        BuildPersistenceStatus(panel);

        var meterRow = new DockPanel { Margin = new Thickness(0, 6, 0, 2) };
        _homeMicPeak = new TextBlock { Margin = new Thickness(10, 0, 0, 0) };
        DockPanel.SetDock(_homeMicPeak, Dock.Right);
        meterRow.Children.Add(_homeMicPeak);
        _homeMicMeter = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Height = 10,
            Foreground = (Brush)FindResource("Signal"),
            VerticalAlignment = VerticalAlignment.Center
        };
        System.Windows.Automation.AutomationProperties.SetName(_homeMicMeter,
            L("Nível do microfone", "Microphone level"));
        meterRow.Children.Add(_homeMicMeter);
        panel.Children.Add(meterRow);

        var actions = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        _homeRoutesButton = PageAction(actions, L("Abrir rotas virtuais", "Open virtual routes"), Routes_Click);
        _homeRoutesButton.Style = (Style)FindResource("SecondaryButton");
        _homeClearButton = PageAction(actions, L("Desligar modo", "Turn mode off"), (_, _) => ClearHomeMode());
        _homeClearButton.Style = (Style)FindResource("SecondaryButton");
        panel.Children.Add(actions);

        var modesCard = new Border
        {
            Style = (Style)FindResource("Card"),
            Child = panel
        };
        modesCard.SetResourceReference(Border.BackgroundProperty, "HeroSurface");
        // Ordem do Luis (0.13.4): hero Bem-vindo/saida/mic, Tema/Cor,
        // depois os modos — nao mais modos no topo empurrando o resto.
        // Depois do banner de atualizacao: hero, Tema/Cor, assistente,
        // update, modos. Assistente/update seguem visiveis no topo.
        var insertAt = OverviewPanel.Children.IndexOf(UpdateBanner);
        OverviewPanel.Children.Insert(insertAt < 0 ? 0 : insertAt + 1, modesCard);
        UpdateHomeModeStatus();
    }

    private static string HomeModeIcon(HomeMode mode) => mode switch
    {
        HomeMode.Jogar => "\uE7FC",
        HomeMode.Call => "\uE717",
        HomeMode.Stream => "\uE714",
        HomeMode.Musica => "\uE8D6",
        _ => "\uE80F"
    };

    private string HomeModeName(HomeMode mode) => mode switch
    {
        HomeMode.Jogar => L("Jogar", "Play"),
        HomeMode.Call => L("Call / Discord", "Call / Discord"),
        HomeMode.Stream => "Stream",
        HomeMode.Musica => L("Música / Filme", "Music / Movie"),
        _ => L("Nenhum", "None")
    };

    private string HomeModeDescription(HomeMode mode) => mode switch
    {
        HomeMode.Jogar => L("CS2 + Discord, com as opções 1/2/3 abaixo usando teus perfis salvos.",
            "CS2 + Discord, with options 1/2/3 below using your saved profiles."),
        HomeMode.Call => L("Voz de comunicação do Discord sobre teu ajuste atual.",
            "Discord communication voice over your current settings."),
        HomeMode.Stream => L("Voz OBS sobre teu ajuste atual, pronta pra transmitir.",
            "OBS voice over your current settings, ready to stream."),
        HomeMode.Musica => L("EQ de música na rota de reprodução, sem exigir microfone.",
            "Music EQ on the playback route, no microphone required."),
        _ => ""
    };

    // Passo 3: opções 1/2/3 dentro do Jogar, com a origem de cada uma
    // (perfil salvo mapeado ou preset derivado) visível no card.
    private StackPanel BuildJogarOptions()
    {
        var panel = new StackPanel { Margin = new Thickness(0, 2, 0, 4) };
        panel.Children.Add(new TextBlock
        {
            Text = L("Jogar — escolhe como tu quer", "Play — choose how you want it"),
            FontWeight = FontWeights.SemiBold
        });
        panel.Children.Add(new TextBlock
        {
            Text = L("As opções usam teus perfis salvos sem alterá-los. Clicar numa opção já entra no modo Jogar.",
                "Options use your saved profiles without changing them. Clicking an option enters Play mode."),
            Foreground = (Brush)FindResource("Secondary"),
            TextWrapping = TextWrapping.Wrap
        });
        var cards = new UniformGrid { Columns = 3, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var option in HomeModes.JogarOptions)
        {
            var content = new StackPanel();
            content.Children.Add(new TextBlock
            {
                Text = $"{(int)option} · {JogarOptionName(option)}",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold
            });
            content.Children.Add(new TextBlock
            {
                Text = JogarOptionDescription(option),
                Foreground = (Brush)FindResource("Secondary"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 4)
            });
            var source = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12
            };
            source.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            _jogarOptionSources[option] = source;
            content.Children.Add(source);
            var button = new Button
            {
                Content = content,
                Style = (Style)FindResource("SecondaryButton"),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                VerticalContentAlignment = VerticalAlignment.Top,
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 8, 8),
                MinHeight = 92
            };
            System.Windows.Automation.AutomationProperties.SetName(button,
                L($"Jogar opção {(int)option} {JogarOptionName(option)}",
                    $"Play option {(int)option} {JogarOptionName(option)}"));
            var captured = option;
            button.Click += (_, _) => ApplyJogarOption(captured);
            _jogarOptionButtons[option] = button;
            cards.Children.Add(button);
        }
        panel.Children.Add(cards);
        RefreshHomeLibrary();
        return panel;
    }

    private string JogarOptionName(JogarOption option) => option switch
    {
        JogarOption.Competitivo => L("Competitivo", "Competitive"),
        JogarOption.Imersivo => L("Imersivo", "Immersive"),
        _ => L("Equilibrado", "Balanced")
    };

    private string JogarOptionDescription(JogarOption option) => option switch
    {
        JogarOption.Competitivo => L("Passos e tiros em destaque, voz clara pra call.",
            "Footsteps and shots up front, clear voice for calls."),
        JogarOption.Imersivo => L("Som cheio e espacial pra curtir o jogo, voz natural.",
            "Full, spacious sound to enjoy the game, natural voice."),
        _ => L("Teu padrão salvo, sem tirar nem pôr.", "Your saved default, exactly as it is.")
    };

    private string JogarOptionSourceLabel(ResolvedJogarOption resolved) => resolved.Source switch
    {
        JogarOptionSource.SavedProfile => L($"Vem do perfil salvo “{resolved.SourceTitle}”",
            $"From saved profile “{resolved.SourceTitle}”"),
        JogarOptionSource.FavoriteProfile => L($"Vem do teu favorito “{resolved.SourceTitle}”",
            $"From your favorite “{resolved.SourceTitle}”"),
        JogarOptionSource.CurrentSettings => L("Usa teu ajuste atual (nenhum favorito salvo)",
            "Uses your current settings (no saved favorite)"),
        _ => L("Preset derivado do teu ajuste atual (sem perfil salvo pra mapear)",
            "Preset derived from your current settings (no saved profile to map)")
    };

    // Leitura somente-leitura da biblioteca para o mapeamento. Arquivo
    // invalido e ignorado aqui (a pagina Meus Perfis continua mostrando o
    // erro); nada e escrito de volta.
    private void RefreshHomeLibrary()
    {
        var favorites = _intelligence.FavoriteProfiles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var snapshots = new List<SavedProfileSnapshot>();
        try
        {
            if (System.IO.Directory.Exists(ProfilesDirectory))
            {
                foreach (var file in System.IO.Directory.EnumerateFiles(ProfilesDirectory, "*.json"))
                {
                    var title = System.IO.Path.GetFileNameWithoutExtension(file);
                    if (!ValidProfileName(title)) continue;
                    try
                    {
                        var profile = ExportedProfile.Load(file);
                        snapshots.Add(new SavedProfileSnapshot(
                            title, favorites.Contains(title), profile.Voice, profile.Equalizer));
                    }
                    catch { /* perfil invalido nao entra no mapeamento */ }
                }
            }
        }
        catch { /* biblioteca ilegivel: opcoes caem nos fallbacks derivados */ }
        _homeLibrary = snapshots;
    }

    private ResolvedJogarOption ResolvedJogar() =>
        HomeModes.ResolveJogar(_jogarOption, CurrentStudio(), _homeLibrary);

    private void ApplyJogarOption(JogarOption option)
    {
        _jogarOption = option;
        if (_homeMode != HomeMode.Jogar)
        {
            ApplyHomeMode(HomeMode.Jogar);
            return;
        }
        // Troca com rota ativa vale na hora: RefreshVoiceRoutes aplica a
        // nova voz na rota em execucao (voice.Set), sem reiniciar o app
        // nem a rota. Com rota inativa, a opcao fica valendo para quando
        // ela iniciar apos a confirmacao de endpoints.
        RefreshHomeLibrary();
        _homeModeEq = ResolvedJogar().Eq.ToArray();
        var routeActive = _routes.GetValueOrDefault(RouteKind.Microphone)?.Running == true;
        _homeModeNote = routeActive
            ? L($"Opção {(int)option} {JogarOptionName(option)} aplicada na rota ativa.",
                $"Option {(int)option} {JogarOptionName(option)} applied to the active route.")
            : L($"Opção {(int)option} {JogarOptionName(option)} selecionada; vale quando a rota iniciar.",
                $"Option {(int)option} {JogarOptionName(option)} selected; applies when the route starts.");
        RefreshVoiceRoutes();
        UpdatePlaybackEq();
        MarkSessionDirty();
        UpdateDashboard();
        Footer.Text = _homeModeNote;
    }

    private void ApplyHomeMode(HomeMode mode)
    {
        var definition = HomeModes.Definition(mode);
        if (definition is null) return;
        _homeMode = mode;
        RefreshHomeLibrary();
        _homeModeEq = mode == HomeMode.Jogar
            ? ResolvedJogar().Eq.ToArray()
            : HomeModes.EqGains(mode)?.ToArray();
        var notes = new List<string>();
        if (definition.NeedsMicrophoneRoute)
        {
            notes.Add(SelectHeadsetDevices());
            notes.Add(PrepareMicrophoneRoute());
        }
        else
        {
            notes.Add(L("Microfone não foi desligado nem alterado.",
                "The microphone was not turned off or changed."));
        }
        _homeModeNote = string.Join(" ", notes.Where(note => note.Length > 0));
        RefreshVoiceRoutes();
        UpdatePlaybackEq();
        MarkSessionDirty();
        UpdateDashboard();
        Footer.Text = _homeModeNote;
    }

    private void ClearHomeMode()
    {
        _homeMode = HomeMode.None;
        _homeModeEq = null;
        _homeModeNote = "";
        RefreshVoiceRoutes();
        UpdatePlaybackEq();
        MarkSessionDirty();
        UpdateDashboard();
    }

    // Seleciona o headset somente quando a escolha e inequivoca. Com USB e
    // wireless presentes ao mesmo tempo, mantem a seleção atual: escolher o
    // endpoint errado deixaria o microfone mudo (Passo 4 trata cabo x
    // wireless). A seleção é reversível e não toca em perfis salvos.
    private string SelectHeadsetDevices()
    {
        var notes = new List<string>();
        SelectHeadset(OutputDevices, _output, L("saída", "output"), notes);
        SelectHeadset(InputDevices, _input, L("microfone", "microphone"), notes);
        return string.Join(" ", notes);
    }

    private void SelectHeadset(ComboBox box, NAudio.CoreAudioApi.MMDevice? current, string label, List<string> notes)
    {
        if (current is not null && IsHeadset(current)) return;
        var headsets = box.Items.OfType<DeviceChoice>().Where(choice => IsHeadset(choice.Device)).ToArray();
        if (headsets.Length == 1)
        {
            box.SelectedItem = headsets[0];
            notes.Add(L($"Headset selecionado na {label}.", $"Headset selected for {label}."));
        }
        else if (headsets.Length > 1)
        {
            notes.Add(L($"Mais de um endpoint do headset na {label}: mantive a seleção atual.",
                $"More than one headset endpoint for {label}: kept the current selection."));
        }
    }

    // Prepara a rota de microfone sem fingir a confirmação de seguranca:
    // tipo e endpoints pre-selecionados, inicio somente apos o usuario
    // confirmar em Rotas (ou se a rota ja estiver ativa, vale na hora).
    private string PrepareMicrophoneRoute()
    {
        if (_routes.GetValueOrDefault(RouteKind.Microphone)?.Running == true)
            return L("Rota de microfone ativa: modo aplicado nela.", "Microphone route active: mode applied to it.");
        RouteMode.SelectedIndex = (int)RouteKind.Microphone;
        if (_input is not null)
            RouteInput.SelectedItem = FindChoice(RouteInput, _input.ID, fallback: false);
        var cables = RouteOutput.Items.OfType<DeviceChoice>()
            .Where(choice => choice.Device.FriendlyName.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (cables.Length == 1) RouteOutput.SelectedItem = cables[0];
        // Passo 4: se a combinacao preparada e exatamente a ja confirmada
        // e salva, a confirmacao continua valendo; senao, pede de novo.
        var saved = _session.Route(RouteKind.Microphone);
        RouteConfirm.IsChecked = saved is not null && saved.ConfirmationMatches &&
            Selected(RouteInput)?.ID == saved.Input?.Id &&
            Selected(RouteOutput)?.ID == saved.Output?.Id;
        return cables.Length == 1
            ? L("Rota preparada: confirma os endpoints em Rotas virtuais e inicia a rota.",
                "Route prepared: confirm the endpoints under Virtual routes and start the route.")
            : L("Rota de microfone inativa: configura os endpoints em Rotas virtuais.",
                "Microphone route inactive: configure the endpoints under Virtual routes.");
    }

    private void UpdateHomeModeStatus()
    {
        if (_homeStatus is null || _homeRouteStatus is null) return;
        if (_homeTitle is not null)
            _homeTitle.Text = L("O que tu vai fazer agora?", "What are you doing now?");
        foreach (var (mode, button) in _homeModeButtons)
            button.Style = (Style)FindResource(mode == _homeMode ? typeof(Button) : "SecondaryButton");
        foreach (var (option, button) in _jogarOptionButtons)
            button.Style = (Style)FindResource(
                _homeMode == HomeMode.Jogar && option == _jogarOption ? typeof(Button) : "SecondaryButton");
        foreach (var option in HomeModes.JogarOptions)
        {
            if (_jogarOptionSources.TryGetValue(option, out var source))
                source.Text = JogarOptionSourceLabel(
                    HomeModes.ResolveJogar(option, CurrentStudio(), _homeLibrary));
        }
        if (_homeClearButton is not null) _homeClearButton.IsEnabled = _homeMode != HomeMode.None;

        var voiceRoute = _routes.GetValueOrDefault(RouteKind.Microphone);
        var playbackRoute = _routes.GetValueOrDefault(RouteKind.Playback);
        _homeStatus.Text = _homeMode == HomeMode.None
            ? L("Nenhum modo ativo. Teu ajuste atual está valendo.", "No mode active. Your current settings apply.")
            : _homeMode == HomeMode.Jogar
                ? L($"Modo Jogar ativo · Opção {(int)_jogarOption} {JogarOptionName(_jogarOption)} — {JogarOptionSourceLabel(ResolvedJogar())}.",
                    $"Play mode active · Option {(int)_jogarOption} {JogarOptionName(_jogarOption)} — {JogarOptionSourceLabel(ResolvedJogar())}.")
                : L($"Modo {HomeModeName(_homeMode)} ativo.", $"{HomeModeName(_homeMode)} mode active.");
        var routeText = L(
            $"Rota de microfone: {(voiceRoute?.Running == true ? "ativa" : "inativa")} · " +
            $"Rota de reprodução: {(playbackRoute?.Running == true ? "ativa" : "inativa")} · " +
            $"Microfone: {(_input is null ? "desconectado" : Choice(_input).Label)}",
            $"Microphone route: {(voiceRoute?.Running == true ? "active" : "inactive")} · " +
            $"Playback route: {(playbackRoute?.Running == true ? "active" : "inactive")} · " +
            $"Microphone: {(_input is null ? "disconnected" : Choice(_input).Label)}");
        _homeRouteStatus.Text = _homeModeNote.Length > 0 ? routeText + " " + _homeModeNote : routeText;
        UpdatePersistenceStatus();
    }
}
