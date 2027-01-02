using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZeusAudioControl;

/// <summary>
/// Lógica pura do atualizador automático: parse de tag, seleção da release
/// mais nova e nome exato do instalador que a release precisa publicar.
/// Sem rede/UI aqui para poder testar isolado.
/// </summary>
internal static partial class UpdateCheck
{
    public sealed record Release(string Tag, Version Version, string InstallerName,
        string Name = "", string Notes = "", bool HasInstaller = true, bool HasChecksums = true)
    {
        public string DownloadBase =>
            $"https://github.com/luissimoes0106-lab/zeus-audio-control/releases/download/{Tag}/";
        /// <summary>1 clique só existe com Setup + SHA256SUMS publicados na release.</summary>
        public bool CanInstall => HasInstaller && HasChecksums;
        public string DisplayVersion => FormatVersion(Version);
        public string Summary => SummarizeNotes(Notes);
    }

    public static string FormatVersion(Version version) =>
        version.Build <= 0 ? version.ToString(2) : version.ToString(3);

    /// <summary>Resumo curto das notas da release: primeiras linhas úteis, sem markdown.</summary>
    public static string SummarizeNotes(string? notes, int maxLines = 6, int maxChars = 700)
    {
        if (string.IsNullOrWhiteSpace(notes)) return "";
        var lines = new List<string>();
        foreach (var raw in notes.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim().TrimStart('#', '-', '*', ' ').Replace("**", "").Replace("`", "").Trim();
            if (line.Length == 0 || line.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
            lines.Add(line);
            if (lines.Count >= maxLines) break;
        }
        var text = string.Join("\n• ", lines);
        if (lines.Count > 0) text = "• " + text;
        return text.Length <= maxChars ? text : text[..maxChars].TrimEnd() + "…";
    }

    public const string ReleasesApi =
        "https://api.github.com/repos/luissimoes0106-lab/zeus-audio-control/releases?per_page=30";

    [GeneratedRegex(@"^v(\d+\.\d+\.\d+)(?:-beta(?:\.(\d+))?)?$")]
    private static partial Regex TagPattern();

    public static bool TryParseTag(string? tag, out Version version, out int betaRevision)
    {
        version = new Version(0, 0, 0);
        betaRevision = 0;
        if (tag is null) return false;
        var match = TagPattern().Match(tag);
        if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var parsed)) return false;
        version = parsed;
        betaRevision = int.TryParse(match.Groups[2].Value, out var revision) ? revision : 0;
        return true;
    }

    /// <summary>Nome curto do Setup (0.17) que apps antigos esperam.</summary>
    public static string InstallerNameFor(Version version) =>
        $"ZEUS-Audio-Control-Beta-{(version.Build == 0 ? version.ToString(2) : version.ToString(3))}-Setup-x64.exe";

    /// <summary>Ambos nomes aceitos: curto 0.17 e completo 0.17.0.</summary>
    public static string[] InstallerNamesFor(Version version) =>
        new[]{InstallerNameFor(version),$"ZEUS-Audio-Control-Beta-{version.ToString(3)}-Setup-x64.exe"}.Distinct().ToArray();

    public static bool IsNewer(string tag, Version release, Version installed)
    {
        var current = new Version(installed.Major, installed.Minor, Math.Max(installed.Build, 0));
        return release > current || release == current &&
            (!tag.Contains("-beta", StringComparison.Ordinal) ||
             tag.StartsWith($"v{current}-beta.", StringComparison.Ordinal));
    }

    /// <summary>
    /// Escolhe a release pública mais nova que a instalada a partir do JSON da
    /// API do GitHub. Prerelease entra; rascunho (draft) não. Null = sem update.
    /// </summary>
    public static Release? SelectNewer(string releasesJson, Version installed) =>
        Parse(releasesJson).Where(item => IsNewer(item.Tag, item.Version, installed)).FirstOrDefault();

    /// <summary>Release pública mais recente, mesmo que não seja mais nova que a instalada.</summary>
    public static Release? SelectLatest(string releasesJson) => Parse(releasesJson).FirstOrDefault();

    private static List<Release> Parse(string releasesJson)
    {
        using var document = JsonDocument.Parse(releasesJson);
        if (document.RootElement.ValueKind != JsonValueKind.Array) return [];
        return document.RootElement.EnumerateArray()
            .Where(release => release.ValueKind == JsonValueKind.Object &&
                              !(release.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True))
            .Select(release =>
            {
                var tag = release.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
                var ok = TryParseTag(tag, out var version, out var revision);
                var installerNames = ok ? InstallerNamesFor(version) : [];
                var assets = release.TryGetProperty("assets", out var a) && a.ValueKind == JsonValueKind.Array
                    ? a.EnumerateArray().Select(x => x.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "").ToArray()
                    : [];
                // Sem lista de assets no JSON (testes/legado), assume pacote completo;
                // com lista, 1 clique exige Setup + SHA256SUMS de verdade.
                var hasAssets = assets.Length > 0;
                var installer = installerNames.FirstOrDefault(n=>assets.Contains(n)) ?? installerNames.FirstOrDefault() ?? "";
                return (Ok: ok, Revision: revision, Release: new Release(tag, version, installer,
                    release.TryGetProperty("name", out var name) ? name.GetString() ?? "" : "",
                    release.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "",
                    !hasAssets || assets.Contains(installer),
                    !hasAssets || assets.Contains("SHA256SUMS.txt")));
            })
            .Where(item => item.Ok)
            .OrderByDescending(item => item.Release.Version)
            .ThenByDescending(item => !item.Release.Tag.Contains("-beta", StringComparison.Ordinal))
            .ThenByDescending(item => item.Revision)
            .Select(item => item.Release)
            .ToList();
    }

    /// <summary>Preferência persistida: ligado por padrão, "off" desliga.</summary>
    public static bool ParseAutoCheck(string? saved) =>
        !string.Equals(saved?.Trim(), "off", StringComparison.OrdinalIgnoreCase);

    public static string FormatAutoCheck(bool enabled) => enabled ? "on" : "off";
}
