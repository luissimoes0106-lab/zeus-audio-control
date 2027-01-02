# zeus-accounts (Cloudflare Worker + D1 isolado)

Backend mínimo de contas do ZEUS. Worker `zeus-accounts`, D1 `zeus-accounts-db`
(isolado, não toca outros Workers/bancos). Papéis: `admin` (Luis, primário) e
`user` (Arthur e demais usuários comuns).

- Primeiro cadastro com o e-mail da variável `BOOTSTRAP_ADMIN_EMAIL`
  (configurada no Worker, fora do repo) vira admin. Luis define a senha dele
  nesse cadastro — nenhuma senha passa por chat/repo.
- Admin cria convite (`POST /api/admin/invites`, botão no app/página);
  Arthur cria a conta dele com o código e define a própria senha, papel `user`.
- Senha PBKDF2-SHA256 100k + salt; sessão token aleatório com hash no banco,
  30 dias, revogável no logout; rate limit 10/15min por IP/e-mail.
- `GET /api/download` (logado) devolve o Setup da release mais recente.
- Testes: `node --test worker.test.mjs`. Schema: `schema.sql`.
