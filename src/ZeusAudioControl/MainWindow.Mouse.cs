using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZeusAudioControl;

// Seção Mouse FPS (Delux M900 Pro e qualquer mouse): calculadora de
// sensibilidade, checklist seguro lendo estado real do Windows, teste
// de polling/clique e perfis de mouse salvos. Não altera jogo, não
// injeta nada, sem macro — zero risco de ban. Áudio intacto.
public partial class MainWindow
{
    private string MouseProfilesPath =>
        Path.Combine(Path.GetDirectoryName(_settingsPath)!, "mouse-profiles.json");

    private void Mouse_Click(object sender, RoutedEventArgs e) => OpenMouse();

    private void OpenMouse()
    {
        var (window, body) = BrandWindow(L("Mouse FPS", "FPS mouse"));
        window.Width = 560; window.Height = 720;
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var stack = new StackPanel();
        scroll.Content = stack;
        body.Children.Add(scroll);

        TextBlock Title(string t) => new() { Text = t, FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 4), TextWrapping = TextWrapping.Wrap };
        TextBlock Note(string t) => new() { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };

        stack.Children.Add(Note(L(
            "Objetivo FPS, sem nada zoado: sem macro, sem injeção, sem mexer no jogo. Só sensibilidade certa, Windows limpo e teste do mouse. Teu Delux M900 Pro (PAW3395, até 8000 Hz, ~63 g) já é mouse de sobra — DPI/polling/LOD se ajustam no driver oficial Delux.",
            "FPS only, nothing shady: no macros, no injection, no game tampering.")));

        // Checklist com estado real do Windows (só leitura).
        stack.Children.Add(Title(L("Checklist seguro (estado real do Windows)", "Safe checklist")));
        try
        {
            using var mouse = Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse");
            var speed = mouse?.GetValue("MouseSpeed")?.ToString();
            var sensitivity = int.TryParse(mouse?.GetValue("MouseSensitivity")?.ToString(), out var s) ? s : (int?)null;
            stack.Children.Add(Note(MouseRules.AccelerationOn(speed)
                ? "⚠️ Aceleração do Windows LIGADA (Aprimorar precisão do ponteiro). CS2 lê raw input e ignora, mas desktop/outros jogos não — desliga em Configurações → Mouse → Opções adicionais."
                : "✅ Aceleração do Windows desligada (Aprimorar precisão do ponteiro off)."));
            stack.Children.Add(Note(MouseRules.PointerOneToOne(sensitivity)
                ? "✅ Velocidade do ponteiro 6/11 (1:1)."
                : $"⚠️ Velocidade do ponteiro fora do 6/11 (valor {sensitivity?.ToString() ?? "?"}). Padrão 1:1 é o 6º risquinho."));
        }
        catch { stack.Children.Add(Note("Não consegui ler o estado do mouse no Windows.")); }
        stack.Children.Add(Note("• CS2 já usa raw input sempre (sem comando). Aceleração/angle snapping se desligam no driver Delux.\n• Polling: 1000 Hz padrão dos pros; 2000+ só se FPS não cair. 8K pesa CPU e bateria.\n• DPI 400 ou 800 + sens pra eDPI ~800. DPI alto não é melhor, só muda a conta.\n• LOD 1 mm no driver Delux. Receiver 2.4G perto do mouse, longe de roteador/USB 3.0.\n• Plano de energia Alto desempenho e suspensão seletiva USB desligada evitam microcortes."));

