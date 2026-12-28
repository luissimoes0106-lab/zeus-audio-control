# ZEUS Audio Control Beta 0.10

## Novidades

- **Redução de ruído por IA (RNNoise)** no Smart Voice: liga/desliga e
  intensidade (0-100%) nos controles avançados do microfone. Roda antes do
  gate/compressor, adiciona cerca de 20-30 ms de latência e usa a biblioteca
  RNNoise (BSD-3-Clause, código em `third_party/rnnoise`, licença em
  `licenses/RNNoise.txt`). Os presets Discord e Gaming ligam a IA em 70%;
  perfis existentes não são alterados (IA desligada até você ligar). Se o
  `rnnoise.dll` não estiver ao lado do executável, a etapa é pulada e a
  cadeia clássica funciona igual.
- **Áudio espacial 3D (estéreo)** na rota de áudio de aplicativos: expansão
  mid/side com crossfeed curto, sem driver e sem custo. Ligue em
  **Rotas → Áudio espacial 3D (estéreo)** antes de iniciar a rota; a escolha
  fica salva e religa com a rota. Conteúdo mono continua centrado.
- **Bateria do H510-PRO Wireless (dongle 2.4 GHz): continua sem leitura.**
  O receptor `040B:0897` (Weltrend/XiiSound) não expõe o nível de bateria ao
  PC e não existe comando HID público e seguro para consultá-lo; o canal
  vendor é associado a firmware/DRM, então o ZEUS não envia comandos de
  teste a ele. O diagnóstico passivo existente continua disponível. Se o
  headset for usado por Bluetooth pareado ao Windows, o nível que o próprio
  Windows reporta pode aparecer no Battery Monitor BLE.

## Assinatura de código

O código completo vive na branch `main` e os pacotes de release são
construídos pelo GitHub Actions a partir desse código, preparando o pedido
de assinatura gratuita à SignPath Foundation. Veja a seção
**Code signing policy** no README.
