# ZEUS Audio Control Beta 0.9

A Beta 0.9 é a versão "instalar e usar": quem instala pela primeira vez já abre o ZEUS configurado, com a rota de microfone pronta para Discord/CS2.

## O que já vem configurado (usuário novo)

Na primeira abertura, **somente se não existir nenhum dado salvo** (nem de versões anteriores), o ZEUS cria:

- Perfil **Luis - Voz baixa** (favorito) e perfil **CS2 - Competitivo**, com a equalização e a voz de referência do autor.
- Equalizador padrão e Smart Voice padrão iguais aos do perfil favorito (ganho alto para voz baixa, gate, compressor e presença já ajustados).

Quem já usa o ZEUS não é alterado: nenhum perfil ou ajuste existente é sobrescrito. A pasta de configurações continua em `%LOCALAPPDATA%\ZeusAudioControl\Beta07`.

## Rota pronta com VB-CABLE

A rota de microfone (headset → ZEUS → **CABLE Input**) vem pré-selecionada na primeira abertura. Você confirma os endpoints uma vez — a confirmação de segurança continua obrigatória — e nas próximas aberturas a rota religa sozinha.

O **VB-CABLE** é um driver de cabo virtual da **VB-Audio** (www.vb-cable.com), distribuído como **donationware** — doações bem-vindas em https://vb-audio.com/Cable/. O ZEUS não embute nem modifica o driver: o instalador, com o componente marcado, baixa o pacote padrão oficial direto do site da VB-Audio, confere o SHA-256 e abre o setup oficial da VB-Audio (um prompt de administrador). Se o VB-CABLE já estiver instalado, nada é baixado. Se a instalação do driver falhar, o ZEUS instala normalmente e avisa. As variantes VB-CABLE A+B/C+D não fazem parte da instalação. Instalação silenciosa (`/S`) ou `/NOVBCABLE` pula essa etapa.

Depois de instalar o VB-CABLE pela primeira vez, pode ser preciso **reiniciar o Windows** para o CABLE Input/Output aparecer.

## Discord / CS2

1. Abra o ZEUS e confirme os endpoints da rota de microfone (headset → CABLE Input).
2. No **Discord**: Configurações de Voz e Vídeo → dispositivo de entrada **CABLE Output**, perfil de entrada **Estúdio** (sem processamento, para não duplicar o tratamento do ZEUS).
3. No **CS2**: dispositivo de entrada de voz **CABLE Output**.

## Voltar para a Beta 0.8

Feche o ZEUS pela bandeja e execute o instalador da Beta 0.8. Perfis e ajustes são os mesmos arquivos; o seed da 0.9 só cria arquivos para usuário novo e não muda o formato de nada.
