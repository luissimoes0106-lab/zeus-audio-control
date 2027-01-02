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

    // Diagnóstico delay/spin-out (Delux M900 Pro PAW3395 650 IPS/50G:
    // spin-out quase nunca é limite do sensor — é lente, LOD, superfície,
    // receiver/interferência, bateria ou polling alto demais pro PC).
    public static string[] DelayDiagnosis =>
    [
        "1) Receiver longe/atrás do PC ou em USB 3.0: usa extensor, dongle 15-30 cm do mousepad, linha de vista, longe de roteador. USB 3.0 gera ruído 2.4 GHz.",
        "2) Polling 4K/8K pesando CPU: testa 1000 Hz. Se FPS/frame-time melhorar, delay era polling. 1000 Hz = padrão pro; 2000 só se não cair FPS.",
        "3) Motion Sync: a 1000 Hz custa ~0,5 ms; desliga pra menor delay ou sobe polling pra 2000+ com ele ligado. Testa os dois.",
        "4) Ripple/smoothing e DPI alto: fica 400/800/1600 DPI. DPI gigante entra smoothing e piora microajuste.",
        "5) Angle snapping e aceleração no driver Delux: OFF sempre (raw input do CS2 não remove isso).",
        "6) Debounce: 4 ms equilíbrio; 1-2 ms clique mais rápido com risco double-click; 8+ ms clique lento.",
        "7) Bateria baixa e sleep: abaixo de ~20% carrega; sleep timer maior em partida. Bateria 400 mAh: ~65 h a 1K, ~30 h a 2K/4K/8K.",
        "8) Windows: aceleração OFF, ponteiro 6/11, energia Alto desempenho, suspensão seletiva USB desligada.",
        "9) Teste cabo USB 5 min: se delay some no cabo, é rádio/receiver; se continua, é config/superfície/sensor.",
    ];
    public static string[] AntiSpinout =>
    [
        "Limpa lente do sensor (flash do celular, ar seco): 1 fio de cabelo faz PAW3395 olhar pro céu.",
        "LOD: 1 mm normal; se pad macio grosso, skate grosso ou tilt ao resetar, testa 2 mm — LOD baixo demais perde foco no swipe.",
        "Superfície: pad tecido fosco liso; vidro/brilho/estampa forte confunde sensor. Testa folha fosca pra separar pad de sensor.",
        "Skates: confere se não descolou/empilhou; altura irregular muda foco no meio do flick.",
        "Receiver perto + bateria carregada + polling 1000 Hz no teste: elimina rádio e CPU da equação.",
        "Se spin-out continua lento, limpo, pad fosco, cabo e 1000 Hz: aí sim suspeita sensor/firmware — garantia.",
    ];
    public static string BatteryAdvice(int? percent, bool charging) => percent switch
    {
        null => "Bateria não lida: acorda o mouse (mexe), confere receiver 2.4G e tenta de novo. No cabo, nível congela — desliga/liga na chave pra remediar.",
        _ when charging => $"Carregando ({percent}% última medição; nível congela no cabo, desliga/liga pra atualizar).",
        <= 15 => $"⚠️ Bateria {percent}% — carrega antes de partida, bateria baixa causa dropout/delay.",
        <= 30 => $"Bateria {percent}% — ok pra jogar, carrega depois.",
        _ => $"Bateria {percent}% — tranquilo."
    };
    // Report HID M900 Pro: 03 3d 40 <estado> <percent> (estado 2=cheio,3=carregando)
    public static (int Percent, bool Charging)? ParseDeluxPower(ReadOnlySpan<byte> b) =>
        b.Length >= 5 && b[0]==0x03 && b[1]==0x3d && b[2]==0x40 && b[4] is >=1 and <=100
            ? (b[3]==2 ? 100 : b[4], b[3]==3) : null;
    // Polling pela mediana dos intervalos entre relatórios (ms).
    // Mediana ignora pausas/bordas; exige amostra mínima pra não inventar
    // número. Eventos de tela (MouseMove) são juntados pelo Windows e
    // subestimam — a UI avisa; Raw Input conta relatório de verdade.
    public static int EstimatePollingHz(IReadOnlyList<double> stampsMs)
    {
        if (stampsMs.Count < 31) return 0;
        var intervals = new List<double>();
        for (var i = 1; i < stampsMs.Count; i++)
        {
            var gap = stampsMs[i] - stampsMs[i - 1];
            if (gap > 0 && gap <= 50) intervals.Add(gap);
        }
        if (intervals.Count < 30) return 0;
        intervals.Sort();
        var median = intervals[intervals.Count / 2];
        if (median <= 0) return 0;
        return Math.Clamp((int)Math.Round(1000 / median), 30, 9000);
    }

    public static string PollingAdvice(int hz) => hz switch
    {
        <= 0 => "mede no teste abaixo",
        < 500 => "baixo pra FPS — sobe pra 1000 Hz no driver do mouse",
        < 1000 => "ok; 1000 Hz é o padrão dos pros",
        <= 2000 => "ótimo pra FPS",
        _ => "acima de 2000 Hz ganha fração de ms e pesa CPU/bateria; se FPS cair, volta pra 1000"
    };
}
