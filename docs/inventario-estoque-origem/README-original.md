# Cálculo de inventário de estoque – Afixcode

Projeto para dimensionar equipe e custo de inventários de estoque feitos pela Afixcode
com técnicos de inventário experientes. Objetivo atual: evoluir para uma **rotina de
cálculo de estoque** reutilizável em propostas.

## Estado atual
- `src/calculo_inventario.py` – lógica de cálculo (CLI, premissas por argumento).
- `src/gerar_planilha.py` – gera `planilhas/dimensionamento_inventario.xlsx` com fórmulas
  (abas Resumo, Premissas, Cálculo). Recalcular com LibreOffice após gerar.
- `docs/historico.md` – contexto da conversa que originou o projeto.

## Modelo de cálculo
- Uma contagem por dia, até 3 contagens em 3 dias:
  1ª completa, 2ª cega completa, 3ª só das divergências (~10% dos SKUs).
- Dimensionamento por SKU (posição), não por peça, porque a média é baixa (~6,3 peças/SKU).
- Contadores/dia = ROUNDUP((SKUs ÷ produtividade) ÷ horas efetivas).
- Apoio: 1 líder a cada 9 contadores, 1 coordenador, 1 analista de dados por dia.
- Custo = pessoas × horas pagas × valor da hora-homem (+ contingência opcional).

## Premissas padrão (cliente de referência)
| Item | Valor | Origem |
|---|---|---|
| SKUs | 9.213 | cliente |
| Peças | 58.121 | cliente |
| Produtividade 1ª/2ª | 80 SKUs/h/técnico | estimativa |
| Produtividade 3ª | 40 SKUs/h/técnico | estimativa |
| Divergência p/ 3ª | 10% | estimativa |
| Turno A | 8h pagas / 6,5h efetivas | padrão |
| Turno B | 12h pagas / 10h efetivas (17h–05h) | janela do cliente |
| Hora-homem | R$ 160,00 | definido pelo usuário |

## Resultados de referência
- Turno 8h: 18 contadores, 22 pessoas no pico, 408 HH, R$ 65.280,00.
- Turno 12h: 12 contadores, 16 pessoas no pico, 456 HH, R$ 72.960,00.

## Fora do escopo atual
Transporte entre galpões, contagem no destino (outro ciclo de ~115 HH produtivas),
deslocamento, equipamentos, impostos. O pedido original do cliente fala em contar
na origem, transportar e recontar no destino – confirmar se entra na rotina.
