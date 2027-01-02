# ZEUS Audio Control Beta 0.14.1

Aplicativo offline, gratuito e de código aberto para controlar e processar áudio no Windows. A Beta 0.7 inclui um painel de dispositivos, equalizador de dez bandas, controles de voz, rotas WASAPI e diagnóstico de latência. Licença MIT.

## Instalação e recuperação

Requer Windows 10 ou 11 x64. O instalador é por usuário.

## Fone reconhecido em 3D e bateria

O Dashboard reconhece o fone de saída conectado — qualquer marca (JBL, Sony, HyperX, Redragon etc.), Bluetooth, USB/dongle, cabo ou earbuds — e mostra nome, tipo e um modelo 3D genérico com a cor da marca na tela principal (arraste para girar; ele gira sozinho devagar, respeitando a redução de movimento do Windows). Conectar ou desconectar atualiza na hora.

A bateria aparece quando o Windows a expõe: fones Bluetooth clássicos (ex.: JBL) pelo nível que o Windows lê via HFP e dispositivos Bluetooth LE pelo serviço GATT de bateria. Dongle 2.4 GHz (como o do H510-PRO), USB e cabo não expõem bateria ao Windows — nesses casos o ZEUS mostra o estado honesto, sem inventar número. Detalhes em [docs/HEADSET-3D.md](docs/HEADSET-3D.md).

## Primeira abertura

Quem instala pela primeira vez já abre com perfis neutros prontos (**Voz destacada**, favorito, e **Competitivo**), voz padrão moderada, sugestão de EQ a partir do fone detectado e a rota de microfone (fone → ZEUS → **CABLE Input**) pré-selecionada — é só confirmar os endpoints uma vez. Sem seleção salva, o ZEUS usa o dispositivo principal do Windows. Quem já usa o ZEUS não é alterado: nenhum perfil ou ajuste existente é sobrescrito. Na primeira abertura, um assistente guiado em 5 passos monta tudo sozinho (fone/microfone detectados, VB-CABLE, rota iniciada com confirmação, teste de microfone e resumo); dá para pular e refazer em Configurações. Detalhes em [docs/SETUP-GUIADO.md](docs/SETUP-GUIADO.md). Tema/cores e atualização automática: seletor de tema no Dashboard e verificação de versão nova ao abrir.

O instalador inclui o componente **VB-CABLE (VB-Audio)**: baixa o pacote padrão oficial de https://vb-audio.com/Cable/, confere o SHA-256 e abre o setup oficial da VB-Audio. O VB-CABLE é **donationware** da VB-Audio (www.vb-cable.com) — doações bem-vindas; o ZEUS não embute nem modifica o driver, e as variantes A+B/C+D não são instaladas. Se já estiver instalado, nada é baixado; se falhar, o ZEUS instala normalmente e avisa. Pode ser preciso reiniciar o Windows após a primeira instalação do driver.

**Discord/CS2:** escolha **CABLE Output** como entrada de voz (no Discord, perfil de entrada **Estúdio**). Detalhes em [docs/BETA-0.12.md](docs/BETA-0.12.md). A versão portátil é um ZIP com o executável e o runtime .NET incluído. Os executáveis da beta ainda não têm assinatura de código, então o Windows SmartScreen pode mostrar um alerta ao executar o instalador ("Mais informações" → "Executar assim mesmo"); a candidatura de assinatura gratuita à SignPath Foundation foi enviada e aguarda resposta. Confira o SHA-256 da distribuição comparando com o `SHA256SUMS.txt` da release e mantenha as proteções do Windows ativas.

