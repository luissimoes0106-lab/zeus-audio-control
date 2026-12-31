# ZEUS Audio Control Beta 0.11

## Novidades

- **Fone em 3D na tela principal**: o Dashboard mostra um modelo 3D do fone
  de saída conectado, com a cor típica da marca, girando suave e arrastável
  (respeita a redução de movimento do Windows). Geometria original gerada em
  código — sem foto/logo de marca e sem precisar de assinatura digital.
  Detalhes em [HEADSET-3D.md](HEADSET-3D.md).
- **Qualquer fone detectado**: o ZEUS reconhece o dispositivo de saída de
  qualquer marca/tipo (JBL, Sony, HyperX, Redragon etc.; Bluetooth, USB/
  dongle, cabo, earbuds ou caixa), com nome limpo, marca, transporte e
  formato. Conectar, desconectar ou trocar a saída atualiza na hora. Sem
  seleção salva, o padrão é o dispositivo principal do Windows.
- **Bateria Bluetooth automática**: fones Bluetooth clássicos (ex.: JBL)
  pelo nível que o Windows lê via HFP e dispositivos Bluetooth LE pelo
  serviço GATT de bateria, casando pelo nome do fone. Dongle 2.4 GHz (como o
  do H510-PRO), USB e cabo não expõem bateria ao Windows — nesses casos o
  ZEUS mostra o estado honesto, sem inventar número.
- **Primeira abertura neutra**: quem instala pela primeira vez já abre com
  perfis prontos sem nome pessoal (**Voz destacada**, favorito, e
  **Competitivo**), voz padrão moderada e sugestão de EQ a partir do fone
  detectado. Quem já usa o ZEUS não é alterado: nenhum perfil ou ajuste
  existente é sobrescrito.

## Assinatura de código e SmartScreen

O instalador desta beta **ainda não tem assinatura de código**, então o
Windows SmartScreen pode mostrar um alerta ao executá-lo ("Mais
informações" → "Executar assim mesmo"). A candidatura de assinatura
gratuita à SignPath Foundation foi enviada e aguarda resposta; veja a seção
**Code signing policy** no README. Antes de instalar, confira a integridade
do arquivo baixado comparando o SHA-256 dele com o `SHA256SUMS.txt` da
release, e execute o instalador com o ZEUS fechado.
