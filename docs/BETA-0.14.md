# ZEUS Beta 0.14 — conta, perfis prontos e passo a passo

- **Conta ZEUS** (menu Conta no app e na página de download): criar conta, entrar e manter logado no PC (sessão 30 dias, token cifrado com DPAPI). Luis = admin (primário); Arthur e demais = usuários comuns, entram com código de convite criado pelo admin e definem a própria senha. Backend: Worker `zeus-accounts` + D1 isolado `zeus-accounts-db` na Cloudflare (grátis), PBKDF2 100k, rate limit, sessão revogável. Sem conta/sem internet o ZEUS funciona igual.
- **2 configurações prontas** na primeira instalação: Competitivo (Jogar/CS) e Voz destacada (Call/Meet), baseadas nos perfis validados, sem dado de dispositivo. Quem já usa não é tocado.
- **Passo a passo**: assistente guiado em 6 passos explicando fone/mic, VB-CABLE, rota, teste de voz, perfis prontos + conta, e resumo Discord/CS2.

Limites honestos: sem recuperação de senha por e-mail ainda (admin gera novo convite/outra conta), download direto do GitHub continua público (conta libera o fluxo da página/app, não tranca o arquivo), instalador sem assinatura (SmartScreen pode avisar).
