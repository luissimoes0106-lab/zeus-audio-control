using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace ZeusAudioControl;

// Conta ZEUS: criar conta, entrar e MANTER LOGADO no PC (sessão de 30
// dias, token cifrado com DPAPI do usuário do Windows — igual app de
// academia: Arthur cria a conta dele, deixa logada e valida).
// Luis = admin (primário, cria convites); Arthur = usuário comum.
// Conta nunca bloqueia o uso: offline/sem login o ZEUS funciona igual.
public partial class MainWindow
{
    private string AccountPath => Path.Combine(Path.GetDirectoryName(_settingsPath)!, "account.json");
    private string AccountTokenPath => Path.Combine(Path.GetDirectoryName(_settingsPath)!, "account-session.bin");

    private AccountRules.SavedSession? LoadAccount()
    {
        try
        {
            if (!File.Exists(AccountPath) || !File.Exists(AccountTokenPath)) return null;
            var session = ProfileFile.Read<AccountRules.SavedSession>(AccountPath);
            return AccountRules.SessionAlive(session, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                ? session : null;
        }
        catch { return null; }
    }

    private string? LoadAccountToken()
    {
        try
        {
            var cipher = File.ReadAllBytes(AccountTokenPath);
            return Encoding.UTF8.GetString(
                ProtectedData.Unprotect(cipher, null, DataProtectionScope.CurrentUser));
        }
        catch { return null; }
    }

    private void SaveAccount(AccountRules.User user, string token, long expiresAtMs)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(AccountPath)!);
        ProfileFile.Write(AccountPath, new AccountRules.SavedSession(user, expiresAtMs));
        File.WriteAllBytes(AccountTokenPath, ProtectedData.Protect(
            Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser));
    }

    private void ClearAccount()
    {
        try { File.Delete(AccountPath); } catch { }
        try { File.Delete(AccountTokenPath); } catch { }
    }

    private static async Task<JsonElement> AccountApi(
        string path, object? payload = null, string? token = null)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        using var request = new HttpRequestMessage(
            payload is null ? HttpMethod.Get : HttpMethod.Post,
            AccountRules.ApiBase + path);
        if (payload is not null)
            request.Content = new StringContent(
                JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var document = JsonDocument.Parse(text);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(
                document.RootElement.TryGetProperty("error", out var error)
                    ? error.GetString() ?? "Erro na conta."
                    : "Erro na conta. Tenta de novo.");
        return document.RootElement.Clone();
    }

    private static AccountRules.User ParseUser(JsonElement root)
    {
        var user = root.GetProperty("user");
        return new AccountRules.User(
            user.GetProperty("id").GetString() ?? "",
            user.GetProperty("email").GetString() ?? "",
            user.TryGetProperty("name", out var name) ? name.GetString() ?? "" : "",
            user.GetProperty("role").GetString() ?? "user");
    }

    private void Account_Click(object sender, RoutedEventArgs e) => OpenAccount();

    private void OpenAccount()
    {
        var (window, body) = BrandWindow(L("Conta ZEUS", "ZEUS account"));
        window.Width = 460;
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };

        void ShowLoggedIn(AccountRules.SavedSession session)
        {
            body.Children.Clear();
            body.Children.Add(new TextBlock
            {
                Text = session.User.DisplayName,
                FontSize = 22, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap
            });
            body.Children.Add(new TextBlock
            {
                Text = session.User.Email,
                FontSize = 14, TextWrapping = TextWrapping.Wrap
            });
            body.Children.Add(new TextBlock
            {
                Text = L($"{session.User.RoleLabelPt} · sessão salva neste PC, continua logado ao reabrir o ZEUS.",
                    $"{session.User.Role} · session saved on this PC, stays signed in."),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0)
            });
            if (session.User.IsAdmin)
            {
                var invite = new Button { Content = L("Criar convite (novo usuário)", "Create invite"), Margin = new Thickness(0, 10, 0, 0) };
                invite.Click += async (_, _) =>
                {
                    invite.IsEnabled = false;
                    try
                    {
                        var result = await AccountApi("/api/admin/invites", new { }, LoadAccountToken());
                        var code = result.GetProperty("inviteCode").GetString();
                        status.Text = L($"Código de convite: {code} (vale 14 dias, uso único). Manda pra pessoa criar a conta dela.",
                            $"Invite code: {code} (14 days, single use).");
                        try { Clipboard.SetText(code ?? ""); status.Text += L(" Copiado!", " Copied!"); } catch { }
                    }
                    catch (Exception error) { status.Text = error.Message; }
                    finally { invite.IsEnabled = true; }
                };
                body.Children.Add(invite);
            }
            var logout = new Button { Content = L("Sair da conta", "Sign out"), Margin = new Thickness(0, 10, 0, 0) };
            logout.Click += async (_, _) =>
            {
                try { await AccountApi("/api/logout", new { }, LoadAccountToken()); } catch { }
                ClearAccount();
                ShowLoggedOut();
            };
            body.Children.Add(logout);
            body.Children.Add(status);
        }

        void ShowLoggedOut()
        {
            body.Children.Clear();
            status.Text = "";
            body.Children.Add(new TextBlock
            {
                Text = L("Cria tua conta ou entra. Fica logado neste PC — sem precisar entrar de novo toda vez. Sem conta o ZEUS funciona igual; a conta identifica quem usa e libera o download.",
                    "Create your account or sign in. You stay signed in on this PC. ZEUS works the same without an account."),
                TextWrapping = TextWrapping.Wrap
            });
            TextBox Field(string label, bool password = false)
            {
                body.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 10, 0, 2) });
                if (password)
                {
                    var box = new PasswordBox();
                    body.Children.Add(box);
                    return new TextBox { Tag = box, Visibility = Visibility.Collapsed };
                }
                var text = new TextBox();
                body.Children.Add(text);
                return text;
            }
            var name = Field(L("Nome", "Name"));
            var email = Field("E-mail");
            var passwordField = Field(L("Senha (mín. 8 caracteres)", "Password (min. 8)"), password: true);
            var invite = Field(L("Código de convite (opcional)", "Invite code (optional)"));
            string Password() => ((PasswordBox)passwordField.Tag).Password;

            async Task Submit(bool register)
            {
                if (!AccountRules.ValidEmail(email.Text)) { status.Text = L("E-mail inválido.", "Invalid e-mail."); return; }
                if (!AccountRules.ValidPassword(Password())) { status.Text = L("Senha precisa ter pelo menos 8 caracteres.", "Password needs 8+ characters."); return; }
                status.Text = L("Conectando…", "Connecting…");
                try
                {
                    var result = register
                        ? await AccountApi("/api/register", new
                        {
                            name = name.Text.Trim(), email = email.Text.Trim(),
                            password = Password(), inviteCode = invite.Text.Trim()
                        })
                        : await AccountApi("/api/login", new
                        {
                            email = email.Text.Trim(), password = Password()
                        });
                    var user = ParseUser(result);
                    SaveAccount(user, result.GetProperty("token").GetString() ?? "",
                        result.GetProperty("expiresAt").GetInt64());
                    status.Text = "";
                    ShowLoggedIn(LoadAccount()!);
                    Footer.Text = L($"Conta ZEUS: {user.DisplayName} · {user.Email} ({user.RoleLabelPt}).",
                        $"ZEUS account: {user.DisplayName} · {user.Email}.");
                    if (register && result.TryGetProperty("emailSent", out var sent) && sent.ValueKind == System.Text.Json.JsonValueKind.True)
                        status.Text = L($"Conta criada, {user.DisplayName}! Mandamos um e-mail de boas-vindas pra {user.Email}.",
                            $"Account created! Welcome e-mail sent to {user.Email}.");
                }
                catch (Exception error) { status.Text = error.Message; }
            }

            var login = new Button { Content = L("Entrar e manter logado", "Sign in and stay signed in"), Margin = new Thickness(0, 14, 0, 0), FontWeight = FontWeights.SemiBold };
            login.Click += async (_, _) => await Submit(register: false);
            var registerButton = new Button { Content = L("Criar conta", "Create account"), Margin = new Thickness(0, 8, 0, 0) };
            registerButton.Click += async (_, _) => await Submit(register: true);
            body.Children.Add(login);
            body.Children.Add(registerButton);
            body.Children.Add(status);
        }

        var saved = LoadAccount();
        if (saved is not null)
        {
            ShowLoggedIn(saved);
            // Atualiza nome/e-mail/papel do servidor e persiste junto da
            // sessão (DPAPI): ao reabrir, o nome já aparece certo.
            _ = Task.Run(async () =>
            {
                try
                {
                    var me = await AccountApi("/api/me", null, LoadAccountToken());
                    var fresh = ParseUser(me);
                    if (fresh != saved.User)
                    {
                        SaveAccount(fresh, LoadAccountToken() ?? "", saved.ExpiresAtMs);
                        window.Dispatcher.Invoke(() => ShowLoggedIn(LoadAccount()!));
                    }
                }
                catch { /* offline: segue com o salvo */ }
            });
        }
        else ShowLoggedOut();
        window.ShowDialog();
    }
}
