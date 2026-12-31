namespace ZeusAudioControl;

// Passo 2 (tela inicial de modos): definições puras dos modos da home.
//
// Regra de proteção: um modo e uma camada reversível sobre o ajuste atual,
// nunca uma reescrita dele. O preset de voz (quando existe) e derivado do
// StudioProfile vigente via VoiceRules.Preset e aplicado somente a rota de
// microfone em execução; os controles, o studio.json e os perfis salvos na
// biblioteca não são tocados. O EQ do modo entra como overlay da rota de
// reprodução, sem alterar as bandas salvas. Desligar o modo restaura o
// comportamento anterior exatamente como estava.
//
// Passo 3: as opções do Jogar (1 Competitivo, 2 Equilibrado, 3 Imersivo)
// mapeiam perfis salvos da biblioteca para a rota em execução. O arquivo
// do perfil e somente lido: nada e reescrito, e desligar o modo restaura
// o comportamento anterior. Sem perfil correspondente, o fallback e um
// preset existente derivado do ajuste atual, documentado na origem.
internal enum HomeMode
{
    None,
    Jogar,
    Call,
    Stream,
    Musica
}

internal sealed record HomeModeDefinition(
    HomeMode Mode,
    string Id,
    string? VoicePreset,
    string? EqPreset,
    bool NeedsMicrophoneRoute,
    string ProfileSlot,
    string[] SubOptions);

internal enum JogarOption
{
    Competitivo = 1,
    Equilibrado = 2,
    Imersivo = 3
}

// Fotografia somente-leitura de um perfil da biblioteca, para mapear a
// opção sem tocar no arquivo salvo.
internal sealed record SavedProfileSnapshot(
    string Title, bool Favorite, StudioProfile Voice, double[]? Equalizer);

internal enum JogarOptionSource
{
    SavedProfile,
    FavoriteProfile,
    CurrentSettings,
    DerivedPreset
}

internal sealed record ResolvedJogarOption(
    JogarOption Option,
    JogarOptionSource Source,
    string? SourceTitle,
    StudioProfile Voice,
    double[] Eq);

internal static class HomeModes
{
    public static readonly JogarOption[] JogarOptions =
        [JogarOption.Competitivo, JogarOption.Equilibrado, JogarOption.Imersivo];

