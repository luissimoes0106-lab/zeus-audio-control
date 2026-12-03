# ZEUS Audio Control Beta 0.8

A Beta 0.8 mantém o aplicativo WPF, as rotas WASAPI e os motores de equalização e voz. O Dashboard inclui os endpoints selecionados, formas de onda das rotas ativas e histórico de picos dos endpoints, sessões de reprodução, curva de EQ, CPU e memória do processo e informações de bateria de um dispositivo BLE pareado. Os indicadores de pico mostram amostras periódicas do nível reportado pelo Windows.

## Operação

- **Dispositivos** seleciona a saída e o microfone. **Rotas virtuais** configura os caminhos WASAPI. A instalação de cabo virtual fica a cargo do usuário.
- **Audio Mixer** controla volume e mute de sessões ativas. As categorias usam as associações de jogos e voz, aplicativos de mídia reconhecidos e a sessão de sistema. Uma rota pode transportar várias sessões.
- **Equalizador** edita as dez bandas existentes. A curva acompanha os ganhos do perfil. O espectro aparece quando o ZEUS recebe amostras de uma rota de reprodução ativa.
- **Smart Voice** oferece presets, supressão adaptativa, ganho, limitador, gate, compressor, Voice Shield, calibração e acesso ao teste local original/processado. O comparativo de gravação fica em Microfone. A opção manual de 18% permanece disponível.
- **Battery Monitor** lê a característica de bateria de um dispositivo BLE pareado. A leitura pertence ao dispositivo selecionado no painel. O H510-PRO Wireless mantém diagnóstico passivo e indicação de protocolo desconhecido.
- **Gaming Mode**, **Audio Doctor** e **Quick Control** reutilizam seus serviços, regras, histórico e integração com a bandeja.

## Dados de perfil e compatibilidade

A pasta de configurações continua em `%LOCALAPPDATA%\ZeusAudioControl\Beta07`. A biblioteca usa `Profiles\*.json`. O JSON exportado versão 1 guarda:

- Voz: ganho, estado do Studio, passa-altas, gate, limiar do gate, compressor, presença, supressão adaptativa, ataque, hold e release do gate, limiar e razão do compressor, Voice Shield, ganho automático e teto do limitador.
- Equalizador: reforço de graves, os dez ganhos de banda e os controles de graves, médios e agudos. Arquivos legados com onze valores e perfis de voz sem envelope também são lidos.
- Favoritos e associações por executável ficam em `intelligence.json`. A configuração do computador e os volumes individuais das sessões são persistidos separadamente.

## Atualização e rollback

1. Use **Configurações → Criar backup** para guardar as configurações e a biblioteca de perfis com SHA-256. **Preparar restauração** verifica o backup e extrai os dados para uma pasta separada. Encerre o ZEUS pela bandeja antes de substituir os dados usados pelo aplicativo.
2. Baixe o pacote do job **Windows build**. Compare o SHA-256 do instalador com `SHA256SUMS.txt` antes de executar. O local de instalação permanece o mesmo.
3. Abra a Beta 0.8 e confira a saída, o microfone e os perfis. Ative as rotas necessárias depois de conferir os endpoints.
4. Para voltar à Beta 0.7.3, feche o ZEUS pela bandeja e execute o instalador do [build de referência](https://github.com/luissimoes0106-lab/zeus-audio-control/actions/runs/45722452043). Se precisar voltar também aos dados anteriores, copie primeiro os dados atuais para outro local e restaure o backup de `Beta07` com o aplicativo fechado.

## Investigação de bateria

A [documentação da Microsoft](https://learn.microsoft.com/en-us/windows-hardware/design/accessory-guidelines/bluetooth-accessory-guidelines/bluetooth-accessory-guidelines-battery-profiles-services) descreve o Battery Service para BLE. A [documentação Redragon](https://www.redragonzone.com/fs/show/1767000845157550.pdf) identifica o transporte do H510-PRO como dongle USB de 2,4 GHz. O [patch ALSA](https://kernel.googlesource.com/pub/scm/linux/kernel/git/wireless/wireless/%2B/2d184128f45afad7bfdc17d946339765555dbd38%5E%21/) confirma o identificador USB e trata um problema de áudio. O [projeto BatteryHub](https://github.com/ferloom/Wireless-Device-Battery-Monitor) também registra o protocolo de bateria como desconhecido para receptores com esse VID/PID. A revisão observada pela Beta 0.7.3 é 0x002A, coleção proprietária 0xF100. Falta validação física de um protocolo de leitura de bateria específico dessa revisão.

## Validação e desempenho

O fluxo Windows executa testes de DSP e persistência, build x64, controles básicos de navegação WPF, atualização a partir do instalador 0.7.3, instalação e remoção. As imagens produzidas pelo smoke registram o cliente WPF com o tamanho de janela solicitado. A rodada em hardware, conferência de DPI em monitores reais, acessibilidade com leitor de tela e comparação com áudio ativo exigem um desktop de teste.

O relatório de desempenho automatizado mede CPU do processo normalizada pela contagem de processadores lógicos e working set em MiB. Coleta seis amostras de dois segundos para cada versão no mesmo runner, após cinco segundos de estabilização, em repouso. Esses valores não representam desempenho em jogo, latência ou custo de DSP sob carga.
