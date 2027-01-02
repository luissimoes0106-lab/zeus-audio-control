namespace ZeusAudioControl;

// Mouse FPS: só matemática e leitura de estado. Nada de macro, injeção,
// memória de jogo ou alteração de sensibilidade dentro de jogo — sem
// risco de ban. ZEUS de áudio/mic/perfis/rota/conta/tema intacto.
public static class MouseRules
{
    public sealed record MouseProfile(string Name, int Dpi, double Cs2Sens, int PollingHz,
        string Game = "CS2", int LodMm = 1, int DebounceMs = 4);
    public sealed record MouseTest(string When, int PollingHz, int Clicks, int DoubleSuspects, double AvgClickGapMs);

    // Presets por jogo (benchmark pros): troca manual, nada automático no jogo.
    public static MouseProfile[] GamePresets =>
    [
        new("CS2 Competitivo", 800, 1.0, 1000, "CS2", 1, 4),
        new("Valorant", 800, 0.31, 1000, "Valorant", 1, 4),
        new("Apex Legends", 800, 1.0, 1000, "Apex", 1, 4),
        new("Overwatch 2", 800, 3.33, 1000, "Overwatch", 1, 4),
        new("AWP / braço", 400, 1.8, 1000, "CS2", 1, 6),
        new("Desktop / call", 1600, 1.0, 500, "Desktop", 2, 8),
    ];

    public static string GuideFor(MouseProfile p) =>
        $"{p.Game}: {p.Dpi} DPI · polling {p.PollingHz} Hz · LOD {p.LodMm} mm · debounce {p.DebounceMs} ms — " +
        (p.PollingHz >= 4000 ? "polling alto pesa CPU/bateria; se FPS cair, volta 1000 Hz." :
         p.DebounceMs <= 2 ? "debounce baixo = clique rápido, risco double-click se switch gasto." :
         "equilíbrio competitivo sem zoar FPS.");

    public static double Edpi(int dpi, double sens) => dpi * sens;

    // CS2: 0.022 graus por count em sens 1 (m_yaw padrão).
    public static double Cm360(int dpi, double sens) =>
        dpi <= 0 || sens <= 0 ? 0 : 2.54 * 360 / (dpi * sens * 0.022);

    public static double SensForEdpi(int dpi, double edpi) => dpi <= 0 ? 0 : edpi / dpi;

    // Conversores mantendo o mesmo cm/360 (fatores padrão da comunidade).
    public static double Cs2ToValorant(double cs2) => cs2 / 3.18;
    public static double ValorantToCs2(double valorant) => valorant * 3.18;
    public static double Cs2ToApex(double cs2) => cs2; // mesmo yaw do CS2
    public static double Cs2ToOverwatch(double cs2) => cs2 * 3.33;

    public static string EdpiBand(double edpi) => edpi switch
    {
        <= 0 => "—",
        < 600 => "bem baixa (braço, AWP)",
        < 1000 => "faixa dos pros CS2 (mediana ~800)",
        < 1400 => "alta (pulso)",
        _ => "muito alta — difícil microajuste"
    };

    // Windows: MouseSensitivity 10 = 6/11 (1:1); MouseSpeed != 0 = aceleração ligada.
    public static bool PointerOneToOne(int? sensitivity) => sensitivity == 10;
    public static bool AccelerationOn(string? mouseSpeed) =>
        !string.IsNullOrWhiteSpace(mouseSpeed) && mouseSpeed.Trim() != "0";

    public static bool DoubleClickSuspect(double intervalMs) => intervalMs is > 0 and < 80;

    public static string PollingAdvice(int hz) => hz switch
    {
        <= 0 => "mede no teste abaixo",
        < 500 => "baixo pra FPS — sobe pra 1000 Hz no driver do mouse",
        < 1000 => "ok; 1000 Hz é o padrão dos pros",
        <= 2000 => "ótimo pra FPS",
        _ => "acima de 2000 Hz ganha fração de ms e pesa CPU/bateria; se FPS cair, volta pra 1000"
    };
}
