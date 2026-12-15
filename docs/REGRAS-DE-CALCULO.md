# Regras de cálculo

Equivalência com a aba **"Estimativa de despesas"** (uma linha por unidade). Implementação:
`backend/src/CalculoDespesas.Domain/Calculo.cs` (`CalculadoraDespesas.Calcular`).

| Col. | Campo | Fórmula |
|---|---|---|
| E | Dias de trabalho | `ARREDONDAR.PARA.CIMA(itens / técnicos / produtividade)` |
| G | Finais de semana | `SE(ST_FDS="N"; 0; TRUNCAR(E / 5))` |
| H | Dias p/ despesas | `E + G × 2` |
| I | Quartos (duplos) | `ARREDONDAR.PARA.CIMA(técnicos / 2)` |
| J | Hospedagem | diária duplo × H × I |
| K | Alimentação | diária/técnico × H × técnicos |
| L | Carros | `ARREDONDAR.PARA.CIMA(técnicos / passageiros por carro)` |
| M | Locação | diária carro × H × L |
| N | Locomoção diária | valor × H |
| O | Locomoção único | valor fixo |
| Q | Passagem aérea | `SE(usa aéreo; passagem × técnicos; 0)` |
| — | Deslocamento terrestre | ônibus: passagem × técnicos · carro alugado: km × 2 × custo/km × carros |
| R | Outros | (J+K+M+N+O+Q + desloc. terrestre) × % outros |
| S | Subtotal | J+K+M+N+O+Q+R |
| T | Impostos | `SE(soma impostos="N"; 0; S / (1 − alíquota) − S)` |
| U | Total | S + T |

Os três exemplos da planilha (Matriz R$ 7.920,00; Filial R$ 8.360,00; Filial2 R$ 7.013,01) são verificados em
`CalculadoraTests`, assim como o caso EBANX (Curitiba R$ 14.236,60; São Paulo R$ 682,00).

## Diferença conhecida em relação à planilha

Na planilha, a coluna **F (St_FDS)** usa `PROCV(...; 12; ...)`, que retorna **Cst. Passagem Aérea** em vez da coluna
**ST_FDS** (14ª). Na prática a planilha **sempre** soma finais de semana — inclusive em "SP - Capital", marcada com
ST_FDS = "N". Por padrão o sistema **reproduz a planilha** (sempre soma FDS). Para usar a coluna ST_FDS como
pretendido, desligue **Parâmetros → "Reproduzir a planilha original nos finais de semana"**.

## Passagem com antecedência

A coluna "Cst. Passagem Aérea (c/ antecedência de +15 dias)" não é usada pela planilha. Fica **desligada** por padrão;
ao ligar em Parâmetros, é aplicada quando a data de início está a pelo menos *N* dias de hoje (padrão 15).

## Modo otimizado

Para cada cidade, substitui (nesta ordem de prioridade): valor padrão do cabeçalho → preço pesquisado online →
valor da planilha.

- **Passagem**: só se a classificação usa aéreo (planilha); origem = cidade-base (padrão São Paulo/SP).
- **Hospedagem**: só se a planilha prevê hospedagem (ex.: SP - Capital = 0, equipe local).
- **Alimentação**: diária = almoço + jantar (pesquisados) ou 2 × "Vr. refeição padrão".
- **Locação de carro**: diária média de carro econômico.
- Locomoção, % outros, regra de FDS e impostos seguem a planilha.

## Prazo

- Prazo em **dias úteis** ou **data limite** (conta seg–sex a partir do início; início vazio = próximo dia útil).
- **Paralela**: cada unidade com sua equipe; o prazo vale para cada unidade.
- **Sequencial**: a mesma equipe percorre as unidades; soma os dias.
- **Atraso**: dias necessários > prazo → sugere o nº mínimo de técnicos.
- **Equipe superdimensionada**: menos técnicos já cumpririam o prazo (ou, sem prazo, mais técnicos do que o
  necessário para concluir em 1 dia).
- Os avisos nunca bloqueiam o cálculo.

## Meio de transporte (por unidade)

| Opção | Passagem aérea | Carro alugado (locação diária) | Deslocamento terrestre |
|---|---|---|---|
| **Automático** (padrão) | conforme "Usa Aéreo" da planilha | sim | — |
| **Avião** | passagem × técnicos | não (locomoção local pela diária) | — |
| **Avião + carro alugado** | passagem × técnicos | sim | — |
| **Carro alugado** | — | sim | km (ida) × 2 × custo/km × nº de carros |
| **Ônibus** | — | não | passagem rodoviária ida+volta × técnicos |

- Distância: rota rodoviária (OpenStreetMap/OSRM) da cidade-base (Parâmetros) até a unidade; pode ser digitada.
- Custo/km do carro (padrão R$ 0,80: combustível + pedágio) e tarifa/km do ônibus (padrão R$ 0,25) ficam em Parâmetros.
- Modo otimizado: a passagem de ônibus é pesquisada online (ClickBus, Buser etc.); sem resultado, usa km × tarifa.

## Memória de cálculo

Cada unidade traz o passo a passo com os números usados (`UnidadeResultado.Memoria`), exibido na tela
(expandir a linha), no PDF (seção "Memória de cálculo") e no Excel (aba "Memória de cálculo").
