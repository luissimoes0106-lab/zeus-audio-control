using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ZeusAudioControl;

// Seção Mouse FPS (Delux M900 Pro e qualquer mouse): bateria, checklist,
// calculadora, testes, perfis e diagnóstico delay/spin-out. Não altera
// jogo, não injeta nada, sem macro — zero risco de ban. Áudio intacto.
//
// 0.17.2: a janela NÃO usa mais SizeToContent (era isso que cortava tudo:
// o ScrollViewer dentro de StackPanel recebia altura infinita, nunca
// rolava e a janela estourava a tela). Agora é janela grande, redimensio-
// nável, limitada à área útil do monitor, com navegação por seções e
// barra de rolagem vertical sempre visível em cada seção.
public partial class MainWindow
{
    private string MouseProfilesPath =>
        Path.Combine(Path.GetDirectoryName(_settingsPath)!, "mouse-profiles.json");

    private void Mouse_Click(object sender, RoutedEventArgs e) => OpenMouse();

    // --- Raw Input (contagem real de relatórios do mouse p/ polling) ---
    private const int WmInput = 0x00FF;
    private const uint RidInput = 0x10000003;
    private const uint RidevInputSink = 0x00000100;
    private const uint RidevRemove = 0x00000001;

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(
        RawInputDevice[] devices, uint count, uint size);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(
        IntPtr rawInput, uint command, IntPtr data, ref uint size, uint headerSize);

