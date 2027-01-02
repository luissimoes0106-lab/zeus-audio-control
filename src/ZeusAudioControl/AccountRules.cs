namespace ZeusAudioControl;

/// <summary>
/// Regras puras da conta ZEUS (sem WPF/rede): dá para testar igual a
/// FirstRunSeed/SetupWizardRules. A tela fica em MainWindow.Account.cs
/// e o backend é o Worker zeus-accounts (Cloudflare + D1 isolado).
/// Papéis: "admin" = Luis (primário); "user" = usuário comum (Arthur).
/// Conta nunca bloqueia o uso: sem login/sem internet o ZEUS funciona
/// igual; a sessão só identifica quem baixou/usa e libera o download.
/// </summary>
internal static class AccountRules
{
    public const string ApiBase = "https://zeus-accounts.gustavoluis0106.workers.dev";

    internal sealed record User(string Id, string Email, string Name, string Role)
    {
        public bool IsAdmin => Role == "admin";
        // Nome visível no app: nome cadastrado; se a pessoa não preencheu,
        // usa a parte do e-mail antes do @ (nunca fica sem nome na tela).
        public string DisplayName => !string.IsNullOrWhiteSpace(Name)
            ? Name.Trim()
            : Email.Split('@')[0];
        public string RoleLabelPt => IsAdmin ? "Admin (primário)" : "Usuário";
    }

    // O que fica salvo no PC: quem está logado (sem senha) + token de
    // sessão cifrado com DPAPI do Windows (só este usuário do PC abre).
    internal sealed record SavedSession(User User, long ExpiresAtMs);

    public static bool ValidEmail(string? email) =>
        email is { Length: >= 5 and <= 254 } &&
        email.Trim().Contains('@') &&
        email.Trim().Split('@') is [var local, var domain] &&
        local.Length > 0 && domain.Contains('.') && !domain.StartsWith('.') &&
        !email.Any(char.IsWhiteSpace);

    public static bool ValidPassword(string? password) =>
        password is { Length: >= 8 and <= 200 };

    public static bool SessionAlive(SavedSession? session, long nowMs) =>
        session is not null && session.ExpiresAtMs > nowMs;
}
