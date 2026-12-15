# Cálculo de Despesas — AFIXCODE

Sistema de estimativa de despesas de viagem para equipes de inventário, baseado na aba
**"Estimativa de despesas"** da *Tabela de vendas AFIXCODE* (parâmetros da aba **"Config. Est. despesas"**).

Ao abrir, o sistema pergunta qual cálculo usar:

| Modo | O que faz |
|---|---|
| **Padrão** | Reproduz as fórmulas da planilha com os parâmetros importados (UF × Capital/Interior). |
| **Otimizado** | Pesquisa online o custo médio de passagem aérea, hospedagem, refeição (almoço + jantar) e locação de carro na cidade de destino. Valores padrão informados no cabeçalho têm prioridade sobre a pesquisa. |
| **Comparativo** | Faz os dois e mostra a diferença por categoria e por unidade. |

Em qualquer modo o usuário informa, por unidade: **Descrição, UF, Cidade, CEP, Qtde de itens, Qtde de técnicos e
Produtividade** (pré-preenchida com o padrão, editável) e o **meio de transporte** (Automático, Avião, Avião + carro alugado, Carro alugado ou Ônibus — também aplicável a todas pelo cabeçalho). O CEP preenche UF/cidade automaticamente (ViaCEP) e a
classificação Capital/Interior é automática (pode ser forçada).

Cabeçalho: **Produtividade padrão, Vr. refeição padrão, Prazo (em dias úteis ou data), Início, Execução
(paralela ou sequencial)**. Se o prazo for incompatível com técnicos × produtividade, o sistema **avisa** (atraso ou
equipe superdimensionada, com sugestão de nº de técnicos) **mas deixa calcular**.

## Inventário de estoque

Rotina própria (menu **Inventário**): cliente (nome, CNPJ, contato), estoque (SKUs, itens, locais, galpões), tipo de
item e de local, produtividade × dias × inventariantes ligados, custo por hora ou por dia e **valor a repassar ao
cliente**, com relatório em PDF e Excel. Detalhes em [docs/INVENTARIO-ESTOQUE.md](docs/INVENTARIO-ESTOQUE.md).

## Stack

- **Backend:** ASP.NET Core 8 (C#), EF Core + SQLite, ClosedXML (importação da planilha), SDK Anthropic (pesquisa online)
- **Frontend:** Angular 22 (standalone) + Angular Material
- **App móvel (futuro):** Flutter, consumindo a mesma API REST `/api/v1` — ver [docs/FLUTTER.md](docs/FLUTTER.md)

```
backend/
  src/CalculoDespesas.Domain          regras de cálculo puras (sem dependências) + contratos da API
  src/CalculoDespesas.Infrastructure  banco, importação da planilha, pesquisa de preços, CEP/IBGE
  src/CalculoDespesas.Api             controllers REST, Swagger, serve o Angular compilado
  tests/CalculoDespesas.Tests         testes (reproduzem os exemplos da planilha)
frontend/                             Angular
docs/                                 regras de cálculo e guia de integração Flutter
```

## Rodando localmente

Pré-requisitos: .NET SDK 8, Node 22+.

```bash
# API (http://localhost:5280, Swagger em /swagger)
cd backend/src/CalculoDespesas.Api
dotnet run
```

```bash
# Frontend em modo desenvolvimento (http://localhost:4200, proxy para a API)
cd frontend
npm install
npm start
```

Na primeira execução o banco SQLite (`backend/src/CalculoDespesas.Api/data/`) é criado com os parâmetros da
planilha *1S2026_v4*. Para atualizar: **Parâmetros → Importar planilha** (mostra as diferenças antes de aplicar).

### Pesquisa online (modo otimizado)

A pesquisa usa o Claude com a ferramenta de busca na web (fontes como Decolar, Kayak, Google Flights, Trivago,
Booking, Localiza/Movida e pesquisas de preço médio de refeição). Para ativar, cole a chave da API em
**Parâmetros → Pesquisa online** — ela é validada com a Anthropic antes de salvar, fica no banco local do servidor e
nunca é exibida de novo (só os 4 últimos caracteres). Alternativas: variável `ANTHROPIC_API_KEY` ou
`Anthropic:ApiKey` em `appsettings`/user-secrets (a chave da tela tem prioridade). Sem a chave o modo otimizado funciona com os valores padrão
do cabeçalho e, no que faltar, os valores da planilha — e avisa na tela. Os preços pesquisados ficam no **banco de
pesquisas por 20 dias** (qualquer mês; o mais antigo é apagado sozinho) e uma cidade sem pesquisa usa hotel/refeição/carro
de uma vizinha pesquisada a até 40 km (opção "Ignorar o banco de pesquisas" no cabeçalho). Outras fontes (ex.: SerpApi/Google Flights, Amadeus)
podem ser plugadas implementando `IProvedorPesquisaPrecos`.

## Logística

- **Sem hospedagem perto das bases**: locais a até 60 km (estrada) de São Paulo/RJ (Parâmetros → bases e raio).
- **Polos**: locais com hospedagem a até 40 km uns dos outros (Parâmetros → raio de proximidade) ficam na hospedagem do
  maior (sede) e são feitos em bate-volta: itens somados na produtividade da sede, equipe da sede (aumenta só se passar
  dos dias do local mais demorado), custo de bate-volta na sede e satélites com custo zero e sem pesquisa de preços.
- **Rota**: ordem de visita base → locais → base (vizinho mais próximo + 2-opt); na execução sequencial de carro o
  deslocamento segue os trechos da rota. Distâncias de polos/rota: linha reta × 1,25 (`Domain/Logistica.cs`).
- **Valores por unidade**: dias de viagem, hotel, alimentação, carro, locomoção e ônibus informados só para um local.

## Exportação

Todo resultado (novo ou do histórico) tem os botões **PDF (paisagem)** e **Excel**:

- **PDF** (A4 paisagem, gerado no navegador): cabeçalho, prazo e alertas, comparativo, tabelas dos cenários e as
  fontes/observações dos preços pesquisados e a **memória de cálculo** de cada unidade.
- **Excel** (gerado no servidor — `POST /api/v1/estimativas/exportar/excel` ou `GET /api/v1/estimativas/{id}/excel`):
  abas Resumo, Preço de venda, Padrão, Otimizado, Equipe, Logística, Cotações, Memória de cálculo e Fontes, com valores em R$,
  fórmulas de total e configuração de impressão em paisagem.

## Testes

```bash
cd backend
dotnet test
```

## Pacote Windows (sem instalar .NET)

```bat
dotnet publish backend\src\CalculoDespesas.Api\CalculoDespesas.Api.csproj -c Release -r win-x64 --self-contained true -o publicado
rmdir /s /q publicado\wwwroot
xcopy /e /i frontend\dist\frontend\browser publicado\wwwroot
```

Apague a `wwwroot` antes de copiar a SPA (a publicação pode trazer uma antiga). Com as pastas `publicado`, `dados` e
`servidor` lado a lado, `servidor\iniciar-servidor.cmd` sobe na porta 5280. Guias em PDF: Usuário e Gestor/Desenvolvedor.

## Deploy (Docker / Railway)

`Dockerfile` multi-stage único (Angular + .NET). Variáveis: `PORT` (padrão 8080), `DATA_DIR` (padrão `/data` —
monte um volume), `ANTHROPIC_API_KEY`. Healthcheck em `/health`.

Regras detalhadas: [docs/REGRAS-DE-CALCULO.md](docs/REGRAS-DE-CALCULO.md).
