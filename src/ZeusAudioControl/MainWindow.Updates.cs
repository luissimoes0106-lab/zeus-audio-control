using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;

namespace ZeusAudioControl;

public partial class MainWindow
{
    private UpdateCheck.Release? _availableUpdate;
    private bool _updateBusy;
    private bool _updateBannerDismissed;

    private string UpdateSettingsDir => Path.GetDirectoryName(_settingsPath)!;
    private string AutoUpdateFile => Path.Combine(UpdateSettingsDir, "update-check.txt");

    private bool AutoUpdateEnabled
    {
        get
        {
            try { return UpdateCheck.ParseAutoCheck(File.Exists(AutoUpdateFile) ? File.ReadAllText(AutoUpdateFile) : null); }
            catch { return true; }
        }
        set
        {
            try
            {
                Directory.CreateDirectory(UpdateSettingsDir);
                File.WriteAllText(AutoUpdateFile, UpdateCheck.FormatAutoCheck(value));
            }
            catch { /* preferência não pode quebrar o app */ }
        }
    }

    private static Version InstalledVersion =>
        typeof(MainWindow).Assembly.GetName().Version ?? new Version(0, 7, 0, 0);

    /// <summary>
    /// Checagem automática ao abrir: roda em segundo plano, sem travar a
    /// abertura e silenciosa sem internet/sem atualização. Só aparece o
    /// banner discreto no Dashboard quando há versão nova.
    /// </summary>
    internal void StartAutoUpdateCheck()
    {
        if (!AutoUpdateEnabled) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(4));
                var release = await FetchNewerRelease(CancellationToken.None);
                if (release is null) return;
                await Dispatcher.InvokeAsync(() =>
                {
                    _availableUpdate = release;
                    ShowUpdateBanner(release);
                });
            }
            catch { /* silencioso: sem internet não é erro pro usuário */ }
        });
    }

    private async Task<UpdateCheck.Release?> FetchNewerRelease(CancellationToken token) =>
        (await FetchReleaseInfo(token)).Newer;

    /// <summary>Versão nova (se houver) + mais recente publicada, pra tela dizer
    /// exatamente onde o usuário está em vez de só mandar pra página.</summary>
    internal async Task<(UpdateCheck.Release? Newer, UpdateCheck.Release? Latest)> FetchReleaseInfo(CancellationToken token)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ZEUS-Audio-Control/updater");
        var json = await client.GetStringAsync(UpdateCheck.ReleasesApi, token);
        return (UpdateCheck.SelectNewer(json, InstalledVersion), UpdateCheck.SelectLatest(json));
    }

    internal string InstalledDisplay => UpdateCheck.FormatVersion(InstalledVersion);

    /// <summary>Texto único do banner/tela: atual -> nova + o que muda.</summary>
    internal string DescribeUpdate(UpdateCheck.Release release)
    {
        var head = L($"Atualização: Beta {InstalledDisplay} → Beta {release.DisplayVersion}",
                     $"Update: Beta {InstalledDisplay} → Beta {release.DisplayVersion}");
        if (!release.CanInstall)
            return head + "\n" + L(
                "A versão foi anunciada, mas o instalador ainda não foi publicado no GitHub — por isso o botão de 1 clique fica desligado. Nada pra baixar na página por enquanto.",
                "This version was announced but its installer is not published on GitHub yet — that is why the one-click button stays off. Nothing to download from the page for now.");
        var summary = release.Summary;
        return head + (summary.Length > 0 ? "\n" + summary : "") + "\n" + L(
            "Um clique baixa, verifica, faz backup, instala e reabre — perfis e rota intactos.",
            "One click downloads, verifies, backs up, installs and reopens — profiles and route intact.");
    }

    private void ShowUpdateBanner(UpdateCheck.Release release)
    {
        if (_updateBannerDismissed || UpdateBanner is null) return;
        UpdateBannerText.Text = DescribeUpdate(release);
        UpdateNowButton.IsEnabled = release.CanInstall;
        UpdateNowButton.Content = L($"Atualizar pra Beta {release.DisplayVersion}",
                                    $"Update to Beta {release.DisplayVersion}");
        UpdateBanner.Visibility = Visibility.Visible;
    }

    private async void UpdateNow_Click(object sender, RoutedEventArgs e)
    {
        if (_availableUpdate is { } release)
            await DownloadAndInstallUpdate(release, message => UpdateBannerText.Text = message);
    }

    private void DismissUpdateBanner_Click(object sender, RoutedEventArgs e)
    {
        _updateBannerDismissed = true;
        UpdateBanner.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Um clique: baixa Setup + SHA256SUMS, verifica hash, backup de
    /// exe+perfis/config, fecha o ZEUS e roda o instalador silencioso
    /// (/S /NOVBCABLE — VB-CABLE existente não é tocado), reabrindo o ZEUS
    /// atualizado. Qualquer falha antes de fechar mantém a versão atual.
    /// </summary>
    internal async Task DownloadAndInstallUpdate(UpdateCheck.Release release, Action<string> status)
    {
        if (_updateBusy) return;
        if (!release.CanInstall)
        {
            status(DescribeUpdate(release));
            return;
        }
        _updateBusy = true;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(6));
            var token = timeout.Token;
            var destination = Path.Combine(UpdateSettingsDir, "Updates", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(destination);
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ZEUS-Audio-Control/updater");

            status(L($"Baixando Beta {release.DisplayVersion} (0%)…", $"Downloading Beta {release.DisplayVersion} (0%)…"));
            var manifest = await client.GetStringAsync(release.DownloadBase + "SHA256SUMS.txt", token);
            if (manifest.Length > 16384) throw new InvalidDataException("Checksum manifest exceeds 16 KiB.");
            var hash = UpdateFiles.HashFor(manifest, release.InstallerName);
            var installer = Path.Combine(destination, release.InstallerName);
            using (var response = await client.GetAsync(release.DownloadBase + release.InstallerName,
                       HttpCompletionOption.ResponseHeadersRead, token))
            {
                response.EnsureSuccessStatusCode();
                await using var package = await response.Content.ReadAsStreamAsync(token);
                var total = response.Content.Headers.ContentLength ?? 0;
                var lastShown = -1;
                await UpdateFiles.CopyVerified(package, installer, hash, UpdateFiles.MaximumPackage, token, done =>
                {
                    var percent = total > 0 ? (int)(done * 100 / total) : -1;
                    if (percent == lastShown) return;
                    lastShown = percent;
                    var mb = $"{done / 1048576.0:0} MB" + (total > 0 ? $" / {total / 1048576.0:0} MB" : "");
                    Dispatcher.InvokeAsync(() => status(percent >= 0
                        ? L($"Baixando Beta {release.DisplayVersion}: {percent}% ({mb})…",
                            $"Downloading Beta {release.DisplayVersion}: {percent}% ({mb})…")
                        : L($"Baixando Beta {release.DisplayVersion}: {mb}…",
                            $"Downloading Beta {release.DisplayVersion}: {mb}…")));
                });
            }

            status(L("Download verificado (SHA-256 OK). Criando backup do executável, perfis e configurações…",
                     "Download verified (SHA-256 OK). Backing up the executable, profiles and settings…"));
            PersistIfChanged();
            await UpdateFiles.Backup(Environment.ProcessPath, UpdateSettingsDir,
                Path.Combine(destination, "Backup"), token);

            // Helper destacado: espera este processo fechar, instala silencioso
            // sem tocar no VB-CABLE e reabre o ZEUS já atualizado. Se o
            // instalador falhar, reabre a versão atual (backup fica na pasta).
            var exe = Environment.ProcessPath!;
            var helper = Path.Combine(destination, "update-helper.ps1");
            await File.WriteAllTextAsync(helper, $$"""
                $ErrorActionPreference = 'SilentlyContinue'
                Wait-Process -Id {{Environment.ProcessId}} -Timeout 120
                Start-Sleep -Milliseconds 800
                $setup = Start-Process -FilePath '{{installer}}' -ArgumentList '/S','/NOVBCABLE' -Wait -PassThru
                Start-Process -FilePath '{{exe}}'
                """, token);
            Process.Start(new ProcessStartInfo("powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{helper}\"")
            { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });

            status(L("Atualizando… o ZEUS fecha, instala e reabre sozinho.",
                     "Updating… ZEUS closes, installs and reopens by itself."));
            await Task.Delay(600);
            Close();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _updateBusy = false;
            status(L($"Não deu pra atualizar agora ({error.Message}). A versão atual continua funcionando; tente de novo em Atualizações.",
                     $"Could not update now ({error.Message}). The current version keeps working; try again in Updates."));
            if (UpdateBanner is not null) UpdateBanner.Visibility = Visibility.Visible;
        }
    }
}
