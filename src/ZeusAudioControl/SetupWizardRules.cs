namespace ZeusAudioControl;

/// <summary>
/// Regras puras do assistente de primeira abertura (configuração guiada).
/// Sem WPF/NAudio aqui: dá para testar no projeto de testes, igual a
/// HeadsetInfo/FirstRunSeed. A tela fica em MainWindow.SetupWizard.cs.
/// </summary>
internal static class SetupWizardRules
{
    public const int StepCount = 5;

    // Estado salvo em setup-wizard.json (ao lado dos outros ajustes).
    // Quem já usa o ZEUS nunca vê o assistente sozinho: ele só abre
    // automaticamente na abertura semeada (usuário novo) e, depois de
    // concluído ou pulado, só volta pelo botão em Configurações ou pelo
    // cartão "Primeira configuração" do Dashboard.
    internal sealed record State(bool Completed, bool Skipped, DateTimeOffset? FinishedAtUtc);

    public static bool ShouldAutoOpen(bool seededFirstRun, State? state, bool uiSmoke) =>
        seededFirstRun && !uiSmoke && state is not { Completed: true } and not { Skipped: true };

    // --- Classificação de endpoints pelo nome amigável do Windows ---

    public static bool IsCableInput(string? friendlyName) =>
        Contains(friendlyName, "CABLE Input");

    public static bool IsCableOutput(string? friendlyName) =>
        Contains(friendlyName, "CABLE Output");

    // Cabo virtual genérico (VB-CABLE, Voicemeeter, Steam etc.): nunca é
    // o fone/microfone físico da pessoa, então sai das sugestões.
    public static bool IsVirtual(string? friendlyName) =>
        IsCableInput(friendlyName) || IsCableOutput(friendlyName) ||
        Contains(friendlyName, "VB-Audio") || Contains(friendlyName, "Voicemeeter") ||
        Contains(friendlyName, "Virtual") || Contains(friendlyName, "Steam Streaming");

    private static bool Contains(string? text, string part) =>
        text?.Contains(part, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// VB-CABLE pronto = os dois lados presentes e únicos. Com mais de um
    /// CABLE Input (variantes A/B), não adivinha: a pessoa confirma em
    /// Rotas, como hoje.
    /// </summary>
    public static (bool Ready, bool Ambiguous) CableStatus(
        IEnumerable<string> renderNames, IEnumerable<string> captureNames)
    {
        var inputs = renderNames.Count(IsCableInput);
        var outputs = captureNames.Count(IsCableOutput);
        return (inputs == 1 && outputs == 1, inputs > 1 || outputs > 1);
    }

    /// <summary>
    /// Sugestão de microfone físico: o padrão do Windows se ele não for
    /// virtual; senão o primeiro físico da lista; senão nenhum.
    /// </summary>
    public static int SuggestPhysicalIndex(IReadOnlyList<string> names, int defaultIndex)
    {
        if (defaultIndex >= 0 && defaultIndex < names.Count && !IsVirtual(names[defaultIndex]))
            return defaultIndex;
        for (var i = 0; i < names.Count; i++)
            if (!IsVirtual(names[i])) return i;
        return -1;
    }

    // --- Teste de microfone ("fala aí pra testar") ---

    public enum MicVerdict { Silent, TooQuiet, Good, Clipping }

    // Pico em dBFS do trecho falado: abaixo de -50 é silêncio/mudo,
    // -50..-30 baixo demais, -30..-3 bom, acima de -3 estourando.
    public static MicVerdict Verdict(double peakDbfs) => peakDbfs switch
    {
        < -50 => MicVerdict.Silent,
        < -30 => MicVerdict.TooQuiet,
        <= -3 => MicVerdict.Good,
        _ => MicVerdict.Clipping
    };

    public static double PeakDbfs(double peak) =>
        20 * Math.Log10(Math.Max(0.000001, peak));

    // Medidor 0..100 na mesma escala do MicMeter do Dashboard (-60..0).
    public static double MeterValue(double peakDbfs) =>
        Math.Clamp((peakDbfs + 60) / 60 * 100, 0, 100);

    // --- Resumo final ---

    public static string SummaryPt(string? headset, string? microphone, bool routeRunning) =>
        $"Fone: {headset ?? "não detectado"}\n" +
        $"Microfone: {microphone ?? "não detectado"}\n" +
        $"Rota de voz: {(routeRunning ? "ativa — teu microfone tratado já está saindo pelo CABLE Output" : "não iniciada — dá para iniciar em Rotas virtuais quando quiser")}\n\n" +
        "No Discord: Configurações de Voz e Vídeo → dispositivo de entrada CABLE Output, perfil de entrada Estúdio.\n" +
        "No CS2 (e outros jogos): dispositivo de entrada de voz CABLE Output.\n" +
        "O ZEUS precisa ficar aberto para a rota funcionar. Para refazer esta configuração: Configurações → Refazer configuração guiada.";

    public static string SummaryEn(string? headset, string? microphone, bool routeRunning) =>
        $"Headset: {headset ?? "not detected"}\n" +
        $"Microphone: {microphone ?? "not detected"}\n" +
        $"Voice route: {(routeRunning ? "active — your processed microphone is already on CABLE Output" : "not started — you can start it under Virtual routes anytime")}\n\n" +
        "Discord: Voice & Video settings → input device CABLE Output, input profile Studio.\n" +
        "CS2 (and other games): voice input device CABLE Output.\n" +
        "ZEUS must stay open for the route to work. To redo this setup: Settings → Redo guided setup.";
}