    // Resolve a opção do Jogar sobre o ajuste vigente e a biblioteca salva.
    // 1 Competitivo: perfil salvo "Competitivo" (ou o antigo "CS2 - Competitivo");
    //   sem ele, preset Gaming Voice derivado + EQ FPS.
    // 2 Equilibrado: perfil favorito intacto (ex.: "Voz destacada");
    //   sem favorito, o ajuste atual intacto. EQ do perfil se houver,
    //   senao overlay FPS.
    // 3 Imersivo: perfil salvo com nome imersivo/filme se existir; senao
    //   EQ imersivo como overlay + voz natural derivada (preset OBS, que
    //   preserva supressao, limitador e limiar do compressor do ajuste).
    public static ResolvedJogarOption ResolveJogar(
        JogarOption option, StudioProfile basis, IReadOnlyList<SavedProfileSnapshot> library)
    {
        switch (option)
        {
            case JogarOption.Competitivo:
            {
                var saved = library.FirstOrDefault(profile =>
                    string.Equals(profile.Title, "Competitivo", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(profile.Title, "CS2 - Competitivo", StringComparison.OrdinalIgnoreCase));
                return saved is not null
                    ? new(option, JogarOptionSource.SavedProfile, saved.Title, saved.Voice,
                        NormalizeEq(saved.Equalizer) ?? GamingRules.Preset("fps"))
                    : new(option, JogarOptionSource.DerivedPreset, null,
                        VoiceRules.Preset("gaming", basis), GamingRules.Preset("fps"));
            }
            case JogarOption.Imersivo:
            {
                var saved = library.FirstOrDefault(profile =>
                    profile.Title.Contains("imers", StringComparison.OrdinalIgnoreCase) ||
                    profile.Title.Contains("immers", StringComparison.OrdinalIgnoreCase) ||
                    profile.Title.Contains("filme", StringComparison.OrdinalIgnoreCase) ||
                    profile.Title.Contains("movie", StringComparison.OrdinalIgnoreCase));
                return saved is not null
                    ? new(option, JogarOptionSource.SavedProfile, saved.Title, saved.Voice,
                        NormalizeEq(saved.Equalizer) ?? GamingRules.Preset("immersive"))
                    : new(option, JogarOptionSource.DerivedPreset, null,
                        VoiceRules.Preset("obs", basis), GamingRules.Preset("immersive"));
            }
            default:
            {
                var favorite = library.FirstOrDefault(profile => profile.Favorite);
                return favorite is not null
                    ? new(option, JogarOptionSource.FavoriteProfile, favorite.Title, favorite.Voice,
                        NormalizeEq(favorite.Equalizer) ?? GamingRules.Preset("fps"))
                    : new(option, JogarOptionSource.CurrentSettings, null, basis,
                        GamingRules.Preset("fps"));
            }
        }
    }

    // EQ salvo pode ter 11 ou 14 valores; o overlay da rota usa 14.
    public static double[]? NormalizeEq(double[]? values)
    {
        if (!ExportedProfile.ValidEq(values)) return null;
        var normalized = new double[14];
        Array.Copy(values!, normalized, values!.Length);
        return normalized;
    }

    public static readonly HomeModeDefinition[] All =
    [
        // Jogar: opções 1/2/3 resolvem via ResolveJogar (perfil salvo ou
        // derivado); EqPreset/VoicePreset aqui sao apenas o fallback do
        // modo sem opção, que nao e usado pela home do Passo 3.
        new(HomeMode.Jogar, "jogar", null, "fps", true,
            "jogar-equilibrado", ["competitivo", "equilibrado", "imersivo"]),
        // Call/Discord: preset de voz existente derivado do ajuste atual.
        new(HomeMode.Call, "call", "discord", null, true, "call", []),
        // Stream: preset OBS existente derivado do ajuste atual.
        new(HomeMode.Stream, "stream", "obs", null, true, "stream", []),
        // Música/Filme: EQ de música como overlay; microfone não é exigido
        // nem desligado à força.
        new(HomeMode.Musica, "musica", null, "music", false, "musica", [])
    ];

    public static HomeModeDefinition? Definition(HomeMode mode) =>
        All.FirstOrDefault(definition => definition.Mode == mode);

    public static HomeModeDefinition? Definition(string? id) =>
        All.FirstOrDefault(definition => definition.Id == id);

    // EQ do modo em 14 valores (10 bandas + bass/low/mid/high), no mesmo
    // formato de GamingRules.Preset/CurrentEq. Null = não mexer no EQ.
    public static double[]? EqGains(HomeMode mode) => Definition(mode)?.EqPreset switch
    {
        "fps" => GamingRules.Preset("fps"),
        "immersive" => GamingRules.Preset("immersive"),
        "music" => [3, 3, 2, 0, -1, 0, 1, 2, 3, 2, 0, 0, 0, 0],
        _ => null
    };

    // Voz efetiva do modo sobre o ajuste vigente. Sem preset, devolve a
    // base intacta: e assim que o Jogar preserva o perfil salvo do usuário.
    public static StudioProfile VoiceFor(HomeMode mode, StudioProfile basis) =>
        Definition(mode)?.VoicePreset is { } preset ? VoiceRules.Preset(preset, basis) : basis;

    // O modo da home e a ação explícita mais recente do usuário, então o
    // overlay dele tem prioridade na rota de reprodução. Desligar o modo
    // (homeModeEq null) devolve a prioridade anterior sem tocar em nada.
    public static double[]? RouteEq(double[]? homeModeEq, double[]? manualGaming,
        double[]? detectedGaming, double[]? foregroundProfile) =>
        homeModeEq ?? GamingRules.RouteEq(manualGaming, detectedGaming, foregroundProfile);
}
