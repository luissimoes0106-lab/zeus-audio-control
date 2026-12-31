# Configuração guiada (primeira abertura)

Na primeira abertura, o ZEUS abre um assistente em 5 passos para deixar
tudo pronto sem a pessoa precisar entender de rota de áudio:

1. **Fone e microfone** — detectados automaticamente (dispositivo
   principal do Windows); dá para trocar na hora se não forem os certos.
2. **VB-CABLE** — o ZEUS confere se o cabo virtual da VB-Audio está
   instalado. Se faltar, abre a página oficial (o driver é donationware
   e nunca é embutido no ZEUS; o instalador do ZEUS já baixa o pacote
   oficial e confere o SHA-256 quando o componente é marcado). Depois de
   instalar, pode ser preciso reiniciar o Windows uma vez.
3. **Rota de voz** — o ZEUS mostra em linguagem simples como vai ligar
   (microfone → tratamento do ZEUS → CABLE Input) e, com o clique de
   confirmação, monta e inicia a rota pelo mesmo caminho seguro de
   Rotas virtuais.
4. **Teste de microfone** — "fala aí pra testar": medidor ao vivo com
   veredito (silêncio, baixinho, perfeito ou estourando).
5. **Resumo** — o que ficou pronto e como usar: no Discord, entrada
   **CABLE Output** com perfil **Estúdio**; no CS2 e outros jogos,
   entrada de voz **CABLE Output**. O ZEUS precisa ficar aberto.

Dá para pular em qualquer passo. Quem já usa o ZEUS não é alterado e
nunca vê o assistente sozinho; para refazer, Configurações → "Refazer
configuração guiada" (ou o cartão "Primeira configuração" no Dashboard).
