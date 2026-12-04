# Headset 3D no Dashboard

## Uso

1. Conecte o receptor do Redragon H510-PRO Wireless. Quando o Windows disponibilizar a saída de áudio, o Dashboard associa o nome do dispositivo ao modelo 3D incluído. Isso não muda a saída selecionada nem confirma o pareamento sem fio enquanto o receptor mantém o endpoint ativo.
2. Arraste o modelo para girar. Com o foco no modelo, as setas giram a visualização e Home centraliza.
3. Em **Personalizar headset**, selecione o dispositivo, indique seu modelo e a cor que ele tem. Escolha separadamente como quer vê-lo no Dashboard. **Cor personalizada** aceita cor principal e detalhe para cada uma dessas escolhas no formato `#RRGGBB`. O nome opcional só aparece no cartão visual.
4. Headsets sem geometria conhecida usam uma representação genérica. Importar um nome de outro modelo adiciona uma identificação visual que pode usar a geometria genérica. As opções do catálogo são paletas de visualização, independentemente das variantes de fábrica.

A geometria do H510-PRO é uma representação original feita com base nas proporções e nos detalhes visíveis no [manual e nas imagens oficiais da Redragon](https://www.redragon.com.br/zeus-pro). A renderização usa o WPF e não roda uma animação em segundo plano. A seleção visual não envia comandos de RGB ao fone.

## Adicionar opções do site

**Buscar opções no site** lê um catálogo JSON por HTTPS quando solicitado. O exemplo desta branch fica em [headset-colors.json](headset-colors.json). **Importar JSON** lê o mesmo formato de um arquivo local. Cada entrada usa um identificador único. Identificadores já salvos são preservados em novas importações, e identificadores da interface são reservados.

```json
{
  "version": 1,
  "colors": [
    {"id": "azul-petroleo", "name": "Azul petróleo", "shell": "#1C3440", "accent": "#55D6E6"}
  ],
  "models": [
    {"id": "meu-over-ear", "name": "Meu headset over-ear", "variant": "generic"}
  ]
}
```

A versão 1 aceita as geometrias `generic` e `h510-pro-wireless`, até 48 novos modelos e 48 novas cores no catálogo local. O tamanho máximo de cada importação é 16 KiB. O link deve retornar o JSON diretamente, sem redirecionamentos. O aplicativo salva cores, modelos importados e personalizações em `headsets.json` na pasta de dados Beta07. Esse arquivo integra o backup de configurações existente. Depois da primeira importação, as opções ficam disponíveis offline.
