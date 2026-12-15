# AfixVendas — Especificação Técnica e Arquitetural

> **Base:** Evolução estruturada sobre o AfixCPMS (substituindo o AfixPrice Elevation v2)  
> **Stack:** `.NET 10 LTS` (`net10.0`) + EF Core (SQL Server `AFIX_VENDAS` em produção / SQLite em dev) + Angular 22 + Angular Material  
> **Hospedagem:** Windows Server / IIS (deploy único: API ASP.NET Core + SPA Angular em `wwwroot/`)

---

## 1. Visão Geral e Módulos

### 1.1 Estoque (SKU)
- **100% preservado do AfixCPMS** (`CalculoDespesas.Domain/Inventario/InventarioEstoque.cs` + `InventarioController` + `/inventario`), sem alterações nas regras de negócio.

### 1.2 Ativo Imobilizado — Serviços
- **Motor único:** `SERVIÇOS (POR HORA)` com correção dos 3 bugs da planilha oficial:
  1. **Rateio exato:** `Custo_Etapa / Custo_Operacional` (fecha 100,00% do PV sem vazamento).
  2. **Porte do projeto:** `MAX(Qtd_Inv, Qtd_Ctb, Qtd_Aval)` em vez de olhar apenas `B12`.
  3. **Trava de denominador:** validação rígida `V1 < 90%` antes do cálculo.
- **Automação CNPJ:** BrasilAPI (`cnae_fiscal`) → mapeamento para um dos **8 Setores Afixcode** → carrega produtividade diária e horas de saneamento da faixa de porte.
- **Montagem automática de equipe:** governança base `26h` + distribuição automática editável por cargo (Campo, Contábil/Saneamento, Avaliação com visita técnica opcional do Engenheiro).
- **Blocos opcionais na proposta:** Placas/Etiquetas (GRF/AfixGraf/RFID), Avaliação Civil (Sérgio) e Item Adicional (`Outros/Software`).
- **Saída `Itens P&S`:** sempre por `Item` (com arredondamento contábil exato `Total = Qtd × Valor unit.`), acompanhada do **Raio-X Gerencial (Glauco)** com semáforo dos pisos mínimos (`INV R$ 3,25`, `CTB R$ 0,95`, `INV+CTB R$ 4,20`, `AVAL R$ 3,20`), snapshots imutáveis e revisões (`Rev. 1 → Rev. 2`).

### 1.3 Ativo Imobilizado — Viagem
- **Parâmetros padrão:** `5` passageiros/carro, sem Airbnb, base única `São Paulo/SP` com raio `120 km` sem hospedagem/FDS (`R$ 45` almoço bate-volta vs `R$ 100` pernoite).
- **FDS e Modal:** correção do bug de `ST_FDS` + comparativo automático `Ficar × Voltar no FDS`; modal automático (`≤ 120 km` bate-volta, `120–400 km` carro, `> 400 km` aéreo) com override em 1 clique por unidade.
- **Custos de deslocamento:** taxa única por km (combustível + pedágio); locomoção diária `R$ 30/dia` somente quando não há carro alugado; otimizador com mão de obra real da Parte 2.
- **Faturamento da viagem:**
  - *Reembolso direto / Nota de Débito:* `0%` imposto e `0%` margem.
  - *Despesas inclusas:* somente gross-up do imposto da empresa selecionada (`17,60%` PATRIMÔNIO ou `13,84%` SOL. ADM.).
- **Documento para o cliente:** **Relatório Executivo de Despesas de Viagem** (PDF / Excel).

### 1.4 IA, IBGE, Mapa & Logística
- **Base offline embutida:** 5.570 municípios IBGE (`cod_ibge`, lat/lon, capital) + ~130 aeroportos comerciais (zero dependência do Nominatim público).
- **Rotas & Mapa:** Haversine × 1,25 para polos (`40 km`), OSRM com cache permanente no SQL Server para rotas finais e mapa **Leaflet + OSM** somente visual.
- **IA (Gemini API — 2 botões cirúrgicos, sem chat no Angular e sem Playwright):**
  1. `Atualizar preços online (IA)`: Google Search Grounding + cache compartilhado 20 dias + trava de sanidade + teto mensal.
  2. `Preencher por texto ou planilha (IA)`: extrai CNPJ, serviços e unidades em JSON validado contra a base IBGE antes de aplicar.