        // Calculadora.
        stack.Children.Add(Title(L("Calculadora de sensibilidade", "Sensitivity calculator")));
        var dpiBox = new TextBox { Text = "800" };
        var sensBox = new TextBox { Text = "1.0" };
        var result = Note("");
        void Calc()
        {
            var dpi = int.TryParse(dpiBox.Text, out var d) ? d : 0;
            var sens = double.TryParse(sensBox.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
            var edpi = MouseRules.Edpi(dpi, sens);
            result.Text = edpi <= 0 ? "Preenche DPI e sens do CS2." :
                $"eDPI {edpi:0} ({MouseRules.EdpiBand(edpi)}) · {MouseRules.Cm360(dpi, sens):0.0} cm/360\n" +
                $"Mesma mira: Valorant {MouseRules.Cs2ToValorant(sens):0.000} · Apex {MouseRules.Cs2ToApex(sens):0.00} · Overwatch {MouseRules.Cs2ToOverwatch(sens):0.00}\n" +
                $"Pra eDPI 800 nesse DPI: sens CS2 {MouseRules.SensForEdpi(dpi, 800):0.00}";
        }
        dpiBox.TextChanged += (_, _) => Calc();
        sensBox.TextChanged += (_, _) => Calc();
        stack.Children.Add(Note("DPI do mouse:")); stack.Children.Add(dpiBox);
        stack.Children.Add(Note("Sensibilidade no CS2:")); stack.Children.Add(sensBox);
        stack.Children.Add(result); Calc();

        // Teste polling/clique.
        stack.Children.Add(Title(L("Teste de polling e clique", "Polling & click test")));
        var test = new Border
        {
            Height = 110, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 4, 0, 4),
            Background = new SolidColorBrush(Color.FromRgb(24, 24, 28)),
            Child = new TextBlock { Text = "Move o mouse rápido aqui dentro e clica várias vezes", Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        var testResult = Note("Polling estimado aparece aqui (o Windows junta eventos, então é aproximação).");
        var moves = new List<long>(); var clicks = new List<long>(); var watch = Stopwatch.StartNew();
        test.MouseMove += (_, _) =>
        {
            moves.Add(watch.ElapsedMilliseconds);
            moves.RemoveAll(t => watch.ElapsedMilliseconds - t > 1000);
            testResult.Text = $"Polling estimado: ~{moves.Count} Hz · {MouseRules.PollingAdvice(moves.Count)}";
        };
        test.MouseLeftButtonDown += (_, _) =>
        {
            clicks.Add(watch.ElapsedMilliseconds);
            if (clicks.Count > 1)
            {
                var gap = clicks[^1] - clicks[^2];
                testResult.Text = MouseRules.DoubleClickSuspect(gap)
                    ? $"⚠️ Clique duplo suspeito ({gap} ms entre cliques) — pode ser debounce/switch. Testa de novo devagar."
                    : $"Clique ok ({gap} ms desde o anterior). Total: {clicks.Count} cliques.";
            }
        };
        stack.Children.Add(test); stack.Children.Add(testResult);

        // Perfis de mouse salvos (arquivo próprio, não toca perfis de áudio).
        stack.Children.Add(Title(L("Perfis de mouse", "Mouse profiles")));
        var nameBox = new TextBox { Text = "CS2 Competitivo" };
        var saved = Note("");
        void ShowProfiles()
        {
            try
            {
                var list = File.Exists(MouseProfilesPath)
                    ? ProfileFile.Read<List<MouseRules.MouseProfile>>(MouseProfilesPath) : [];
                saved.Text = list.Count == 0 ? "Nenhum perfil de mouse salvo ainda."
                    : string.Join("\n", list.Select(p =>
                        $"• {p.Name}: {p.Dpi} DPI · sens {p.Cs2Sens:0.00} · eDPI {MouseRules.Edpi(p.Dpi, p.Cs2Sens):0} · {MouseRules.Cm360(p.Dpi, p.Cs2Sens):0.0} cm/360 · {p.PollingHz} Hz"));
            }
            catch { saved.Text = "Não consegui ler perfis de mouse."; }
        }
        var save = new Button { Content = L("Salvar perfil de mouse atual", "Save mouse profile"), Margin = new Thickness(0, 8, 0, 0) };
        save.Click += (_, _) =>
        {
            try
            {
                var dpi = int.TryParse(dpiBox.Text, out var d) ? d : 800;
                var sens = double.TryParse(sensBox.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 1;
                var list = File.Exists(MouseProfilesPath)
                    ? ProfileFile.Read<List<MouseRules.MouseProfile>>(MouseProfilesPath) : [];
                list.RemoveAll(p => p.Name.Equals(nameBox.Text.Trim(), StringComparison.OrdinalIgnoreCase));
                list.Add(new MouseRules.MouseProfile(nameBox.Text.Trim(), dpi, sens, moves.Count > 0 ? moves.Count : 1000));
                Directory.CreateDirectory(Path.GetDirectoryName(MouseProfilesPath)!);
                ProfileFile.Write(MouseProfilesPath, list);
                ShowProfiles();
            }
            catch (Exception error) { saved.Text = error.Message; }
        };
        stack.Children.Add(Note("Nome do perfil:")); stack.Children.Add(nameBox);
        stack.Children.Add(save); stack.Children.Add(saved); ShowProfiles();

        // Benchmark: presets por jogo + guia + histórico + export/import + Delux.
        stack.Children.Add(Title("Perfis por jogo (benchmark pros, troca manual)"));
        foreach (var preset in MouseRules.GamePresets)
        {
            var b = new Button { Content = $"{preset.Name} — {preset.Dpi} DPI · {preset.PollingHz} Hz", Margin = new Thickness(0,4,0,0) };
            b.Click += (_,_) => { dpiBox.Text = preset.Dpi.ToString(); sensBox.Text = preset.Cs2Sens.ToString("0.00", CultureInfo.InvariantCulture); nameBox.Text = preset.Name; saved.Text = MouseRules.GuideFor(preset); };
            stack.Children.Add(b);
        }
        stack.Children.Add(Note("Guia rápido: DPI 400/800, polling 1000 Hz (2000 só se FPS não cair), LOD 1 mm, debounce 4 ms (0-2 rápido mas double-click se switch gasto, 8+ seguro mas clique mais lento). Aceleração e angle snapping OFF no driver."));
        stack.Children.Add(Title("Driver Delux M900 Pro — passo a passo"));
        stack.Children.Add(Note("1) Abre driver oficial Delux  2) DPI: deixa só 400 e 800 ativos  3) Polling 1000 Hz (8K só com receiver 8K e testando FPS)  4) LOD 1 mm  5) Debounce 4 ms  6) Aceleração/angle snapping OFF  7) Salva na memória do mouse e fecha o driver — ZEUS não precisa dele aberto jogando."));
        var historyPath = Path.Combine(Path.GetDirectoryName(_settingsPath)!, "mouse-tests.json");
        var hist = Note("");
        void ShowHistory(){ try{ var l = File.Exists(historyPath) ? ProfileFile.Read<List<MouseRules.MouseTest>>(historyPath) : []; hist.Text = l.Count==0 ? "Sem testes salvos." : string.Join("\n", l.TakeLast(5).Select(x=>$"• {x.When}: ~{x.PollingHz} Hz · {x.Clicks} cliques · double suspeito {x.DoubleSuspects} · intervalo médio {x.AvgClickGapMs:0} ms")); }catch{ hist.Text="Histórico indisponível."; } }
        var saveTest = new Button { Content = "Salvar teste no histórico", Margin = new Thickness(0,8,0,0) };
        saveTest.Click += (_,_) => { try{ var gaps = clicks.Zip(clicks.Skip(1),(a,b)=>b-a).ToList(); var l = File.Exists(historyPath) ? ProfileFile.Read<List<MouseRules.MouseTest>>(historyPath) : []; l.Add(new MouseRules.MouseTest(DateTime.Now.ToString("dd/MM HH:mm"), moves.Count, clicks.Count, gaps.Count(g=>MouseRules.DoubleClickSuspect(g)), gaps.Count>0?gaps.Average():0)); ProfileFile.Write(historyPath,l); ShowHistory(); }catch(Exception e){ hist.Text=e.Message; } };
        stack.Children.Add(saveTest); stack.Children.Add(hist); ShowHistory();
        var exportBtn = new Button { Content = "Exportar perfis de mouse (JSON)", Margin = new Thickness(0,8,0,0) };
        exportBtn.Click += (_,_) => { var d=new Microsoft.Win32.SaveFileDialog{Filter="JSON|*.json",FileName="zeus-mouse-perfis.json"}; if(d.ShowDialog()==true && File.Exists(MouseProfilesPath)) File.Copy(MouseProfilesPath,d.FileName,true); };
        var importBtn = new Button { Content = "Importar perfis de mouse (JSON)", Margin = new Thickness(0,4,0,0) };
        importBtn.Click += (_,_) => { var d=new Microsoft.Win32.OpenFileDialog{Filter="JSON|*.json"}; if(d.ShowDialog()==true){ var l=ProfileFile.Read<List<MouseRules.MouseProfile>>(d.FileName); ProfileFile.Write(MouseProfilesPath,l); ShowProfiles(); } };
        stack.Children.Add(exportBtn); stack.Children.Add(importBtn);

        // 0.17: bateria real Delux + diagnóstico delay/spin-out.
        stack.Children.Add(Title("Bateria do Delux M900 Pro (leitura real)"));
        var battery = Note("Lendo bateria pelo receiver 2.4G… mexe o mouse pra acordar.");
        stack.Children.Add(battery);
        _ = DeluxBatteryReader.ReadAsync().ContinueWith(task =>
            Dispatcher.Invoke(() => battery.Text = task.Result is { } b
                ? $"🔋 {MouseRules.BatteryAdvice(b.Percent, b.Charging)}"
                : MouseRules.BatteryAdvice(null, false)));
        stack.Children.Add(Title("Diagnóstico de delay — passo a passo"));
        foreach (var step in MouseRules.DelayDiagnosis) stack.Children.Add(Note(step));
        stack.Children.Add(Title("Anti-spin-out (sensor olhando pro céu)"));
        foreach (var step in MouseRules.AntiSpinout) stack.Children.Add(Note("• " + step));
        stack.Children.Add(Note("Teste guiado: 1) limpa lente 2) polling 1000 Hz 3) receiver perto 4) bateria >30% 5) flicks rápidos 180° no pad e no CS2. Anota antes/depois no histórico de testes acima — se zerou, era config/rádio; se continua no cabo, pad fosco e lente limpa, é sensor/firmware."));
        stack.Children.Add(Note("Config braba recomendada M900 Pro: 800 DPI · 1000 Hz (2000 só testando FPS) · LOD 1 mm (2 mm se spin-out em pad macio) · debounce 4 ms · motion sync OFF a 1000 Hz / ON a 2000+ · ripple OFF · angle snapping OFF · aceleração OFF · sensor HP · sleep 10+ min · receiver no extensor perto do pad."));
        window.Show();
    }
}
