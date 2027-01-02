# ZEUS Beta 0.14.1 — conta única página/app, nome visível e boas-vindas

- Mesma conta na página de download e no aplicativo: criou num lugar, entra no outro com o mesmo e-mail e senha.
- App: menu Conta mostra nome em destaque, e-mail e papel; sessão salva no PC continua logada e o nome atualiza do servidor ao abrir.
- Página: logado mostra "Olá, nome" + e-mail + papel.
- Boas-vindas por e-mail (Brevo) ao criar conta, quando `BREVO_API_KEY` + `BREVO_SENDER_EMAIL` estiverem configurados no Worker `zeus-accounts`. Sem chave, cadastro funciona igual e nenhum e-mail é inventado.
