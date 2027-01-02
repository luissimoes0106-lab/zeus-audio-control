using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ZeusAudioControl;

// Assistente de primeira abertura (configuração guiada): a pessoa instala
// e o ZEUS monta tudo sozinho, sem precisar entender de rota de áudio.
// 5 passos em português simples: 1) fone e microfone detectados,
// 2) VB-CABLE, 3) rota montada e iniciada, 4) teste de microfone com
// medidor ao vivo, 5) resumo + como usar no Discord/jogo.
//
// Garantias:
// - Só abre sozinho na abertura semeada (usuário novo). Quem já usa não
//   é alterado; refazer é pelo botão em Configurações ou pelo cartão
//   "Primeira configuração" do Dashboard.
// - Dá para pular em qualquer passo; o estado fica em setup-wizard.json
//   e o assistente não volta a abrir sozinho.
// - A confirmação de segurança da rota não é fingida: o passo 3 mostra
//   os dois endpoints em linguagem simples e só inicia quando a pessoa
//   clica em "Montar minha rota" — esse clique é a confirmação, e o
//   início passa pelo mesmo StartRouteCore/RouteSafety de sempre.
// - VB-CABLE nunca é embutido: se faltar, abre a página oficial da
//   VB-Audio (o instalador do ZEUS já baixa o pacote oficial e confere
//   o SHA-256 quando o componente é marcado).
public partial class MainWindow
{
    private bool _setupWizardOpen;
    private string SetupWizardPath =>
        Path.Combine(Path.GetDirectoryName(_settingsPath)!, "setup-wizard.json");

    private SetupWizardRules.State? LoadSetupWizardState()
    {
        try
        {
            return File.Exists(SetupWizardPath)
                ? ProfileFile.Read<SetupWizardRules.State>(SetupWizardPath)
                : null;
        }
        catch { return null; }
    }

    private void SaveSetupWizardState(bool completed, bool skipped)
    {
        try
        {
            ProfileFile.Write(SetupWizardPath,
                new SetupWizardRules.State(completed, skipped, DateTimeOffset.UtcNow));
        }
        catch (Exception error) { Footer.Text = error.Message; }
        if (completed || skipped)
        {
            // O cartão "Primeira configuração" some junto: a pessoa já
            // passou pelo assistente (ou pulou de propósito).
            FirstRunGuide.Visibility = Visibility.Collapsed;
            _intelligence.SetupGuideDismissed = true;
            SaveIntelligence();
        }
    }

    // Chamado no Loaded da janela principal (ver MainWindow.xaml.cs).
    private void MaybeOpenSetupWizard()
    {
        var smoke = Environment.GetEnvironmentVariable("ZEUS_UI_SMOKE_PROFILE") is not null;
        if (SetupWizardRules.ShouldAutoOpen(_seededFirstRun, LoadSetupWizardState(), smoke))
            OpenSetupWizard();
    }

    private void SetupWizard_Click(object sender, RoutedEventArgs e) => OpenSetupWizard();

