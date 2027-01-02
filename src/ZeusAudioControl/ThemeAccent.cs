namespace ZeusAudioControl;

/// <summary>Tema de cor do ZEUS: fundo escuro/preto sempre; muda logo + destaque.</summary>
public sealed record ThemeAccent(
    string Key, string Name, string Logo,
    string Accent, string AccentDark, string AccentSoft, string AccentBorder,
    string HeroStart, string HeroEnd, string ActiveStart, string ActiveEnd)
{
    public static readonly ThemeAccent[] All =
    [
        new("vermelho", "Vermelho", "Assets/logo-vermelho.png",
            "#ED173C", "#B92D40", "#3D2530", "#743341", "#32151C", "#4C101E", "#9E1630", "#321018"),
        new("roxo", "Roxo", "Assets/logo-roxo.png",
            "#A855F7", "#7C3AED", "#2E2140", "#5B3A8A", "#241436", "#3B1454", "#6D28D9", "#241036"),
        new("amarelo", "Amarelo", "Assets/logo-amarelo.png",
            "#FACC15", "#A16207", "#3A3319", "#8A6D1F", "#2E2708", "#4A3A06", "#854D0E", "#2E2408"),
        new("azul", "Azul", "Assets/logo-azul.png",
            "#38BDF8", "#0369A1", "#1B2E40", "#2A5A7A", "#0C2436", "#0A3550", "#075985", "#0B2233"),
        new("verde", "Verde", "Assets/logo-verde.png",
            "#22C55E", "#15803D", "#1B3524", "#2A6B3F", "#0E2A18", "#0B3D1E", "#166534", "#0D2A17"),
    ];

    public static ThemeAccent Default => All[0];

    // Regra do Luis (0.13.4): predominante PRETO + segunda cor = tema.
    // Todo stop de gradiente deriva da cor do tema misturada com preto —
    // nenhum stop fixo da cor anterior (o meio dos gradientes continuava
    // vermelho no tema roxo/amarelo). Neutros sao cinza puro (R=G=B).
    private static (int R, int G, int B) Rgb(string hex) => (
        Convert.ToInt32(hex[1..3], 16), Convert.ToInt32(hex[3..5], 16), Convert.ToInt32(hex[5..7], 16));

    /// <summary>Mistura a cor com preto: factor 0 = preto, 1 = cor cheia.</summary>
    public static string Shade(string hex, double factor)
    {
        var (r, g, b) = Rgb(hex);
        return $"#{(int)Math.Round(r * factor):X2}{(int)Math.Round(g * factor):X2}{(int)Math.Round(b * factor):X2}";
    }

    /// <summary>Stops do hero: preto tingido so da cor do tema.</summary>
    public string[] HeroStops => [HeroStart, Shade(Accent, .10), Shade(Accent, .16), HeroEnd];
    /// <summary>Stops do card ativo/botao: cor do tema -> preto tingido.</summary>
    public string[] ActiveStops => [ActiveStart, Shade(Accent, .30), ActiveEnd];
    /// <summary>Stops da barra lateral: cinza neutro -> preto tingido do tema.</summary>
    public string[] SidebarStops => ["#1C1C20", "#0E0E11", HeroStart];

    /// <summary>Resolve a chave salva; desconhecida/vazia cai no vermelho padrão.</summary>
    public static ThemeAccent Parse(string? key) =>
        All.FirstOrDefault(t => string.Equals(t.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? Default;
}
