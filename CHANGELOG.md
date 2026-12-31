# Changelog

## Beta 0.12 — 2026-12-31

- Fone 3D refinado: modelo mais parecido com o H510-PRO real (conchas grandes e quase redondas, almofada do arco vermelha por dentro, microfone boom longo até o centro) e enquadramento com respiro no cartão, sem cortar o topo do arco.
- Configuração guiada na primeira abertura: assistente em 5 passos (fone/microfone detectados, VB-CABLE, rota montada e iniciada com confirmação, teste de microfone com medidor ao vivo e resumo com Discord/CS2 = CABLE Output). Dá para pular e refazer em Configurações; quem já usa não é alterado e nunca vê o assistente sozinho.

## Beta 0.11 — 2026-12-31

- Dashboard reconhece qualquer fone de saída (marca, Bluetooth/USB/cabo, over-ear/earbuds/caixa) e mostra modelo 3D genérico com cor da marca na tela principal, girando suave e arrastável; conectar/desconectar atualiza na hora. Geometria original em código, sem foto/logo de marca e sem precisar de assinatura digital.
- Bateria automática do fone selecionado: Bluetooth clássico (ex.: JBL) pela propriedade PnP que o Windows popula via HFP e Bluetooth LE pelo GATT; dongle 2.4 GHz/USB/cabo mostram estado honesto de não exposta. Seleção manual BLE continua no Battery Monitor.
- Primeira abertura neutra para qualquer pessoa: perfis "Voz destacada" (favorito) e "Competitivo", voz padrão moderada, sugestão de EQ pelo fone detectado e dispositivo principal do Windows como padrão. Quem já usa não é alterado; perfis salvos antigos (ex.: "CS2 - Competitivo") continuam reconhecidos.

## Beta 0.10

- Redução de ruído por IA (RNNoise, BSD-3-Clause) no Smart Voice, com liga/desliga e intensidade; presets Discord/Gaming ligam em 70%, perfis existentes intactos e fallback limpo sem o rnnoise.dll.
- Áudio espacial 3D estéreo (mid/side + crossfeed, sem driver) na rota de áudio de aplicativos, com escolha salva junto da rota.
- Bateria do H510-PRO pelo dongle 2.4 GHz investigada: o receptor 040B:0897 não expõe o nível ao PC; nenhum comando é enviado ao canal vendor. Diagnóstico passivo mantido.
- Código completo na main, release construída pelo GitHub Actions e política de assinatura (SignPath Foundation) preparada.

## Beta 0.9

- Tela inicial de modos (Jogar, Call/Discord, Stream, Música/Filme) com opções 1 Competitivo / 2 Equilibrado / 3 Imersivo no Jogar, mapeando perfis salvos sem alterá-los.
- Persistência completa: rota ativa religa sozinha após reiniciar (mesma combinação já confirmada), salvar automático, detecção cabo x wireless do H510 e alerta de microfone mudo. Backup automático dos dados salvos antes da migração.
- Usuário novo já abre configurado: perfis Luis - Voz baixa (favorito) e CS2 - Competitivo, EQ e Smart Voice de referência, rota de microfone pré-selecionada para o CABLE Input. Usuário existente não é alterado.
- Instalador com componente VB-CABLE (VB-Audio, donationware): baixa o pacote padrão oficial, confere o SHA-256 e abre o setup oficial; pula se já instalado e não trava o ZEUS se o driver falhar.

## Beta 0.8

- Menu WPF agrupado e recolhível, paleta ZEUS e Dashboard com dispositivos, histórico de picos, curva de EQ, sessões e status.
- Faders verticais no mixer, ícones de executáveis, nível medido de sessão e volume geral.
- Smart Voice com presets, controles vinculados ao DSP original e medidores de entrada e saída da rota de microfone.
- Biblioteca de perfis com duplicação, renomeação, exclusão confirmada, favoritos, importação, exportação e associação por executável.
- Backup local verificado de preferências e perfis, com preparação da restauração.
- Battery Monitor para BLE e acesso ao diagnóstico passivo H510-PRO.
- Seleção visual do Gaming Mode e atalhos do Quick Control.
- Pacotes x64 com hashes. O fluxo de validação inclui atualização a partir da Beta 0.7.3 e capturas WPF.
