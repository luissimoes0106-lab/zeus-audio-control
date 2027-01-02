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
        window.Show();
    }
}
