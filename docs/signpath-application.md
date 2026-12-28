# SignPath Foundation — texto pronto da aplicação (não enviado)

Enviar em https://signpath.org/apply.html somente depois que o código
completo estiver na `main` e a release pública correspondente (instalador
NSIS + portable, construídos pelo GitHub Actions) estiver publicada.
Requer confirmação do Luis na hora do envio (dados pessoais do mantenedor).

- **Project name:** ZEUS Audio Control
- **Repository:** https://github.com/luissimoes0106-lab/zeus-audio-control
- **Homepage / download:** https://github.com/luissimoes0106-lab/zeus-audio-control/releases
- **License:** MIT (all bundled components are open source: NAudio MIT,
  RNNoise BSD-3-Clause; the optional VB-CABLE driver is never bundled — the
  installer only downloads the official VB-Audio package after user
  confirmation and opens VB-Audio's own setup)
- **Tagline:** Offline Windows audio control: EQ, Smart Voice microphone
  processing with RNNoise AI noise reduction, WASAPI routing and headset
  diagnostics.
- **Build system:** GitHub Actions (`.github/workflows/windows-build.yml`),
  GitHub-hosted runners only; release artifacts are uploaded by the workflow.
- **Maintainer:** Luis Gustavo Gomes dos Santos Simões (sole author,
  reviewer and approver; MFA enabled on GitHub)
- **Reputation:** public releases since Beta 0.4, public source and
  changelog, promotion video; small but actively maintained project.
- **Privacy:** the app is offline and transfers no data unless the user
  explicitly requests it (optional VB-CABLE download from VB-Audio).

Depois da aprovação: criar organização/projeto no SignPath, políticas
`test-signing`/`release-signing`, instalar o app da SignPath no repo e
adicionar o passo `signpath/github-action-submit-signing-request` ao
workflow (duas rodadas: assinar o exe/DLL própria, montar o NSIS e assinar
o instalador), com aprovação manual a cada release.
