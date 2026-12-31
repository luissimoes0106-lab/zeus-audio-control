# ZEUS Audio Control Beta 0.12

## Novidades

- **Assistente guiado de primeira abertura**: quem instala pela primeira vez
  é guiado em 5 passos simples — fone e microfone detectados, conferência
  do VB-CABLE, rota montada e iniciada com confirmação, teste de microfone
  ("fala aí pra testar", com medidor ao vivo) e resumo de como usar no
  Discord/CS2 (entrada **CABLE Output**). Dá para pular qualquer passo e
  refazer depois em Configurações → "Refazer configuração guiada". Quem já
  usa o ZEUS não é alterado e nunca vê o assistente sozinho. Detalhes em
  [SETUP-GUIADO.md](SETUP-GUIADO.md).
- **Fone 3D refinado**: o modelo do H510-PRO ficou mais parecido com o fone
  real — conchas grandes e quase redondas, almofada do arco vermelha por
  dentro e contínua, almofadas de tecido grossas, yokes metálicos finos e
  microfone boom longo com a espuma perto do centro. O enquadramento no
  cartão ganhou respiro: o fone inteiro cabe, sem cortar o topo do arco,
  mesmo girando. Geometria original gerada em código, sem foto/logo de
  marca. Detalhes em [HEADSET-3D.md](HEADSET-3D.md).

Tudo da Beta 0.11 continua: qualquer fone detectado com modelo 3D e cor da
marca, bateria Bluetooth automática, primeira abertura neutra com perfis
prontos e o componente VB-CABLE oficial no instalador.

## Como baixar

O download desta release é o **pacote completo**
(`ZEUS-Audio-Control-Beta-0.12-Complete-x64.zip`): extraia o ZIP e rode o
`ZEUS-Audio-Control-Beta-0.12-Setup-x64.exe` que está dentro dele. O pacote
já traz o instalador, a versão portátil, o `SHA256SUMS.txt` e as notas da
versão.

## Assinatura de código e SmartScreen

O instalador desta beta **ainda não tem assinatura de código**, então o
Windows SmartScreen pode mostrar um alerta ao executá-lo ("Mais
informações" → "Executar assim mesmo"). A candidatura de assinatura
gratuita à SignPath Foundation foi enviada e aguarda resposta; veja a seção
**Code signing policy** no README. Antes de instalar, confira a integridade
do pacote baixado comparando o SHA-256 dele com o `SHA256SUMS.txt` desta
release, e execute o instalador com o ZEUS fechado.
