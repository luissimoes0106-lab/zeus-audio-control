using System.IO;
using System.Text.Json;

namespace ZeusAudioControl;

/// <summary>
/// Seed de primeira abertura para usuário novo: o ZEUS já abre com
/// perfis neutros prontos ("Voz destacada", favorito, e "Competitivo")
/// e uma voz padrão moderada — nada com nome/ajuste pessoal de quem
/// desenvolveu. A configuração a partir do fone detectado (sugestão de
/// EQ e rota) é montada na abertura, ver HeadsetInfo.FirstRunSuggestion.
///
/// Garantias:
/// - Só roda quando NÃO existe nenhum dado salvo (nem na pasta atual, nem
///   nas pastas legadas de onde a migração copia). Quem já usa o ZEUS não
///   é tocado: nenhum arquivo existente é sobrescrito, movido ou apagado.
/// - Cada arquivo é criado com FileMode.CreateNew; se algo falhar no meio,
///   os arquivos criados por esta chamada são removidos para a próxima
///   abertura tentar de novo do zero.
/// - Nenhum dado do PC de origem entra aqui: só valores de EQ/voz. Nada de
///   devices.json, IDs de dispositivo ou caminhos pessoais.
/// </summary>
internal static class FirstRunSeed
{
    public const string FavoriteProfileTitle = "Voz destacada";
    public const string CompetitiveProfileTitle = "Competitivo";

    // EQ de referência (14 valores: 10 bandas + BassBoost/Low/Mid/High),
    // o mesmo nos dois perfis e no eq.json padrão.
    public static readonly double[] ReferenceEq =
        [-5, -4, -3, -2, 0, 2, 4, 4, 2, 0, 0, 0, 0, 0];

    // Duas configurações prontas da primeira instalação (0.14), baseadas
    // nos perfis reais validados pelo Luis, sem nenhum dado de dispositivo:
    // 1) "Voz destacada" = Call/Meet: ganho alto pra voz baixa, presença
    //    +6, IA leve (33%) pra não robotizar, gate aberto (-52).
    // 2) "Competitivo" = Jogar/CS: ganho alto, IA forte (70%) e supressão
    //    80% pro barulho do jogo, gate -43, compressor -17 dBFS 3:1.
    public static readonly StudioProfile ReferenceVoice = new(
        Gain: 24, Enabled: true, HighPass: true, Gate: true, Threshold: -52,
        Compressor: true, Presence: 6, Noise: 29, Attack: 4,
        Hold: 65, Release: 155, CompressorThreshold: -20, Ratio: 4,
        Shield: true, AutomaticGain: true, Limiter: 0.35, AiNoise: 33);

    public static readonly StudioProfile CompetitiveVoice = new(
        Gain: 24, Enabled: true, HighPass: true, Gate: true, Threshold: -43,
        Compressor: true, Presence: 3, Noise: 80, Attack: 4,
        Hold: 80, Release: 160, CompressorThreshold: -17, Ratio: 3,
        Shield: true, AutomaticGain: true, Limiter: 0.35, AiNoise: 70);

    /// <summary>
    /// Cria o seed se o usuário for novo. Retorna true quando semeou;
    /// false quando já havia qualquer dado salvo (usuário existente) e
    /// nada foi alterado.
    /// </summary>
    public static bool EnsureSeed(string settingsDirectory, IEnumerable<string>? legacyDirectories = null)
    {
        var directories = new[] { settingsDirectory }
            .Concat(legacyDirectories ?? [])
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (directories.Any(HasSavedData))
            return false; // Usuário existente: nunca sobrescrever.

        var files = new (string Path, byte[] Bytes)[]
        {
            (Path.Combine(settingsDirectory, "Profiles", FavoriteProfileTitle + ".json"),
                JsonSerializer.SerializeToUtf8Bytes(new ExportedProfile(1, ReferenceVoice, ReferenceEq))),
            (Path.Combine(settingsDirectory, "Profiles", CompetitiveProfileTitle + ".json"),
                JsonSerializer.SerializeToUtf8Bytes(new ExportedProfile(1, CompetitiveVoice, ReferenceEq))),
            (Path.Combine(settingsDirectory, "eq.json"),
                JsonSerializer.SerializeToUtf8Bytes(ReferenceEq)),
            (Path.Combine(settingsDirectory, "studio.json"),
                JsonSerializer.SerializeToUtf8Bytes(ReferenceVoice)),
            // Só o favorito: o restante do intelligence.json usa os padrões
            // do app ao desserializar (campos ausentes mantêm o default).
            (Path.Combine(settingsDirectory, "intelligence.json"),
                JsonSerializer.SerializeToUtf8Bytes(new { FavoriteProfiles = new[] { FavoriteProfileTitle } })),
        };

        var created = new List<string>();
        try
        {
            foreach (var (path, bytes) in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                // CreateNew: se o arquivo apareceu entre a checagem e agora,
                // falha em vez de sobrescrever dado de alguém.
                using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                created.Add(path);
                stream.Write(bytes, 0, bytes.Length);
            }
            return true;
        }
        catch
        {
            foreach (var path in created)
            {
                try { File.Delete(path); } catch { /* melhor esforço */ }
            }
            throw;
        }
    }

    private static bool HasSavedData(string directory)
    {
        if (!Directory.Exists(directory)) return false;
        if (UpdateFiles.Settings.Any(name => File.Exists(Path.Combine(directory, name))))
            return true;
        var profiles = Path.Combine(directory, "Profiles");
        return Directory.Exists(profiles) &&
            Directory.EnumerateFiles(profiles, "*.json").Any();
    }
}