    private void OpenSetupWizard()
    {
        if (_setupWizardOpen || _closing) return;
        _setupWizardOpen = true;
        var (window, body) = BrandWindow(L("Configuração guiada do ZEUS", "ZEUS guided setup"));
        window.Width = 520;

        var step = 0;
        var finished = false;
        var title = new TextBlock { FontSize = 19, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        var progress = new TextBlock { Foreground = (Brush)FindResource("Secondary"), Margin = new Thickness(0, 2, 0, 8) };
        var content = new StackPanel();
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        var nav = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        var back = new Button { Content = L("Voltar", "Back"), Style = (Style)FindResource("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var skip = new Button { Content = L("Pular por agora", "Skip for now"), Style = (Style)FindResource("SecondaryButton"), Margin = new Thickness(0, 0, 8, 0) };
        var next = new Button { Margin = new Thickness(0, 0, 8, 0) };
        nav.Children.Add(back);
        nav.Children.Add(skip);
        nav.Children.Add(next);
        body.Children.Add(title);
        body.Children.Add(progress);
        body.Children.Add(content);
        body.Children.Add(status);
        body.Children.Add(nav);

        // Medidor do passo 4: lê o pico do microfone selecionado, igual ao
        // MicMeter do Dashboard. Só roda com o passo visível.
        var meter = new ProgressBar { Minimum = 0, Maximum = 100, Height = 14, Foreground = (Brush)FindResource("Signal") };
        System.Windows.Automation.AutomationProperties.SetName(meter, L("Nível do microfone", "Microphone level"));
        var meterText = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        var bestPeakDb = -60.0;
        var meterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        meterTimer.Tick += (_, _) =>
        {
            if (_closing || !window.IsVisible) return;
            double peak = 0;
            try { peak = _input?.AudioMeterInformation.MasterPeakValue ?? 0; }
            catch (System.Runtime.InteropServices.COMException) { }
            var db = SetupWizardRules.PeakDbfs(peak);
            bestPeakDb = Math.Max(bestPeakDb, db);
            meter.Value = SetupWizardRules.MeterValue(db);
            meterText.Text = SetupWizardRules.Verdict(bestPeakDb) switch
            {
                SetupWizardRules.MicVerdict.Silent => L(
                    "Ainda não ouvi nada. Fala aí pra testar — se não mexer, confere se o microfone certo está selecionado e sem mudo.",
                    "Nothing heard yet. Say something to test — if it does not move, check the right microphone is selected and not muted."),
                SetupWizardRules.MicVerdict.TooQuiet => L(
                    "Ouvi, mas bem baixinho. Chega mais perto do microfone ou sobe o volume dele em Microfone.",
                    "Heard you, but very quietly. Move closer to the microphone or raise its volume under Microphone."),
                SetupWizardRules.MicVerdict.Clipping => L(
                    "Tá estourando. Afasta um pouco ou baixa o volume do microfone.",
                    "It is clipping. Move back a little or lower the microphone volume."),
                _ => L("Perfeito, tua voz tá chegando bem! Pode continuar.",
                    "Perfect, your voice is coming through well! You can continue.")
            };
        };

        (bool Ready, bool Ambiguous) Cable()
        {
            var render = RouteOutput.Items.OfType<DeviceChoice>().Select(c => c.Device.FriendlyName);
            var capture = RouteInput.Items.OfType<DeviceChoice>().Select(c => c.Device.FriendlyName);
            return SetupWizardRules.CableStatus(render, capture);
        }

        bool RouteRunning() =>
            _routes.GetValueOrDefault(RouteKind.Microphone)?.Running == true;

        void ShowStep()
        {
            meterTimer.Stop();
            content.Children.Clear();
            status.Text = "";
            progress.Text = L($"Passo {step + 1} de {SetupWizardRules.StepCount}",
                $"Step {step + 1} of {SetupWizardRules.StepCount}");
            back.IsEnabled = step > 0;
            skip.Visibility = step == SetupWizardRules.StepCount - 1
                ? Visibility.Collapsed : Visibility.Visible;
            next.Content = step == SetupWizardRules.StepCount - 1
                ? L("Pronto, começar a usar", "Done, start using ZEUS")
                : L("Continuar", "Continue");
            next.IsEnabled = true;

            switch (step)
            {
                case 0:
                {
                    title.Text = L("Oi! Vou deixar tudo pronto pra ti",
                        "Hi! I will get everything ready for you");
                    content.Children.Add(new TextBlock
                    {
                        Text = L("Detectei estes dispositivos. Se não forem os que tu usa, troca aqui — o resto eu monto sozinho.",
                            "I detected these devices. If they are not the ones you use, change them here — I will set up the rest."),
                        TextWrapping = TextWrapping.Wrap
                    });
                    AddDevicePicker(content, L("Teu fone (onde tu ouve)", "Your headset (where you listen)"),
                        OutputDevices);
                    AddDevicePicker(content, L("Teu microfone (onde tu fala)", "Your microphone (where you talk)"),
                        InputDevices);
                    if (_input is null || SetupWizardRules.IsVirtual(_input.FriendlyName))
                        status.Text = L("Não achei um microfone físico. Conecta teu headset e clica em Continuar — ou pula e configura depois.",
                            "No physical microphone found. Connect your headset and click Continue — or skip and set up later.");
                    break;
                }
                case 1:
                {
                    title.Text = L("A ponte pro Discord e pro jogo",
                        "The bridge to Discord and your game");
                    var (ready, ambiguous) = Cable();
                    content.Children.Add(new TextBlock
                    {
                        Text = ready
                            ? L("O VB-CABLE já está instalado. É ele que leva tua voz tratada pro Discord/CS2. Nada a fazer aqui.",
                                "VB-CABLE is already installed. It carries your processed voice to Discord/CS2. Nothing to do here.")
                            : ambiguous
                                ? L("Achei mais de um cabo virtual. Sem problema: no próximo passo tu confirma qual usar, ou ajusta em Rotas virtuais.",
                                    "I found more than one virtual cable. No problem: next step you confirm which to use, or adjust under Virtual routes.")
                                : L("Falta o VB-CABLE, um driver gratuito (donationware) da VB-Audio que leva tua voz tratada pro Discord/CS2. O ZEUS não embute o driver: baixa da página oficial, instala (pede administrador) e, se o CABLE Input/Output não aparecer, reinicia o Windows uma vez.",
                                    "VB-CABLE is missing, a free (donationware) VB-Audio driver that carries your processed voice to Discord/CS2. ZEUS does not bundle it: download from the official page, install (asks for administrator) and, if CABLE Input/Output does not show up, restart Windows once."),
                        TextWrapping = TextWrapping.Wrap
                    });
                    if (!ready && !ambiguous)
                    {
                        PageAction(content, L("Abrir página oficial do VB-CABLE", "Open the official VB-CABLE page"),
                            (_, _) =>
                            {
                                try
                                {
                                    Process.Start(new ProcessStartInfo("https://vb-audio.com/Cable/")
                                        { UseShellExecute = true });
                                }
                                catch (Exception error) { status.Text = error.Message; }
                            });
                        PageAction(content, L("Já instalei, verificar de novo", "I installed it, check again"),
                            (_, _) =>
                            {
                                RefreshDevices();
                                ShowStep();
                                if (Cable().Ready)
                                    status.Text = L("Agora sim, VB-CABLE detectado!",
                                        "There it is, VB-CABLE detected!");
                            });
                    }
                    break;
                }
                case 2:
                {
                    title.Text = L("Montando tua rota de voz", "Setting up your voice route");
                    var (ready, _) = Cable();
                    content.Children.Add(new TextBlock
                    {
                        Text = RouteRunning()
                            ? L("Tua rota de voz já está ativa. Nada a fazer aqui.",
                                "Your voice route is already active. Nothing to do here.")
                            : ready && _input is not null
                                ? L($"Vou ligar assim: teu microfone ({Choice(_input).Label}) → tratamento do ZEUS → CABLE Input. No Discord/CS2, a entrada passa a ser CABLE Output. Clicando abaixo, tu confirma esses dois lados e eu inicio.",
                                    $"I will connect it like this: your microphone ({Choice(_input).Label}) → ZEUS processing → CABLE Input. In Discord/CS2, the input becomes CABLE Output. Clicking below confirms both sides and I start it.")
                                : L("Sem VB-CABLE (ou sem microfone) a rota não monta agora. Dá para continuar o assistente e montar depois em Rotas virtuais — o ZEUS já deixa tudo pré-selecionado.",
                                    "Without VB-CABLE (or a microphone) the route cannot be set up now. You can finish the wizard and set it up later under Virtual routes — ZEUS leaves everything pre-selected."),
                        TextWrapping = TextWrapping.Wrap
                    });
                    if (!RouteRunning() && ready && _input is not null)
                    {
                        var mount = PageAction(content, L("Montar minha rota", "Set up my route"),
                            async (source, args) =>
                            {
                                var button = (Button)source;
                                button.IsEnabled = false;
                                try
                                {
                                    PrepareMicrophoneRoute();
                                    var input = Selected(RouteInput);
                                    var output = Selected(RouteOutput);
                                    if (input is null || output is null ||
                                        !SetupWizardRules.IsCableInput(output.FriendlyName))
                                    {
                                        status.Text = L("Não consegui preparar os lados da rota. Confere em Rotas virtuais.",
                                            "Could not prepare the route sides. Check under Virtual routes.");
                                        return;
                                    }
                                    // Este clique é a confirmação dos endpoints
                                    // mostrados acima; o início passa pelo
                                    // mesmo núcleo e RouteSafety de sempre.
                                    RouteConfirm.IsChecked = true;
                                    // Sem await: StartRouteCore só retorna
                                    // quando a rota para. Ela entra em _routes
                                    // na hora; Running liga no onStarted.
                                    _ = StartRouteCore(RouteKind.Microphone, input, output,
                                        lowLatency: false,
                                        compressor: RouteCompressor.IsChecked == true,
                                        smartVolume: RouteNormalizer.IsChecked == true,
                                        monitorOriginal: false);
                                    await Task.Delay(600);
                                    status.Text = RouteRunning() || _routes.ContainsKey(RouteKind.Microphone)
                                        ? L("Rota montada! Tua voz tratada já sai pelo CABLE Output.",
                                            "Route is up! Your processed voice is already on CABLE Output.")
                                        : L("A rota não iniciou. Olha o aviso no rodapé do ZEUS ou tenta em Rotas virtuais.",
                                            "The route did not start. Check the ZEUS footer or try under Virtual routes.");
                                }
                                catch (Exception error) { status.Text = error.Message; }
                                finally { button.IsEnabled = true; }
                            });
                        mount.FontWeight = FontWeights.SemiBold;
                    }
                    break;
                }
                case 3:
                {
                    title.Text = L("Fala aí pra testar", "Say something to test");
                    content.Children.Add(new TextBlock
                    {
                        Text = L("Fala normal, como numa call. A barrinha tem que mexer com a tua voz.",
                            "Talk normally, like on a call. The bar should move with your voice."),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 0, 0, 8)
                    });
                    content.Children.Add(meter);
                    content.Children.Add(meterText);
                    bestPeakDb = -60;
                    meter.Value = 0;
                    meterTimer.Start();
                    break;
                }
                case 4:
                {
                    title.Text = L("Teus 2 perfis prontos + conta", "Your 2 ready profiles + account");
                    content.Children.Add(new TextBlock
                    {
                        Text = L("Já deixei 2 configurações prontas em Meus Perfis, pra tu não começar do zero:\n\n• Competitivo — pra jogar (CS/Discord): voz alta e limpa mesmo com barulho do jogo. Usa no modo Jogar, opção 1.\n• Voz destacada — pra call/Meet: presença alta pra quem fala baixo, sem robotizar. Usa no modo Call/Discord.\n\nTroca de perfil com 1 clique na tela inicial; teus ajustes salvos nunca são alterados.\n\nConta ZEUS (menu Conta, na lateral): cria a tua ou entra — fica logado neste PC, igual app de academia. A conta identifica quem usa e libera o download; sem conta o ZEUS funciona igual.",
                            "I left 2 ready profiles under My Profiles: Competitive for gaming and Voice highlighted for calls. Switch with one click on the home screen. ZEUS account (side menu): create yours or sign in — you stay signed in on this PC. ZEUS works the same without an account."),
                        TextWrapping = TextWrapping.Wrap
                    });
                    PageAction(content, L("Abrir Conta ZEUS", "Open ZEUS account"),
                        (_, _) => OpenAccount());
                    break;
                }
                default:
                {
                    title.Text = L("Tudo pronto!", "All set!");
                    content.Children.Add(new TextBlock
                    {
                        Text = _english
                            ? SetupWizardRules.SummaryEn(
                                _output is null ? null : Choice(_output).Label,
                                _input is null ? null : Choice(_input).Label,
                                RouteRunning())
                            : SetupWizardRules.SummaryPt(
                                _output is null ? null : Choice(_output).Label,
                                _input is null ? null : Choice(_input).Label,
                                RouteRunning()),
                        TextWrapping = TextWrapping.Wrap
                    });
                    break;
                }
            }
        }

        void AddDevicePicker(Panel panel, string label, ComboBox source)
        {
            panel.Children.Add(new TextBlock
            {
                Text = label, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4)
            });
            var picker = new ComboBox
            {
                DisplayMemberPath = source.DisplayMemberPath,
                ItemsSource = source.ItemsSource,
                SelectedItem = source.SelectedItem
            };
            System.Windows.Automation.AutomationProperties.SetName(picker, label);
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedItem is not null &&
                    !ReferenceEquals(source.SelectedItem, picker.SelectedItem))
                    source.SelectedItem = picker.SelectedItem;
            };
            panel.Children.Add(picker);
        }

        back.Click += (_, _) => { if (step > 0) { step--; ShowStep(); } };
        skip.Click += (_, _) =>
        {
            finished = true;
            SaveSetupWizardState(completed: false, skipped: true);
            Footer.Text = L("Configuração guiada pulada. Para refazer: Configurações → Refazer configuração guiada.",
                "Guided setup skipped. To redo it: Settings → Redo guided setup.");
            window.Close();
        };
        next.Click += (_, _) =>
        {
            if (step < SetupWizardRules.StepCount - 1)
            {
                step++;
                ShowStep();
                return;
            }
            finished = true;
            SaveSetupWizardState(completed: true, skipped: false);
            Footer.Text = L("Configuração guiada concluída. No Discord/CS2, entrada de voz = CABLE Output.",
                "Guided setup done. In Discord/CS2, voice input = CABLE Output.");
            window.Close();
        };
        window.Closed += (_, _) =>
        {
            meterTimer.Stop();
            _setupWizardOpen = false;
            // Fechar no X sem concluir nem pular não marca nada: numa
            // abertura semeada futura o assistente pode voltar; quem já
            // usa só reabre pelo botão.
            _ = finished;
        };

        ShowStep();
        window.ShowDialog();
    }
}