### 1.5 Central de Compras & Integrações
- **Modelo por Caixinhas de Budget:** `Aéreo`, `Hospedagem`, `Veículo`, `Alimentação`, `Placas/Insumos`, `Outros`.
- **Operação:** barra de lançamento rápido, histórico por projeto/fornecedor e alerta de estouro com justificativa.
- **App Mobile dos Técnicos (`AFIX Despesas`):** futura leitura `SELECT` somente-leitura via Dapper nas tabelas `TBLDES001`, `TBLDES010` (`CDDESPESA = 6` KM) e `TBLDES007` do SQL Server `afixotk001`.
- **AfixCRM API:** integração via `https://sistemas.afixcode.com.br/afixcrm-api` (`X-Api-Key` + `X-Ambiente: teste` em homologação; endpoints `/api/crm/deals`, `/api/crm/deals/{dealId}/proposals`, `/api/crm/proposal-catalog`, respeitando limite de 120 leituras / 30 escritas/min).

### 1.6 Servidor MCP (`/mcp`) via OAuth 2.1
- Endpoint `/mcp` no backend `.NET 10` com OAuth 2.1 + PKCE + Dynamic Client Registration para uso direto no Claude e ChatGPT (HTTPS público no IIS).

---

## 2. Segurança, Perfis e Auditoria

- **Autenticação:** JWT (`HMAC-SHA256`) + `PasswordHasher<Usuario>` (PBKDF2).
- **Perfis (RBAC):**
  - `Admin` (Glauco / Miguel): acesso total, parâmetros, usuários, auditoria e aprovações.
  - `Comercial` (Vendedores): Ativo Imobilizado, Estoque e Histórico/Orçamentos.
  - `Compras`: acesso restrito à Central de Compras.
- **Hardening IIS:** CORS restrito por configuração, Swagger restrito a `Development`, segredos fora do Git (`.env` / `appsettings.Production.json` / variáveis de ambiente).

---

## 3. UX/UI (Apple HIG + Afixdata Design System)

- **Navegação:** Barra lateral esquerda fixa (`#002449` Navy), colapsável, filtrada por perfil, alvos `>= 44×44 px`.
- **Regra 60-30-10:** 60% fundo `#f5f7fa` (`--surface-app`), 30% cards `#ffffff` (`--surface-card`, cantos arredondados `16px`), 10% destaque semântico (`#17d3ff` cyan sobre navy, `#002449` CTA primário, verde/âmbar/vermelho semânticos).
- **Tipografia:** `Bricolage Grotesque` (títulos), `IBM Plex Sans` (UI/corpo), `JetBrains Mono` (`tabular-nums` para valores `R$`).

---

## 4. Roadmap de Entregas

- **Fase 0 — Fundação:** Upgrade `.NET 10`, suporte dual SQL Server (`AFIX_VENDAS` + script/migrations) e SQLite (dev), JWT + RBAC (3 perfis), Auditoria, Hardening IIS, Afixdata Design System + Sidebar HIG, 91 testes CPMS + novos testes passando.
- **Fase 1 — Serviços (Ativo Imobilizado):** Motor `SERVIÇOS (POR HORA)`, CNPJ→CNAE→Setores, equipe automática, Placas/Civil/Item Adicional, `Itens P&S`, snapshots/revisões e Admin de parâmetros.
- **Fase 2 — Viagem + IBGE + Mapa + Relatório Cliente:** 5.570 cidades + aeroportos, Viagem revisada, OSRM cacheado, Leaflet, Otimizador MO real e Relatório Executivo de Viagem (PDF/Excel).
- **Fase 3 — IA (Gemini):** Botões `Atualizar preços online` e `Preencher por texto/planilha`.
- **Fase 4 — Central de Compras + AfixCRM + AFIX Despesas:** Caixinhas de budget, leitura `TBLDES*` e cliente AfixCRM API.
- **Fase 5 — MCP Server (`/mcp` + OAuth 2.1):** Conector oficial para Claude e ChatGPT.
