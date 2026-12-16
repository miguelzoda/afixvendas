# Guia de Publicação no Windows Server / IIS — AfixVendas

## 1. Pré-requisitos no Servidor IIS
1. **.NET 10 Hosting Bundle** (`net10.0`) instalado no Windows Server.
2. **SQL Server** com banco dedicado `AFIX_VENDAS` criado.
3. Certificado **HTTPS** válido no domínio público (ex.: `https://vendas.afixcode.com.br`), obrigatório para o conector MCP OAuth 2.1 no Claude e ChatGPT.

---

## 2. Banco de Dados SQL Server
- **Instalação nova:** crie o banco `AFIX_VENDAS` e execute:
  - `docs/sql/001_initial_sqlserver.sql`
- **Upgrade incremental (bancos criados antes do módulo Logística & Operações):** execute o script idempotente:
  - `docs/sql/002_logistica_operacoes_sqlserver.sql`

*(Na primeira inicialização, a aplicação também executa o seed idempotente dos 54 parâmetros regionais, 17 cargos, 72 matrizes Setor × Porte, catálogos de placas e civil, parâmetros de viagem V2 e usuário Admin inicial.)*

---

## 3. Build Único (Frontend Angular + API .NET 10)
```powershell
Set-Location frontend
npm.cmd ci
npm.cmd run build
Set-Location ..

# Limpa o wwwroot antes de copiar o build novo para evitar chunks antigos acumulados
Remove-Item backend\src\CalculoDespesas.Api\wwwroot\* -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item frontend\dist\frontend\browser\* backend\src\CalculoDespesas.Api\wwwroot\ -Recurse -Force

dotnet publish backend\src\CalculoDespesas.Api\CalculoDespesas.Api.csproj -c Release -o C:\inetpub\wwwroot\afixvendas
```
*(O `.csproj` já exclui automaticamente `data/` e `appsettings.Development.json` da publicação `Release`.)*

---

## 4. IIS & Variáveis de Ambiente obrigatórias em Produção
No IIS, configure o Application Pool com **`.NET CLR Version = No Managed Code`** e garanta `ASPNETCORE_ENVIRONMENT=Production` (já definido no `web.config` gerado).

Configure as variáveis abaixo no Application Pool / `appsettings.Production.json` no servidor (nunca commitar segredos no Git):
- `ASPNETCORE_ENVIRONMENT=Production`
- `DATABASE_PROVIDER=SqlServer`
- `ConnectionStrings__Default=Server=SEU_SERVIDOR;Database=AFIX_VENDAS;User Id=...;Password=...;TrustServerCertificate=True;`
- `Auth__JwtSecret=<chave aleatória >= 32 caracteres>`
- `Auth__InitialAdminEmail=admin@afixcode.com.br`
- `Auth__InitialAdminPassword=<senha forte inicial>`
- `Cors__AllowedOrigins__0=https://vendas.afixcode.com.br`
- `Mcp__PublicBaseUrl=https://vendas.afixcode.com.br`
- *(Opcional — recurso futuro "Em breve" App Técnicos `afixotk001`, não necessário para o Go-Live)* `ConnectionStrings__AfixDespesasReadOnly=Server=SEU_SERVIDOR;Database=afixotk001;User Id=leitura_vendas;Password=...;ApplicationIntent=ReadOnly;TrustServerCertificate=True;`

---

## 5. Checklist Pós-Deploy, Virada AfixCRM & MCP
1. **Saúde e Hardening:**
   - `GET https://vendas.afixcode.com.br/health` → deve retornar `200 OK` (`status: "ok"`).
   - `GET https://vendas.afixcode.com.br/swagger` → deve retornar `404` (Swagger desativado em Produção).
2. **Acesso Inicial:** entrar com `Auth__InitialAdminEmail` / `Auth__InitialAdminPassword` e cadastrar os usuários reais em `/usuarios` (`Admin`, `Comercial`, `Compras`).
3. **Gemini (IA):** acessar `/ia` como Admin, informar a API Key do Google AI Studio e ajustar o teto mensal em US$.
4. **AfixCRM (Teste → Produção):**
   - Acessar `/parametros` → **Integrações** e testar primeiro com o token do **Banco de Testes** (`Ambiente = teste`).
   - Após validar criação/publicação de proposta no banco de testes, gerar o token de **Produção** no AfixCRM, atualizar a chave em `/parametros` e mudar o seletor para **`producao`**.
5. **Claude & ChatGPT (`/mcp`):**
   - Adicionar um conector customizado apontando para `https://vendas.afixcode.com.br/mcp`.
   - O cliente descobrirá automaticamente `/.well-known/oauth-protected-resource`, `/.well-known/oauth-authorization-server` e `/oauth/register` (DCR + PKCE S256).
   - Fazer login com e-mail e senha do AfixVendas na tela `/oauth/authorize` para liberar as ferramentas correspondentes ao perfil (`Admin`, `Comercial` ou `Compras`).
