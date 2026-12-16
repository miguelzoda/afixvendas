using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CalculoDespesas.Domain.Mcp;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CalculoDespesas.Tests;

public class McpServerApiTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_mcp_api_" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    public McpServerApiTests()
    {
        Directory.CreateDirectory(_tempDir);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("DATABASE_PROVIDER", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempDir, "mcp.db")}");
            builder.UseSetting("Mcp:PublicBaseUrl", "https://vendas.afixcode.com.br");
        });
    }

    [Fact]
    public async Task Fluxo_completo_oauth21_pkce_dcr_e_mcp_com_rbac()
    {
        using var noRedirectClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var comprasUser = new Usuario { Nome = "Comprador MCP", Email = "compras_mcp@afixcode.com.br", Perfil = PerfilUsuario.Compras, Ativo = true };
            comprasUser.SenhaHash = auth.HashSenha(comprasUser, "Compras@2026");
            db.Usuarios.Add(comprasUser);
            await db.SaveChangesAsync();
        }

        // 1. /mcp sem token -> 401 com WWW-Authenticate resource_metadata
        var unauth = await noRedirectClient.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "initialize" });
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);
        var wwwAuth = string.Join(" ", unauth.Headers.WwwAuthenticate.Select(h => h.ToString()));
        Assert.Contains("resource_metadata=\"https://vendas.afixcode.com.br/.well-known/oauth-protected-resource\"", wwwAuth);

        // 2. Descoberta RFC 9728 e RFC 8414
        var prm = await noRedirectClient.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource");
        Assert.Equal("https://vendas.afixcode.com.br/mcp", prm.GetProperty("resource").GetString());

        var asm = await noRedirectClient.GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server");
        Assert.Equal("S256", asm.GetProperty("code_challenge_methods_supported")[0].GetString());
        Assert.Equal("https://vendas.afixcode.com.br/oauth/register", asm.GetProperty("registration_endpoint").GetString());

        // 3. Dynamic Client Registration (RFC 7591)
        var redirectUri = "https://claude.ai/api/mcp/auth_callback";
        var dcrResp = await noRedirectClient.PostAsJsonAsync("/oauth/register", new
        {
            client_name = "Claude Desktop Teste",
            redirect_uris = new[] { redirectUri },
            token_endpoint_auth_method = "none",
        });
        Assert.Equal(HttpStatusCode.Created, dcrResp.StatusCode);
        var dcr = await dcrResp.Content.ReadFromJsonAsync<JsonElement>();
        var clientId = dcr.GetProperty("client_id").GetString()!;
        Assert.StartsWith("mcp_", clientId);

        // 4. Autorização PKCE S256 (Admin)
        var verifier = PkceOAuthHelper.GerarTokenSeguro(36);
        var challenge = PkceOAuthHelper.CalcularCodeChallengeS256(verifier);

        var authGet = await noRedirectClient.GetAsync(
            $"/oauth/authorize?client_id={Uri.EscapeDataString(clientId)}&redirect_uri={Uri.EscapeDataString(redirectUri)}&response_type=code&code_challenge={Uri.EscapeDataString(challenge)}&code_challenge_method=S256&state=xyz123");
        Assert.Equal(HttpStatusCode.OK, authGet.StatusCode);

        var authPost = await noRedirectClient.PostAsync("/oauth/authorize", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["code_challenge"] = challenge,
            ["state"] = "xyz123",
            ["scope"] = "mcp:tools",
            ["email"] = "admin@afixcode.com.br",
            ["senha"] = "Afix@2026!",
        }));
        Assert.Equal(HttpStatusCode.Redirect, authPost.StatusCode);
        var loc = authPost.Headers.Location!;
        var qs = System.Web.HttpUtility.ParseQueryString(loc.Query);
        var code = qs["code"]!;
        Assert.Equal("xyz123", qs["state"]);
        Assert.False(string.IsNullOrWhiteSpace(code));

        // 5. Troca de token rejeita code_verifier errado e aceita o correto
        var badToken = await noRedirectClient.PostAsync("/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = clientId,
            ["code_verifier"] = verifier + "adulterado",
        }));
        Assert.Equal(HttpStatusCode.BadRequest, badToken.StatusCode);

        var okToken = await noRedirectClient.PostAsync("/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = clientId,
            ["code_verifier"] = verifier,
        }));
        Assert.Equal(HttpStatusCode.OK, okToken.StatusCode);
        var tokJson = await okToken.Content.ReadFromJsonAsync<JsonElement>();
        var accessToken = tokJson.GetProperty("access_token").GetString()!;
        var refreshToken = tokJson.GetProperty("refresh_token").GetString()!;

        // Replay do authorization_code é rejeitado
        var replayCode = await noRedirectClient.PostAsync("/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = clientId,
            ["code_verifier"] = verifier,
        }));
        Assert.Equal(HttpStatusCode.BadRequest, replayCode.StatusCode);

        // 6. Refresh token rotation
        var refResp = await noRedirectClient.PostAsync("/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = clientId,
        }));
        Assert.Equal(HttpStatusCode.OK, refResp.StatusCode);
        var refJson = await refResp.Content.ReadFromJsonAsync<JsonElement>();
        var novoAccess = refJson.GetProperty("access_token").GetString()!;

        var replayRefresh = await noRedirectClient.PostAsync("/oauth/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = clientId,
        }));
        Assert.Equal(HttpStatusCode.BadRequest, replayRefresh.StatusCode);

        // 7. MCP JSON-RPC 2.0 (Admin)
        noRedirectClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", novoAccess);
        var initResp = await noRedirectClient.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "initialize" });
        Assert.Equal(HttpStatusCode.OK, initResp.StatusCode);
        var initJson = await initResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("afixvendas-mcp", initJson.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString());

        var listAdmin = await noRedirectClient.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 2, method = "tools/list" });
        var listAdminJson = await listAdmin.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(9, listAdminJson.GetProperty("result").GetProperty("tools").GetArrayLength());

        var callIbge = await noRedirectClient.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 3,
            method = "tools/call",
            @params = new { name = "buscar_municipio_ibge", arguments = new { termo = "Campinas", uf = "SP" } },
        });
        var ibgeJson = await callIbge.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(ibgeJson.GetProperty("result").GetProperty("isError").GetBoolean());
        Assert.Contains("VCP", ibgeJson.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString());

        var callServ = await noRedirectClient.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 4,
            method = "tools/call",
            @params = new { name = "simular_servicos_ativo_imobilizado", arguments = new { qtdInventario = 5000 } },
        });
        var servJson = await callServ.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(servJson.GetProperty("result").GetProperty("isError").GetBoolean());
        Assert.Contains("totalProposta", servJson.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString());

        // 8. RBAC: perfil Compras vê apenas 4 tools e recebe isError=true se tentar simular_servicos
        var loginCompras = await noRedirectClient.PostAsJsonAsync("/api/v1/auth/login", new { email = "compras_mcp@afixcode.com.br", senha = "Compras@2026" });
        var comprasTok = (await loginCompras.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        noRedirectClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comprasTok);

        var listCompras = await noRedirectClient.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 5, method = "tools/list" });
        var listComprasJson = await listCompras.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4, listComprasJson.GetProperty("result").GetProperty("tools").GetArrayLength());

        var negadoCompras = await noRedirectClient.PostAsJsonAsync("/mcp", new
        {
            jsonrpc = "2.0",
            id = 6,
            method = "tools/call",
            @params = new { name = "simular_servicos_ativo_imobilizado", arguments = new { qtdInventario = 5000 } },
        });
        var negadoJson = await negadoCompras.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(negadoJson.GetProperty("result").GetProperty("isError").GetBoolean());
    }

    public void Dispose()
    {
        _factory.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
