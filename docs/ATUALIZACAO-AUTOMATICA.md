# Atualização automática do ZEUS

Igual app web: lançou release nova, chega pra todo mundo que já usa — sem
ninguém precisar baixar arquivo na mão.

## Pro usuário (automático)

1. Ao abrir, o ZEUS consulta as releases públicas do GitHub em segundo plano
   (não trava a abertura; sem internet, silêncio). Dá pra desligar em
   **Atualizações → Verificar automaticamente ao abrir o ZEUS**.
2. Havendo versão nova, aparece um banner discreto no Dashboard:
   **“Atualizar agora”** (ou “Depois”).
3. Um clique: baixa o Setup, confere o SHA-256 contra `SHA256SUMS.txt`, faz
   backup do executável + perfis + configurações, fecha o ZEUS, roda o
   instalador silencioso (`/S /NOVBCABLE` — VB-CABLE existente não é tocado)
   e reabre o ZEUS já atualizado.
4. Falha em qualquer passo antes de fechar: a versão atual continua
   funcionando e o erro aparece na tela. Backup fica em
   `%LocalAppData%\ZeusAudioControl\Beta07\Updates\<id>\Backup`
   (recuperável em Atualizações → Recuperar cópia anterior).
5. Perfis, rota, tema e configurações nunca são apagados pela atualização
   (ficam fora da pasta de instalação).

## Pra publicar (chegar em todos)

A release **precisa** ter estes assets, com estes nomes exatos — sem o Setup
ou sem o `SHA256SUMS.txt` o botão de atualizar não instala (foi o caso da
Beta 0.12, que saiu só com o Complete):

- Tag no padrão `v<versão>.0-beta` (ex.: `v0.13.0-beta`), release pública
  (prerelease entra; rascunho não).
- `ZEUS-Audio-Control-Beta-<versão>-Setup-x64.exe` ← obrigatório
- `SHA256SUMS.txt` com a linha do Setup ← obrigatório
- `ZEUS-Audio-Control-Beta-<versão>-Portable-x64.zip`
- `ZEUS-Audio-Control-Beta-<versão>-Complete-x64.zip`

Empacotar tudo de uma vez (com `dist/portable/` já publicado):

```bash
scripts/package-release.sh 0.13
```

Depois subir código pra `main`, criar a release com a tag e anexar os 4
arquivos de `dist/`. Quem estiver numa versão anterior vê o banner na
próxima abertura do ZEUS.

> Nota: quem ainda está numa versão **sem** o atualizador automático
> (0.12 pra trás) precisa instalar essa próxima versão uma última vez na
> mão; daí em diante é automático.
