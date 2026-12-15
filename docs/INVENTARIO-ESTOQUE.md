# Rotina de cálculo — Inventário de estoque

Tela **Inventário** (`/inventario`) · API `POST /api/v1/inventario/estoque/calcular` ·
motor em `backend/src/CalculoDespesas.Domain/Inventario/InventarioEstoque.cs`.
Origem: projeto `calculo-inventario-estoque` (Python), copiado em [inventario-estoque-origem](inventario-estoque-origem/).

## Abas

1. **Cliente** — título, nome do cliente, CNPJ (validado; a lupa busca razão social/telefone na Receita via BrasilAPI),
   contato (nome, e-mail, telefone) e lista de projetos salvos.
2. **Estoque e locais** — tipo de inventário (Estoque / Ativo — ativo ainda em definição), SKUs, soma de itens,
   locais, galpões por local, tipo de item (% pequeno / grande / pesagem, soma 100%) e tipo de local.
3. **Equipe e custos** — produtividade por SKU, dias e inventariantes (ligados), custo por hora ou por dia
   (inventariante e, opcionalmente, líder/coordenador/analista), impostos, margem, contingência e premissas avançadas.
4. **Resultado e relatório** — indicadores, equipe e custo, valor ao cliente, cronograma, memória de cálculo,
   relatório em **PDF (A4 paisagem)** e **Excel**.

## Regras

| Etapa | Regra |
|---|---|
| Produtividade efetiva | média ponderada pelo tempo: `1 ÷ (%peq ÷ P + %gr ÷ (P × 0,6) + %pes ÷ (P × 0,4))` |
| Contagens | 1ª completa, 2ª cega completa, 3ª só divergências (10% dos SKUs, a 50% da produtividade) |
| HH produtivas | soma de `SKUs ÷ produtividade` de cada contagem |
| Dias fixados | `inventariantes = ARRED.CIMA(HH ÷ (dias × horas efetivas))` |
| Inventariantes fixados | `dias = ARRED.CIMA(HH ÷ (inventariantes × horas efetivas))` |
| Líderes | maior entre `ARRED.CIMA(inventariantes ÷ 9)` e 1 por galpão |
| Coordenadores / analista | 1 por local / 1 por projeto |
| Custo | pessoas × dias × (custo/h × horas pagas, ou custo/dia) |
| Tipo de local | simples +0% · complexo +20% · desorganizado +35% · **risco: pendente de análise do Glauco** |
| Valor ao cliente | `custo × (1 + local) × (1 + contingência) ÷ (1 − impostos − margem)` |

Ao alterar **dias**, o sistema recalcula os inventariantes; ao alterar **inventariantes**, recalcula os dias;
alterar produtividade, SKUs, mix etc. recalcula a variável que não foi fixada.

Referência do projeto original (9.213 SKUs, 80 SKUs/h, 3 dias, turno 8h/6,5h, R$ 160/h, sem impostos/margem):
13 inventariantes, 17 pessoas, 408 HH, R$ 65.280,00 — verificado em `InventarioEstoqueTests`.

Fatores de item grande/pesagem (0,6 / 0,4), margem (20%) e impostos (18%) são valores iniciais editáveis — ajuste
conforme a experiência de campo.

## API (`/api/v1/inventario`)

| Rota | Uso |
|---|---|
| `POST /estoque/calcular` | Calcula sem salvar. Validação → 400 `{ erro, detalhes[] }` (mix ≠ 100%, SKUs zerados, tipo Ativo, horas inválidas…). |
| `POST /estoque` · `POST /estoque?id={id}` | Calcula e salva (novo) ou atualiza o projeto. O id volta no cabeçalho **`X-Inventario-Id`**; o corpo é o resultado. |
| `GET /estoque` | Projetos salvos (até 200, mais recentes primeiro). |
| `GET /estoque/{id}` | Entrada do projeto salvo (para reabrir/recalcular). |
| `DELETE /estoque/{id}` | Exclui o projeto. |
| `POST /estoque/exportar/excel` | Excel (abas Resumo, Cronograma, Memória de cálculo). O corpo é o **resultado** de `/estoque/calcular`, não a entrada. |
| `GET /cnpj/{numero}` | Razão social e telefone (BrasilAPI); CNPJ inválido → 400. |

O relatório PDF é gerado no navegador (`frontend/src/app/core/inventario.service.ts`, jsPDF, A4 paisagem).
O motor (`CalculadoraInventario.Calcular`) é uma função pura: outra aplicação .NET pode referenciar
`CalculoDespesas.Domain` e chamá-lo diretamente, com o mesmo resultado da API.

Exemplo mínimo:

```json
POST /api/v1/inventario/estoque/calcular
{ "titulo": "Distribuidora X", "skus": 12000, "itens": 85000, "locais": 2, "galpoesPorLocal": 2,
  "pctPequeno": 70, "pctGrande": 25, "pctPesagem": 5, "tipoLocal": "Complexo",
  "produtividadeSku": 80, "dias": 4, "resolver": "Inventariantes",
  "custos": { "base": "Dia", "inventariante": 450, "lider": 600, "coordenador": 900, "analista": 800 },
  "premissas": { "impostos": 0.18, "margem": 0.20, "contingencia": 0.05 } }
→ 16 inventariantes, 23 pessoas, 4 dias, custo R$ 61.488,00, valor ao cliente R$ 99.174,19
```
