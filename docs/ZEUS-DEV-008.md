# ZEUS-DEV-008 — Auditoria e plano da Beta 0.8

Base confirmada: `feature/beta-0.7.3`, commit `f08c21d588a67bb4c8ab010cd5c4e85f97ca1eae`. Trabalho isolado em `feature/beta-0.8-premium`.

## Inventário

- `MainWindow.xaml` e `Theme.xaml` definem o shell, controles WPF, páginas de áudio, microfone, rotas e configurações. Os arquivos parciais constroem mixer, perfis e Smart Voice. Gaming, Intelligence, Audio Doctor, diagnóstico HID e Quick Control usam janelas auxiliares.
- `MainWindow.Routing.cs`, `AudioRoute.cs` e `AudioProcessing.cs` incluem WASAPI, EQ de dez bandas, análise de espectro e DSP de voz. `GamingRules.cs` e `VoiceRules.cs` implementam seleção de perfis. O mixer opera nas sessões reais de saída do Windows.
- `ProfileFile.cs` grava JSON de forma atômica e lê perfis antigos. Os controles de volume e dispositivos já usam Windows Core Audio. `MainWindow.Devices.cs` lê GATT BLE. `H510Diagnostics.cs` mantém diagnóstico e captura passiva.
- A interface de partida tem menu estreito, cartão de volume em anel e páginas com controles empilhados. As referências aprovadas pedem navegação categorizada, cabeçalho e cartões metálicos, telemetria no contexto, faders verticais e EQ em destaque. Os textos de bateria, latência e sessões nas imagens são exemplos visuais.

## Plano técnico

1. Aplicar paleta e componentes WPF compartilhados, preservando a marca e os controles existentes. Atualizar o shell, navegação, dashboard e apresentações de mixer, EQ e voz.
2. Reutilizar serviços de Gaming, perfis, bateria e diagnósticos. Preservar as rotas, o formato dos perfis e a configuração de redução adaptativa de 18%.
3. Exercitar navegação em tamanhos de referência e validar build, regras, persistência e instalador no fluxo Windows existente. Registrar limites de hardware, DPI, desempenho e telemetria.

## Baseline

O [Windows build 59](https://github.com/luissimoes0106-lab/zeus-audio-control/actions/runs/45722452043) da Beta 0.7.3 concluiu com sucesso. O fluxo inclui testes sintéticos, build, empacotamento, instalação, smoke WPF em três dimensões e remoção. A base não registra comparação controlada de CPU/RAM nem dados de hardware para o H510-PRO.