    private void OpenMouse()
    {
        var (window, _) = BrandWindow(L("Mouse FPS", "FPS mouse"));

        // Janela grande e responsiva, sem passar da área útil (1080p com
        // escala 125/150% incluído): tamanho manual, redimensionável.
        var work = SystemParameters.WorkArea;
        window.SizeToContent = SizeToContent.Manual;
        window.ResizeMode = ResizeMode.CanResizeWithGrip;
        window.Width = Math.Min(1040, Math.Max(640, work.Width * 0.94));
        window.Height = Math.Min(880, Math.Max(520, work.Height * 0.94));
        window.MinWidth = Math.Min(720, work.Width * 0.94);
        window.MinHeight = Math.Min(560, work.Height * 0.94);
        window.MaxWidth = work.Width;
        window.MaxHeight = work.Height;
        window.Background = new SolidColorBrush(Color.FromRgb(10, 10, 12));
        window.Loaded += (_, _) =>
        {
            // Garante a janela inteira dentro da tela, mesmo com escala.
            window.Left = Math.Clamp(window.Left, work.Left, Math.Max(work.Left, work.Right - window.ActualWidth));
            window.Top = Math.Clamp(window.Top, work.Top, Math.Max(work.Top, work.Bottom - window.ActualHeight));
        };

        TextBlock Title(string t) => new()
        {
            Text = t, FontSize = 18, FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap
        };
        TextBlock Sub(string t) => new()
        {
            Text = t, FontSize = 15, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 16, 0, 4), TextWrapping = TextWrapping.Wrap
        };
        TextBlock Note(string t) => new()
        {
            Text = t, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 2), LineHeight = 20
        };
        StackPanel Section(string title)
        {
            var s = new StackPanel { Margin = new Thickness(22, 18, 26, 30) };
            s.Children.Add(Title(title));
            return s;
        }

        // Cabeçalho compacto: logo pequeno + objetivo (não rouba a tela).
        var header = new Grid { Margin = new Thickness(22, 16, 22, 6) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var logo = new Image
        {
            Source = BrandImage("ZEUS-Logo.png"), Width = 54, Height = 54,
            Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 14, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(logo, 0);
        header.Children.Add(logo);
        var headerText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        headerText.Children.Add(new TextBlock
        {
            Text = "Mouse FPS", FontSize = 22, FontWeight = FontWeights.Bold,
            TextWrapping = TextWrapping.Wrap
        });
        headerText.Children.Add(Note(L(
            "Objetivo FPS, sem nada zoado: sem macro, sem injeção, sem mexer no jogo. Teu Delux M900 Pro (PAW3395, até 8000 Hz, ~63 g) já é mouse de sobra — DPI/polling/LOD se ajustam no driver oficial Delux. Usa as abas abaixo; cada uma rola com a barra da direita.",
            "FPS only, nothing shady: no macros, no injection, no game tampering. Use the tabs below; each one scrolls.")));
        Grid.SetColumn(headerText, 1);
        header.Children.Add(headerText);

        // Navegação por seções (preto + cor do tema nos botões).
        var nav = new WrapPanel { Margin = new Thickness(22, 8, 22, 10) };
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false,
            PanningMode = PanningMode.VerticalOnly,
            Background = new SolidColorBrush(Color.FromRgb(15, 15, 18)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(57, 57, 63)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(22, 0, 22, 18),
            Padding = new Thickness(0)
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(nav, 1);
        Grid.SetRow(scroll, 2);
        root.Children.Add(header);
        root.Children.Add(nav);
        root.Children.Add(scroll);
        window.Content = root;

        var sections = new List<(string Name, StackPanel Body, Button Tab)>();
        void AddSection(string name, StackPanel body)
        {
            var tab = new Button
            {
                Content = name, Margin = new Thickness(0, 0, 8, 6),
                Padding = new Thickness(16, 8, 16, 8), FontWeight = FontWeights.SemiBold
            };
            tab.Click += (_, _) => Select(body);
            sections.Add((name, body, tab));
            nav.Children.Add(tab);
        }
        void Select(StackPanel body)
        {
            scroll.Content = body;
            scroll.ScrollToTop();
            foreach (var (_, b, tab) in sections)
            {
                if (ReferenceEquals(b, body))
                {
                    // Selecionada: volta ao estilo do tema (preto + cor).
                    tab.ClearValue(Button.BackgroundProperty);
                    tab.ClearValue(Button.BorderBrushProperty);
                }
                else
                {
                    tab.Background = new SolidColorBrush(Color.FromRgb(24, 24, 28));
                    tab.BorderBrush = new SolidColorBrush(Color.FromRgb(57, 57, 63));
                }
            }
        }

        // ============ Visão geral: bateria + checklist ============
        var overview = Section("Visão geral — bateria e checklist");
        overview.Children.Add(Sub("🔋 Bateria do Delux M900 Pro (leitura real)"));
        var battery = Note("Lendo bateria pelo receiver 2.4G… mexe o mouse pra acordar.");
        overview.Children.Add(battery);
        void RefreshBattery()
        {
            battery.Text = "Lendo bateria pelo receiver 2.4G… mexe o mouse pra acordar.";
            _ = DeluxBatteryReader.ReadAsync().ContinueWith(task =>
            {
                try
                {
                    Dispatcher.Invoke(() => battery.Text = task.Result is { } b
                        ? MouseRules.BatteryAdvice(b.Percent, b.Charging)
                        : MouseRules.BatteryAdvice(null, false));
                }
                catch { /* janela fechada */ }
            });
        }
        var batteryBtn = new Button
        {
            Content = "Ler bateria de novo", HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 8, 0, 0)
        };
        batteryBtn.Click += (_, _) => RefreshBattery();
        overview.Children.Add(batteryBtn);

        overview.Children.Add(Sub(L("Checklist seguro (estado real do Windows)", "Safe checklist")));
        try
        {
            using var mouseKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse");
            var speed = mouseKey?.GetValue("MouseSpeed")?.ToString();
            var sensitivity = int.TryParse(mouseKey?.GetValue("MouseSensitivity")?.ToString(), out var s) ? s : (int?)null;
            overview.Children.Add(Note(MouseRules.AccelerationOn(speed)
                ? "⚠️ Aceleração do Windows LIGADA (Aprimorar precisão do ponteiro). CS2 lê raw input e ignora, mas desktop/outros jogos não — desliga em Configurações → Mouse → Opções adicionais."
                : "✅ Aceleração do Windows desligada (Aprimorar precisão do ponteiro off)."));
            overview.Children.Add(Note(MouseRules.PointerOneToOne(sensitivity)
                ? "✅ Velocidade do ponteiro 6/11 (1:1)."
                : $"⚠️ Velocidade do ponteiro fora do 6/11 (valor {sensitivity?.ToString() ?? "?"}). Padrão 1:1 é o 6º risquinho."));
        }
        catch { overview.Children.Add(Note("Não consegui ler o estado do mouse no Windows.")); }
        overview.Children.Add(Note("• CS2 já usa raw input sempre (sem comando). Aceleração/angle snapping se desligam no driver Delux."));
        overview.Children.Add(Note("• Polling: 1000 Hz padrão dos pros; 2000+ só se FPS não cair. 8K pesa CPU e bateria."));
        overview.Children.Add(Note("• DPI 400 ou 800 + sens pra eDPI ~800. DPI alto não é melhor, só muda a conta."));
        overview.Children.Add(Note("• LOD 1 mm no driver Delux. Receiver 2.4G perto do mouse, longe de roteador/USB 3.0."));
        overview.Children.Add(Note("• Plano de energia Alto desempenho e suspensão seletiva USB desligada evitam microcortes."));
        overview.Children.Add(Sub("Config braba recomendada — M900 Pro"));
        overview.Children.Add(Note("800 DPI · 1000 Hz (2000 só testando FPS) · LOD 1 mm (2 mm se spin-out em pad macio) · debounce 4 ms · motion sync OFF a 1000 Hz / ON a 2000+ · ripple OFF · angle snapping OFF · aceleração OFF · sensor HP · sleep 10+ min · receiver no extensor perto do pad."));
        overview.Children.Add(Sub("Driver Delux M900 Pro — passo a passo"));
        overview.Children.Add(Note("1) Abre o driver oficial Delux."));
        overview.Children.Add(Note("2) DPI: deixa só 400 e 800 ativos."));
        overview.Children.Add(Note("3) Polling 1000 Hz (8K só com receiver 8K e testando FPS)."));
        overview.Children.Add(Note("4) LOD 1 mm."));
        overview.Children.Add(Note("5) Debounce 4 ms."));
        overview.Children.Add(Note("6) Aceleração/angle snapping OFF."));
        overview.Children.Add(Note("7) Salva na memória do mouse e fecha o driver — o ZEUS não precisa dele aberto jogando."));

        // ============ Calculadora ============
        var calcSection = Section(L("Calculadora de sensibilidade", "Sensitivity calculator"));
        var dpiBox = new TextBox { Text = "800", MinHeight = 38, FontSize = 16 };
        var sensBox = new TextBox { Text = "1.0", MinHeight = 38, FontSize = 16 };
        var calcGrid = new Grid();
        calcGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        calcGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        calcGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var dpiCol = new StackPanel();
        dpiCol.Children.Add(Note("DPI do mouse:"));
        dpiCol.Children.Add(dpiBox);
        var sensCol = new StackPanel();
        sensCol.Children.Add(Note("Sensibilidade no CS2:"));
        sensCol.Children.Add(sensBox);
        Grid.SetColumn(dpiCol, 0);
        Grid.SetColumn(sensCol, 2);
        calcGrid.Children.Add(dpiCol);
        calcGrid.Children.Add(sensCol);
        calcSection.Children.Add(calcGrid);
        var calcResult = Note("");
        calcResult.FontSize = 16;
        calcResult.Margin = new Thickness(0, 14, 0, 0);
        void Calc()
        {
            var dpi = int.TryParse(dpiBox.Text, out var d) ? d : 0;
            var sens = double.TryParse(sensBox.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            var edpi = MouseRules.Edpi(dpi, sens);
            calcResult.Text = edpi <= 0 ? "Preenche DPI e sens do CS2." :
                $"eDPI {edpi:0} ({MouseRules.EdpiBand(edpi)}) · {MouseRules.Cm360(dpi, sens):0.0} cm/360\n" +
                $"Mesma mira: Valorant {MouseRules.Cs2ToValorant(sens):0.000} · Apex {MouseRules.Cs2ToApex(sens):0.00} · Overwatch {MouseRules.Cs2ToOverwatch(sens):0.00}\n" +
                $"Pra eDPI 800 nesse DPI: sens CS2 {MouseRules.SensForEdpi(dpi, 800):0.00}";
        }
        dpiBox.TextChanged += (_, _) => Calc();
        sensBox.TextChanged += (_, _) => Calc();
        calcSection.Children.Add(calcResult);
        Calc();
        calcSection.Children.Add(Sub("Como usar"));
        calcSection.Children.Add(Note("eDPI = DPI × sens. Pros de CS2 ficam perto de 800 (400 DPI × 2.0 ou 800 × 1.0, ~52 cm pra girar 360°). Troca de jogo mantendo o cm/360 com os valores convertidos acima — a mira continua a mesma."));

        // ============ Testes: polling real + clique + histórico ============
        var tests = Section(L("Testes — polling e clique", "Polling & click test"));
        tests.Children.Add(Note("Teste de polling de verdade: clica em “Começar teste”, depois move o mouse em círculos contínuos e rápidos dentro da caixa por 5 segundos, sem parar e sem clicar. O ZEUS conta os relatórios crus do mouse (Raw Input) — não é o movimento da tela, que o Windows junta e mostra ~60–70 Hz mesmo com mouse a 1000 Hz."));
        var test = new Border
        {
            Height = 190, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 10, 0, 6),
            Background = new SolidColorBrush(Color.FromRgb(24, 24, 28)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(57, 57, 63)), BorderThickness = new Thickness(1),
            Child = new TextBlock
            {
                Text = "Move o mouse em círculos aqui dentro durante o teste.\nFora do teste, clica aqui pra testar clique/double-click.",
                Foreground = Brushes.White, TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        var pollingResult = Note("Polling ainda não medido. Começa o teste de 5 segundos acima.");
        pollingResult.FontSize = 15;
        var clickResult = Note("Clique: clica na caixa pra medir intervalo/double-click.");
        var startBtn = new Button
        {
            Content = "▶ Começar teste de polling (5 segundos)",
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 4),
            Padding = new Thickness(16, 9, 16, 9), FontWeight = FontWeights.SemiBold
        };
        tests.Children.Add(startBtn);
        tests.Children.Add(test);
        tests.Children.Add(pollingResult);
        tests.Children.Add(clickResult);

        var watch = Stopwatch.StartNew();
        var rawStampsMs = new List<double>();
        var fallbackStampsMs = new List<double>();
        var clicks = new List<long>();
        var pollingRunning = false;
        var rawAvailable = false;
        var lastPollingHz = 0;
        var testEndsAtMs = 0.0;

        void FinishPolling()
        {
            pollingRunning = false;
            startBtn.IsEnabled = true;
            startBtn.Content = "▶ Começar teste de polling (5 segundos)";
            var stamps = rawAvailable && rawStampsMs.Count >= 30 ? rawStampsMs : fallbackStampsMs;
            var hz = MouseRules.EstimatePollingHz(stamps);
            lastPollingHz = hz;
            if (hz <= 0)
            {
                pollingResult.Text = "⚠️ Poucos relatórios pra medir. Tenta de novo: círculos contínuos e rápidos os 5 segundos inteiros, sem parar nas bordas.";
                return;
            }
            var source = rawAvailable && rawStampsMs.Count >= 30
                ? $"{stamps.Count} relatórios crus do mouse"
                : $"{stamps.Count} eventos da tela (aproximação — o Windows junta eventos, então subestima)";
            pollingResult.Text = $"Polling estimado: ~{hz} Hz ({source}) · {MouseRules.PollingAdvice(hz)}";
            if (!rawAvailable && hz < 500)
                pollingResult.Text += "\n⚠️ Leitura pela tela costuma travar perto do Hz do monitor (~60–165). Se o driver Delux está em 1000 Hz, confia no driver — esse número aqui é o teto da tela, não do mouse.";
        }

        var pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        pollTimer.Tick += (_, _) =>
        {
            if (!pollingRunning) { pollTimer.Stop(); return; }
            var left = Math.Max(0, (testEndsAtMs - watch.Elapsed.TotalMilliseconds) / 1000);
            startBtn.Content = $"Medindo… move em círculos ({left:0.0}s)";
            if (left <= 0) { pollTimer.Stop(); FinishPolling(); }
        };
        startBtn.Click += (_, _) =>
        {
            rawStampsMs.Clear();
            fallbackStampsMs.Clear();
            pollingRunning = true;
            startBtn.IsEnabled = false;
            testEndsAtMs = watch.Elapsed.TotalMilliseconds + 5000;
            pollingResult.Text = "Medindo… círculos contínuos e rápidos dentro da caixa, sem clicar.";
            pollTimer.Start();
        };
        test.MouseMove += (_, _) =>
        {
            if (pollingRunning) fallbackStampsMs.Add(watch.Elapsed.TotalMilliseconds);
        };
        test.MouseLeftButtonDown += (_, _) =>
        {
            if (pollingRunning) return;
            clicks.Add(watch.ElapsedMilliseconds);
            if (clicks.Count > 1)
            {
                var gap = clicks[^1] - clicks[^2];
                clickResult.Text = MouseRules.DoubleClickSuspect(gap)
                    ? $"⚠️ Clique duplo suspeito ({gap} ms entre cliques) — pode ser debounce/switch. Testa de novo devagar."
                    : $"Clique ok ({gap} ms desde o anterior). Total: {clicks.Count} cliques.";
            }
            else clickResult.Text = "Clique registrado. Clica de novo pra medir o intervalo.";
        };

        // Raw Input: registra ao abrir, remove ao fechar (só leitura).
        HwndSource? source = null;
        IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmInput && pollingRunning)
            {
                try
                {
                    uint size = 0;
                    GetRawInputData(lParam, RidInput, IntPtr.Zero, ref size, 24);
                    if (size >= 48)
                    {
                        var buffer = Marshal.AllocHGlobal((int)size);
                        try
                        {
                            if (GetRawInputData(lParam, RidInput, buffer, ref size, 24) == size &&
                                Marshal.ReadInt32(buffer, 0) == 0) // RIM_TYPEMOUSE
                            {
                                var lastX = Marshal.ReadInt32(buffer, 36);
                                var lastY = Marshal.ReadInt32(buffer, 40);
                                if (lastX != 0 || lastY != 0)
                                    rawStampsMs.Add(watch.Elapsed.TotalMilliseconds);
                            }
                        }
                        finally { Marshal.FreeHGlobal(buffer); }
                    }
                }
                catch { /* fallback MouseMove continua */ }
            }
            return IntPtr.Zero;
        }
        window.Loaded += (_, _) =>
        {
            try
            {
                var handle = new WindowInteropHelper(window).Handle;
                source = HwndSource.FromHwnd(handle);
                source?.AddHook(Hook);
                var devices = new[]
                {
                    new RawInputDevice { UsagePage = 0x01, Usage = 0x02, Flags = RidevInputSink, Target = handle }
                };
                rawAvailable = RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf<RawInputDevice>());
            }
            catch { rawAvailable = false; }
            RefreshBattery();
        };
        window.Closed += (_, _) =>
        {
            pollTimer.Stop();
            try
            {
                source?.RemoveHook(Hook);
                var devices = new[]
                {
                    new RawInputDevice { UsagePage = 0x01, Usage = 0x02, Flags = RidevRemove, Target = IntPtr.Zero }
                };
                RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf<RawInputDevice>());
            }
            catch { /* fechando */ }
        };

        var historyPath = Path.Combine(Path.GetDirectoryName(_settingsPath)!, "mouse-tests.json");
        tests.Children.Add(Sub("Histórico de testes"));
        var hist = Note("");
        void ShowHistory()
        {
            try
            {
                var l = File.Exists(historyPath) ? ProfileFile.Read<List<MouseRules.MouseTest>>(historyPath) : [];
                hist.Text = l.Count == 0 ? "Sem testes salvos."
                    : string.Join("\n", l.TakeLast(8).Select(x =>
                        $"• {x.When}: ~{x.PollingHz} Hz · {x.Clicks} cliques · double suspeito {x.DoubleSuspects} · intervalo médio {x.AvgClickGapMs:0} ms"));
            }
            catch { hist.Text = "Histórico indisponível."; }
        }
        var saveTest = new Button
        {
            Content = "Salvar teste no histórico", HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 8, 0, 6)
        };
        saveTest.Click += (_, _) =>
        {
            try
            {
                var gaps = clicks.Zip(clicks.Skip(1), (a, b) => b - a).ToList();
                var l = File.Exists(historyPath) ? ProfileFile.Read<List<MouseRules.MouseTest>>(historyPath) : [];
                l.Add(new MouseRules.MouseTest(DateTime.Now.ToString("dd/MM HH:mm"), lastPollingHz, clicks.Count,
                    gaps.Count(g => MouseRules.DoubleClickSuspect(g)), gaps.Count > 0 ? gaps.Average() : 0));
                Directory.CreateDirectory(Path.GetDirectoryName(historyPath)!);
                ProfileFile.Write(historyPath, l);
                ShowHistory();
            }
            catch (Exception e) { hist.Text = e.Message; }
        };
        tests.Children.Add(saveTest);
        tests.Children.Add(hist);
        ShowHistory();

        // ============ Perfis ============
        var profiles = Section(L("Perfis de mouse", "Mouse profiles"));
        profiles.Children.Add(Note("Perfil salvo usa o DPI/sens da aba Calculadora e o polling do último teste (ou 1000 Hz). Arquivo próprio — não toca nos perfis de áudio."));
        var nameBox = new TextBox { Text = "CS2 Competitivo", MinHeight = 38, FontSize = 15, Margin = new Thickness(0, 4, 0, 0) };
        profiles.Children.Add(Sub("Nome do perfil"));
        profiles.Children.Add(nameBox);
        var saved = Note("");
        void ShowProfiles()
        {
            try
            {
                var list = File.Exists(MouseProfilesPath)
                    ? ProfileFile.Read<List<MouseRules.MouseProfile>>(MouseProfilesPath) : [];
                saved.Text = list.Count == 0 ? "Nenhum perfil de mouse salvo ainda."
                    : string.Join("\n", list.Select(p =>
                        $"• {p.Name}: {p.Dpi} DPI · sens {p.Cs2Sens:0.00} · eDPI {MouseRules.Edpi(p.Dpi, p.Cs2Sens):0} · {MouseRules.Cm360(p.Dpi, p.Cs2Sens):0.0} cm/360 · {p.PollingHz} Hz · LOD {p.LodMm} mm · debounce {p.DebounceMs} ms"));
            }
            catch { saved.Text = "Não consegui ler perfis de mouse."; }
        }
        var save = new Button
        {
            Content = L("Salvar perfil de mouse atual", "Save mouse profile"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 6)
        };
        save.Click += (_, _) =>
        {
            try
            {
                var dpi = int.TryParse(dpiBox.Text, out var d) ? d : 800;
                var sens = double.TryParse(sensBox.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 1;
                var list = File.Exists(MouseProfilesPath)
                    ? ProfileFile.Read<List<MouseRules.MouseProfile>>(MouseProfilesPath) : [];
                list.RemoveAll(p => p.Name.Equals(nameBox.Text.Trim(), StringComparison.OrdinalIgnoreCase));
                list.Add(new MouseRules.MouseProfile(nameBox.Text.Trim(), dpi, sens, lastPollingHz > 0 ? lastPollingHz : 1000));
                Directory.CreateDirectory(Path.GetDirectoryName(MouseProfilesPath)!);
                ProfileFile.Write(MouseProfilesPath, list);
                ShowProfiles();
            }
            catch (Exception error) { saved.Text = error.Message; }
        };
        profiles.Children.Add(save);
        profiles.Children.Add(saved);
        ShowProfiles();

        profiles.Children.Add(Sub("Perfis por jogo (benchmark pros, troca manual)"));
        profiles.Children.Add(Note("Clicar num preset preenche a Calculadora e o nome do perfil — nada muda no jogo sozinho."));
        var guide = Note("");
        foreach (var preset in MouseRules.GamePresets)
        {
            var b = new Button
            {
                Content = $"{preset.Name} — {preset.Dpi} DPI · sens {preset.Cs2Sens:0.00} · {preset.PollingHz} Hz",
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0)
            };
            b.Click += (_, _) =>
            {
                dpiBox.Text = preset.Dpi.ToString();
                sensBox.Text = preset.Cs2Sens.ToString("0.00", CultureInfo.InvariantCulture);
                nameBox.Text = preset.Name;
                guide.Text = MouseRules.GuideFor(preset);
            };
            profiles.Children.Add(b);
        }
        profiles.Children.Add(guide);
        profiles.Children.Add(Note("Guia rápido: DPI 400/800, polling 1000 Hz (2000 só se FPS não cair), LOD 1 mm, debounce 4 ms (0–2 rápido mas double-click se switch gasto, 8+ seguro mas clique mais lento). Aceleração e angle snapping OFF no driver."));

        profiles.Children.Add(Sub("Exportar / importar"));
        var exportBtn = new Button
        {
            Content = "Exportar perfis de mouse (JSON)", HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 8, 0)
        };
        exportBtn.Click += (_, _) =>
        {
            var d = new SaveFileDialog { Filter = "JSON|*.json", FileName = "zeus-mouse-perfis.json" };
            if (d.ShowDialog(window) == true && File.Exists(MouseProfilesPath))
                File.Copy(MouseProfilesPath, d.FileName, true);
        };
        var importBtn = new Button
        {
            Content = "Importar perfis de mouse (JSON)", HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 0, 0)
        };
        importBtn.Click += (_, _) =>
        {
            var d = new OpenFileDialog { Filter = "JSON|*.json" };
            if (d.ShowDialog(window) == true)
            {
                var l = ProfileFile.Read<List<MouseRules.MouseProfile>>(d.FileName);
                Directory.CreateDirectory(Path.GetDirectoryName(MouseProfilesPath)!);
                ProfileFile.Write(MouseProfilesPath, l);
                ShowProfiles();
            }
        };
        var ioRow = new WrapPanel();
        ioRow.Children.Add(exportBtn);
        ioRow.Children.Add(importBtn);
        profiles.Children.Add(ioRow);

        // ============ Delay / spin-out ============
        var delay = Section("Delay e spin-out — diagnóstico");
        delay.Children.Add(Sub("Diagnóstico de delay — passo a passo"));
        foreach (var step in MouseRules.DelayDiagnosis) delay.Children.Add(Note(step));
        delay.Children.Add(Sub("Anti-spin-out (sensor olhando pro céu)"));
        foreach (var step in MouseRules.AntiSpinout) delay.Children.Add(Note("• " + step));
        delay.Children.Add(Sub("Teste guiado antes/depois"));
        delay.Children.Add(Note("1) Limpa a lente. 2) Polling 1000 Hz. 3) Receiver perto do pad. 4) Bateria acima de 30%. 5) Flicks rápidos de 180° no pad e no CS2. Anota antes/depois no histórico da aba Testes — se zerou, era config/rádio; se continua no cabo, pad fosco e lente limpa, é sensor/firmware."));

        AddSection("Visão geral", overview);
        AddSection("Calculadora", calcSection);
        AddSection("Testes", tests);
        AddSection("Perfis", profiles);
        AddSection("Delay / Spin-out", delay);
        Select(overview);

        window.Show();
    }
}
