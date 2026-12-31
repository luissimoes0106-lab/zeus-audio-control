# Fone em 3D, detecção genérica e bateria

## O que aparece no Dashboard

O cartão principal mostra o dispositivo de saída selecionado no ZEUS:

- **Nome reconhecido** a partir do endpoint do Windows (ex.:
  `Fones de ouvido (JBL Tune 510BT)` vira **JBL Tune 510BT**), com marca,
  transporte (Bluetooth, USB/dongle, cabo, virtual) e formato
  (over-ear, earbuds, alto-falante).
- **Modelo 3D genérico** gerado em código (WPF `Viewport3D`), com a cor
  típica da marca detectada. Não é foto nem logo do fabricante. Arraste
  para girar; com foco no modelo, as setas giram e Home recentraliza.
  Ele gira sozinho devagar quando visível, exceto se as animações do
  Windows estiverem desligadas (redução de movimento) ou após você
  arrastar.
- **Bateria** quando o Windows a expõe (abaixo).

Conectar ou desconectar um fone, ou trocar a saída em Dispositivos,
atualiza nome, modelo e bateria automaticamente. Sem seleção salva, o
ZEUS usa o dispositivo principal do Windows.

## Bateria: o que funciona e o que não funciona

| Tipo de fone | Bateria no ZEUS |
| --- | --- |
| Bluetooth clássico (JBL, Sony, Bose etc.) | Sim, quando o Windows mostra o nível em Configurações > Bluetooth. O ZEUS lê a mesma propriedade PnP que o Windows popula via HFP, casando pelo nome do fone. |
| Bluetooth LE com serviço de bateria | Sim, via GATT (mesma leitura do Battery Monitor, agora automática pelo nome). |
| Dongle 2.4 GHz (ex.: H510-PRO) | Não. O receptor não expõe o nível ao Windows; o ZEUS mostra esse estado sem inventar número. |
| USB com fio / cabo P2 | Não se aplica / não exposta. |

Se o Windows não mostrar a bateria do seu fone Bluetooth em
Configurações > Bluetooth e dispositivos, o ZEUS também não consegue
lê-la — ele não fala protocolos proprietários de fabricante.

A seleção manual de dispositivo BLE continua disponível na página
**Battery Monitor**.

## Primeira abertura em outro PC

- Perfis neutros prontos: **Voz destacada** (favorito) e
  **Competitivo**, com voz padrão moderada.
- Sugestão de EQ a partir do fone detectado (earbuds/Bluetooth → música,
  headset USB/cabo → Gaming FPS, alto-falante/virtual → neutro).
- Rota de microfone pré-selecionada para o CABLE Input, aguardando a
  confirmação de endpoints existente.
- Quem já usa o ZEUS não é alterado: nenhum perfil, ajuste ou seleção
  salva é sobrescrito. Perfis antigos salvos (ex.: "CS2 - Competitivo")
  continuam reconhecidos pelos modos da tela inicial.

Nada disso depende de assinatura digital: a assinatura só afeta o aviso
do SmartScreen na instalação.
