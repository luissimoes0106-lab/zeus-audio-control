# Changelog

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
