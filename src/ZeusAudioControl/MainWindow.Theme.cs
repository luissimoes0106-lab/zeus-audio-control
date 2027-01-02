using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZeusAudioControl;

public partial class MainWindow
{
    private ThemeAccent _theme = ThemeAccent.Default;
    private readonly List<Button> _themeButtons = [];
    // NUNCA mutar brush ja usado: o WPF congela (frozen) brushes que
    // entram em estilos/templates, mesmo os criados em codigo — mudar
    // .Color na segunda troca de tema crashava (bug 0.13.2, clique no
    // seletor). Cada aplicacao cria brushes novos e substitui o recurso;
    // DynamicResource recolhe os novos e os antigos congelados somem.

    private static string ThemeFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZeusAudioControl", "Beta07", "theme.txt");

    /// <summary>Carrega o tema salvo e monta o seletor no Dashboard. Chamar após InitializeComponent.</summary>
    private void InitializeTheme()
    {
        try { _theme = ThemeAccent.Parse(File.Exists(ThemeFile) ? File.ReadAllText(ThemeFile) : null); }
        catch { _theme = ThemeAccent.Default; }
        try { Icon = BrandImage("Zeus.ico"); } catch { }
        try { BuildThemeSelector(); ApplyTheme(_theme, save: false); }
        catch { /* tema nunca pode impedir o ZEUS de abrir */ }
    }

    private void BuildThemeSelector()
    {
        if (ThemeSelector is null) return;
        ThemeSelector.Children.Clear();
        _themeButtons.Clear();
        foreach (var theme in ThemeAccent.All)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new Image
            {
                Source = BrandImage(theme.Logo), Width = 34, Height = 34,
                Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 8, 0)
            });
            content.Children.Add(new TextBlock
            {
                Text = theme.Name, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold
            });
            var button = new Button
            {
                Content = content, Tag = theme, Padding = new Thickness(10, 6, 14, 6),
                Margin = new Thickness(0, 0, 8, 8), BorderThickness = new Thickness(2)
            };
            System.Windows.Automation.AutomationProperties.SetName(button, $"Tema {theme.Name}");
            button.Click += (_, _) => ApplyTheme(theme, save: true);
            _themeButtons.Add(button);
            ThemeSelector.Children.Add(button);
        }
    }

    private void ThemeBrush(string key, Color color) =>
        Resources[key] = new SolidColorBrush(color);

    private void ThemeGradient(string key, double x1, double y1, params (double Offset, Color Color)[] stops)
    {
        // Gradiente NOVO a cada aplicacao, com TODOS os stops derivados
        // do tema (0.13.4): clonar e trocar so as pontas deixava o meio
        // vermelho no tema roxo/amarelo. Brush novo nunca e mutado
        // depois de entrar no recurso, entao congelar nao importa.
        var gradient = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(x1, y1) };
        foreach (var (offset, color) in stops)
            gradient.GradientStops.Add(new GradientStop(color, offset));
        Resources[key] = gradient;
    }

    private void ApplyTheme(ThemeAccent theme, bool save)
    {
        // Tema e cosmetico: nenhuma falha aqui pode fechar o ZEUS
        // (crashes 0.13/0.13.2 foram exatamente neste caminho).
        try { ApplyThemeCore(theme, save); }
        catch { /* mantem tema anterior e o app aberto */ }
    }

    private void ApplyThemeCore(ThemeAccent theme, bool save)
    {
        _theme = theme;
        static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        var accent = C(theme.Accent);

        ThemeBrush("Accent", accent);
        ThemeBrush("AccentDark", C(theme.AccentDark));
        ThemeBrush("AccentSoft", C(theme.AccentSoft));
        ThemeBrush("AccentBorder", C(theme.AccentBorder));
        var hero = theme.HeroStops;
        ThemeGradient("HeroSurface", 1, 1,
            (0, C(hero[0])), (.37, C(hero[1])), (.78, C(hero[2])), (1, C(hero[3])));
        var active = theme.ActiveStops;
        ThemeGradient("ActiveSurface", 1, 1,
            (0, C(active[0])), (.63, C(active[1])), (1, C(active[2])));
        ThemeGradient("ChartFill", 0, 1,
            (0, Color.FromArgb(0x83, accent.R, accent.G, accent.B)),
            (1, Color.FromArgb(0x08, accent.R, accent.G, accent.B)));
        var sidebar = theme.SidebarStops;
        ThemeGradient("SidebarSurface", 1, 1,
            (0, C(sidebar[0])), (.43, C(sidebar[1])), (1, C(sidebar[2])));
        // Fone 3D acompanha a segunda cor do tema (sem anel vermelho
        // fixo no tema roxo) e graficos redesenham na cor nova.
        try { HeadsetView.SetThemeAccent(accent); } catch { }
        InvalidateVisual();

        OfficialLogo.Source = BrandImage(theme.Logo);
        foreach (var button in _themeButtons)
        {
            var selected = ReferenceEquals(button.Tag, theme);
            button.BorderBrush = new SolidColorBrush(C(selected ? theme.Accent : "#39393F"));
            button.Opacity = selected ? 1 : .72;
        }
        if (ThemeCurrent is not null) ThemeCurrent.Text = theme.Name;

        if (!save) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile)!);
            File.WriteAllText(ThemeFile, theme.Key);
        }
        catch { /* tema vale na sessão mesmo se não salvar */ }
    }
}
