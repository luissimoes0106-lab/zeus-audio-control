#!/usr/bin/env bash
# Empacota uma release do ZEUS com os nomes EXATOS que o atualizador
# automático espera. Uso: scripts/package-release.sh 0.13
# Pré-requisito: dist/portable/ZeusAudioControl.exe + rnnoise.dll publicados.
set -euo pipefail
VERSION="${1:?uso: package-release.sh <versao, ex. 0.13>}"
cd "$(dirname "$0")/.."
test -s dist/portable/ZeusAudioControl.exe
test -s dist/portable/rnnoise.dll
command -v makensis >/dev/null || { echo "makensis nao encontrado (apt install nsis)"; exit 1; }

makensis -DAPP_VERSION="$VERSION" installer/ZeusAudioControl.nsi
cp LICENSE dist/portable/
cp -r licenses dist/portable/
(cd dist/portable && zip -qr "../ZEUS-Audio-Control-Beta-${VERSION}-Portable-x64.zip" \
  ZeusAudioControl.exe rnnoise.dll LICENSE licenses)
cp dist/portable/ZeusAudioControl.exe "dist/ZEUS-Audio-Control-Beta-${VERSION}-Portable-x64.exe"
cd dist
packages=("ZEUS-Audio-Control-Beta-${VERSION}-Portable-x64.zip" \
          "ZEUS-Audio-Control-Beta-${VERSION}-Portable-x64.exe" \
          "ZEUS-Audio-Control-Beta-${VERSION}-Setup-x64.exe")
for package in "${packages[@]}"; do test -s "$package"; done
sha256sum "${packages[@]}" > SHA256SUMS.txt
zip -q "ZEUS-Audio-Control-Beta-${VERSION}-Complete-x64.zip" \
  "${packages[@]}" SHA256SUMS.txt ../CHANGELOG.md
sha256sum "ZEUS-Audio-Control-Beta-${VERSION}-Complete-x64.zip" >> SHA256SUMS.txt
sha256sum -c SHA256SUMS.txt
echo "Pacotes prontos em dist/ para a tag v${VERSION}.0-beta:"
ls -1 "ZEUS-Audio-Control-Beta-${VERSION}-"* SHA256SUMS.txt
echo "Publique TODOS na release do GitHub (Setup + SHA256SUMS sao obrigatorios pro auto-update)."
