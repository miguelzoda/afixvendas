# Guia de Publicação no Windows Server / IIS — AfixVendas

## 1. Pré-requisitos no Servidor IIS
1. **.NET 10 Hosting Bundle** (`net10.0`) instalado no Windows Server.
2. **SQL Server** com banco dedicado `AFIX_VENDAS` criado.
3. Certificado **HTTPS** válido no domínio público (ex.: `https://vendas.afixcode.com.br`), obrigatório para o conector MCP OAuth 2.1 no Claude e ChatGPT.

---

## 2. Banco de Dados SQL Server
Execute o script DDL versionado em:
- `docs/sql/001_initial_sqlserver.sql`

*(Na primeira inicialização, a aplicação também executa o seed idempotente dos 54 parâmetros regionais, 17 cargos, 72 matrizes Setor × Porte, catálogos de placas e civil, parâmetros de viagem V2 e usuário Admin inicial.)*

---

## 3. Build Único (Frontend Angular + API .NET 10)
```powershell
Set-Location frontend
npm.cmd ci
npm.cmd run build
# Copia os arquivos estáticos de frontend/dist/frontend/browser para backend/src/CalculoDespesas.Api/wwwroot
Set-Location ..
dotnet publish backend\src\CalculoDespesas.Api\CalculoDespesas.Api.csproj -c Release -o C:\inetpub\wwwroot\afixvendas
```

---

## 4. Variáveis de Ambiente obrigatórias em Produção
Configure no Application Pool / `appsettings.Production.json` (nunca commitar segredos no Git):
- `ASPNETCORE_ENVIRONMENT=Production`
- `DATABASE_PROVIDER=SqlServer`
- `ConnectionStrings__Default=Server=SEU_SERVIDOR;Database=AFIX_VENDAS;User Id=...;Password=...;TrustServerCertificate=True;`
- `Auth__JwtSecret=<chave aleatória >= 32 caracteres>`
- `Auth__InitialAdminEmail=admin@afixcode.com.br`
- `Auth__InitialAdminPassword=<senha forte inicial>`
- `Cors__AllowedOrigins__0=https://vendas.afixcode.com.br`
- `Mcp__PublicBaseUrl=https://vendas.afixcode.com.br`
- *(Opcional Fase 4 — App Técnicos somente leitura)* `ConnectionStrings__AfixDespesasReadOnly=Server=SEU_SERVIDOR;Database=afixotk001;User Id=leitura_vendas;Password=...;ApplicationIntent=ReadOnly;TrustServerCertificate=True;`

---

## 5. Integrações Pós-Deploy (via Tela `/ia` e `/parametros`)
1. **Gemini (IA):** acesse `/ia` como Admin, informe a API Key do Google AI Studio e ajuste o teto mensal em US$.
2. **AfixCRM:** acesse `/parametros` → **Integrações**, cadastre o token do **Banco de Testes** primeiro (`X-Ambiente: teste`). Quando validado, troque para o token de **Produção** e altere o seletor para `Produção`.
3. **Claude & ChatGPT (`/mcp`):**
   - Adicione um conector customizado apontando para `https://vendas.afixcode.com.br/mcp`.
   - O cliente descobrirá automaticamente `/.well-known/oauth-protected-resource`, `/.well-known/oauth-authorization-server` e `/oauth/register` (DCR + PKCE S256).
   - Faça login com seu e-mail e senha do AfixVendas na tela `/oauth/authorize` para liberar as ferramentas correspondentes ao seu perfil (`Admin`, `Comercial` ou `Compras`).