A Beta 0.7 usa o atalho **ZEUS Audio Control** e uma pasta de instalação própria. No primeiro uso, ela copia os dados da Beta 0.5, com fallback para a Beta 0.4, para `%LOCALAPPDATA%\ZeusAudioControl\Beta07`. A Beta 0.4 permanece disponível no [pré-lançamento v0.4.0-beta.1](https://github.com/luissimoes0106-lab/zeus-audio-control/releases/tag/v0.4.0-beta.1) ou na [execução que gerou seus pacotes](https://github.com/luissimoes0106-lab/zeus-audio-control/actions/runs/45536265411).

## Uso

- **Visão geral** mostra os dispositivos selecionados, volumes, nível do microfone, formato de saída, perfis, filtros e uso de CPU e RAM.
- **Áudio** controla os endpoints do Windows. Ajuste o EQ pelos controles ou arraste a curva. Os efeitos também se aplicam a arquivos tocados no ZEUS. Para WAV com máscara de canais compatível, ative a espacialização estéreo antes de abrir o arquivo.
- **Microfone** inclui controle de ganho, redução adaptativa de ruído constante, filtro passa-altas, presença, gate com ataque/sustentação/liberação, compressor e limitador. Os perfis Comunicação, Studio, Gaming e Gravação podem ser ajustados e exportados.
- **Rotas** encaminha áudio em tempo real, exibe a forma de onda original e de saída, o espectro e os contadores. A escuta local deve usar fones e começar com volume baixo. Para aplicar mudanças de voz ou de dinâmica a uma rota em andamento, pare e reinicie a rota. Os ajustes de EQ de saída são aplicados durante a reprodução.
- **Configurações** permite mudar o idioma e o modo simples/avançado, salvar aliases, importar e exportar perfis e restaurar padrões.

A opção **Áudio de aplicativos** requer um cabo virtual confiável já instalado e escolhido pelos aplicativos ou pelo Windows. A opção **Microfone para aplicativos** usa a entrada virtual desse cabo para disponibilizar o microfone processado. O aplicativo ZEUS não instala drivers nem troca dispositivos padrão; o instalador apenas oferece baixar e abrir o setup oficial do VB-CABLE da VB-Audio, com a sua confirmação. Veja a [arquitetura de áudio, configuração e limites](docs/AUDIO-BETA-0.5.md).

## Desenvolvimento e distribuição

```powershell
dotnet run --project tests/ZeusAudioControl.Tests -c Release
dotnet build src/ZeusAudioControl -c Release -r win-x64
dotnet run --project src/ZeusAudioControl
```

O GitHub Actions testa e compila em Windows, gera instalador/ZIP/hashes, valida a interface em tamanhos diferentes e testa instalação e remoção no runner Windows. Os artefatos da Beta 0.9 ficam vinculados à execução da branch.

**Sobre o ZEUS** abre a verificação de versões públicas no GitHub quando solicitada. O download e a execução do instalador são manuais. Os controles de áudio continuam disponíveis offline.

Consulte a [matriz operacional da Beta 0.7](docs/BETA-0.7-OPERACIONAL.md) para usar rotas simultâneas, Smart Volume, Voice Shield e recuperação de atualizações.

A Beta 0.7.1 acrescenta o [ZEUS Intelligence Pack](docs/BETA-0.7.1-INTELLIGENCE.md) e usa a mesma pasta e os mesmos perfis da Beta 0.7.

A Beta 0.7.2 integra o [ZEUS Gaming Mode e o diagnóstico seguro do H510-PRO Wireless](docs/BETA-0.7.2-GAMING.md).

A Beta 0.7.3 integra Smart Voice, calibração avançada, páginas permanentes de Mixer e Perfis, Audio Doctor revisto e a captura passiva opcional do H510-PRO. Veja a [auditoria e os limites técnicos](docs/BETA-0.7.3.md).

Consulte a [documentação da Beta 0.12](docs/BETA-0.12.md), a [da Beta 0.11](docs/BETA-0.11.md), a [da Beta 0.10](docs/BETA-0.10.md), a [da Beta 0.9](docs/BETA-0.9.md), a [da Beta 0.8](docs/BETA-0.8.md) e o [changelog](CHANGELOG.md).

## Code signing policy

Free code signing provided by SignPath.io, certificate by SignPath Foundation.

- **Authors:** [luissimoes0106-lab](https://github.com/luissimoes0106-lab)
- **Reviewers:** [luissimoes0106-lab](https://github.com/luissimoes0106-lab)
- **Approvers:** [luissimoes0106-lab](https://github.com/luissimoes0106-lab)

This program will not transfer any information to other networked systems
unless specifically requested by the user or the person installing or
operating it. The only optional network transfer is the VB-CABLE component:
with the user's confirmation, the installer downloads the official VB-Audio
package from vb-audio.com and opens VB-Audio's own setup; VB-CABLE is
donationware by VB-Audio and is never bundled or modified by ZEUS.

Bundled open-source components: NAudio (MIT) and RNNoise (BSD-3-Clause, see
`licenses/RNNoise.txt` and `third_party/rnnoise`).
