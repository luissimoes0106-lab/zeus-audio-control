## Beta 0.17.2
- Mouse FPS visivel de verdade: janela grande e redimensionavel (limitada a area util da tela, 1080p com escala incluido), abas Visao geral/Calculadora/Testes/Perfis/Delay-Spin-out e barra de rolagem vertical sempre visivel em cada aba. Antes a janela estourava a tela e cortava as configuracoes sem rolar.
- Teste de polling honesto: botao de 5 segundos contando relatorios crus do mouse (Raw Input) com orientacao de circulos continuos; sem Raw Input, avisa que o numero da tela (~60-70 Hz) e teto do monitor, nao do mouse.
- Audio/mic/perfis/rota/conta/tema intactos.

## Beta 0.17.1
- Mouse brabo: bateria real Delux M900 Pro pelo receiver, diagnóstico delay passo a passo, anti-spin-out, config recomendada. Audio intacto.

## Beta 0.16.0
- Mouse FPS: benchmark, perfis por jogo, guia, histórico, export/import, checklist Delux.

# Changelog

## Beta 0.15.0

- Nova secao Mouse FPS (objetivo FPS, sem macro/injecao/risco de ban): calculadora eDPI/cm360 + conversor CS2/Valorant/Apex/Overwatch, checklist seguro lendo aceleracao e velocidade reais do Windows, teste de polling/clique/double-click e perfis de mouse salvos. Pensado pro Delux M900 Pro (PAW3395); DPI/polling/LOD seguem no driver oficial Delux. Audio/mic/perfis/rota/conta/tema intactos.

## Beta 0.14.3

- Iniciar com o Windows garantido: instalador/atualizacao gravam a chave de inicializacao e o app a repara a cada abertura (padrao ligado, inclusive quem ja usava; desmarcar no app e respeitado). Luis reiniciou e o ZEUS nao tinha aberto.
- Correcao urgente de abertura: renderizacao por software apos UCEERR_RENDERTHREADFAILURE (0x88980406) na 0.14.2; logos transparentes mantidas, perfis intactos.

## Beta 0.14.2

- Logos/fotos 3D das 5 cores sem fundo preto (transparente) no app, ícone e página de download — sem quadrado preto, brilho/cor mantidos.

## Beta 0.14.1

- Conta ZEUS é uma só: criou na página, entra no app com o mesmo e-mail/senha (e vice-versa). Menu Conta mostra nome em destaque + e-mail + papel (admin/usuário), nome salvo junto da sessão e atualizado do servidor ao abrir. Na página, logado mostra "Olá, nome".
- E-mail de boas-vindas ao criar conta (Brevo, gratuito sem domínio próprio) quando a chave estiver configurada no Worker; se o e-mail falhar, o cadastro segue normal.

## Beta 0.14

- Conta ZEUS: criar conta, entrar e manter logado no PC (sessão salva com DPAPI, 30 dias, sair quando quiser), igual app de academia. Luis é o admin (primário) e cria convites; Arthur e demais entram como usuários comuns definindo a própria senha. Backend mínimo na Cloudflare (Worker zeus-accounts + D1 isolado, PBKDF2, rate limit, sessão revogável). Conta nunca bloqueia o uso offline.
- Página de download com login/cadastro: download liberado pra quem está logado, admin cria convite pela página.
- Duas configurações prontas na primeira instalação, baseadas nos perfis validados: Competitivo (Jogar/CS, IA forte) e Voz destacada (Call/Meet, presença alta, IA leve). Usuário existente não é tocado.
- Passo a passo didático: assistente guiado em 6 passos, novo passo explica os 2 perfis prontos e a conta em português simples.

## Beta 0.13.5

- Atualizar em 1 clique de verdade: banner e tela Atualizações mostram "Beta atual → Beta nova" e o resumo do que muda (notas da release), botão principal baixa com progresso em %, verifica SHA-256, faz backup, instala silencioso e reabre. GitHub Releases virou link opcional, não o caminho.
- Se a versão foi anunciada mas o instalador ainda não foi publicado, o ZEUS diz isso claramente e mantém o botão desligado, em vez de mandar pra página. Sem atualização, diz qual é a instalada e qual é a última publicada.

## Beta 0.13.4

- Tema preto + segunda cor, sem mescla: trocar pra roxo/amarelo/azul/verde troca TODO o vermelho pela cor escolhida — gradientes derivados só da cor do tema com preto (o meio dos gradientes continuava vermelho), textos/ícones de destaque acompanham a troca, medidor e detalhe do fone 3D seguem a cor do tema.
- Dashboard reordenado: "Bem-vindo ao ZEUS" com saída/microfone e a seção Tema/Cor sobem pro topo, antes dos modos "O que tu vai fazer agora?". Assistente guiado e aviso de atualização seguem visíveis.

## Beta 0.13.3

- Correção do crash ao trocar de tema: brushes do tema nunca mais são mutados depois de usados (o WPF congela brushes em estilos e a segunda aplicação lançava exceção). Cada troca cria brushes novos. Tema e fone 3D viraram cosméticos protegidos: se falharem, o ZEUS abre sem eles em vez de fechar.

## Beta 0.13.2

- Correção de abertura: logos/ícone regenerados em PNG RGBA (a 0.13.1 fechava na abertura porque o decodificador de imagem do Windows rejeitava o PNG sem alfa dentro do ícone) e imagem de marca carregada em código com proteção — se uma imagem falhar, o ZEUS abre sem ela em vez de fechar.

## Beta 0.13

- Tema/cores: seletor no Dashboard com 5 logos novas (vermelho padrão, roxo, amarelo, azul, verde); logo e cor de destaque mudam juntos, fundo preto escuro mantido, escolha salva. Ícone novo do app/área de trabalho.

- Atualização automática: ao abrir, o ZEUS procura versão nova nas releases públicas e mostra banner no Dashboard; um clique baixa, verifica SHA-256, faz backup, instala silencioso sem tocar no VB-CABLE e reabre atualizado. Liga/desliga em Atualizações. Release precisa publicar Setup-x64.exe + SHA256SUMS.txt (ver docs/ATUALIZACAO-AUTOMATICA.md).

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
