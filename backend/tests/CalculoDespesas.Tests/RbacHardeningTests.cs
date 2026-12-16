using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CalculoDespesas.Tests;

public class RbacHardeningTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_rbac_" + Guid.NewGuid().ToString("N"));

    public RbacHardeningTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    private WebApplicationFactory<Program> CriarFactory(string ambiente = "Development", string? jwtSecret = null)
    {
        var dbPath = Path.Combine(_tempDir, $"{ambiente}_{Guid.NewGuid():N}.db");
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(ambiente);
            builder.UseSetting("DATABASE_PROVIDER", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={dbPath}");
            if (!string.IsNullOrWhiteSpace(jwtSecret))
                builder.UseSetting("Auth:JwtSecret", jwtSecret);
        });
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string senha)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, senha });
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    private static async Task AssertStatusAsync(HttpClient client, HttpMethod method, string path, HttpStatusCode esperado, object? body = null)
    {
        using var req = new HttpRequestMessage(method, path);
        if (body is not null)
            req.Content = JsonContent.Create(body);

        using var resp = await client.SendAsync(req);
        Assert.True(
            resp.StatusCode == esperado,
            $"{method} {path}: esperado {(int)esperado} ({esperado}), recebido {(int)resp.StatusCode} ({resp.StatusCode})");
    }

    [Fact]
    public async Task Matriz_rbac_completa_admin_comercial_compras()
    {
        using var factory = CriarFactory("Development");
        using var client = factory.CreateClient();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();

            var comercial = new Usuario { Nome = "Vendedor Teste", Email = "comercial.rbac@afixcode.com.br", Perfil = PerfilUsuario.Comercial, Ativo = true };
            comercial.SenhaHash = auth.HashSenha(comercial, "Comercial@2026");

            var compras = new Usuario { Nome = "Comprador Teste", Email = "compras.rbac@afixcode.com.br", Perfil = PerfilUsuario.Compras, Ativo = true };
            compras.SenhaHash = auth.HashSenha(compras, "Compras@2026");

            db.Usuarios.AddRange(comercial, compras);
            await db.SaveChangesAsync();
        }

        var adminToken = await LoginAsync(client, "admin@afixcode.com.br", "Afix@2026!");
        var comercialToken = await LoginAsync(client, "comercial.rbac@afixcode.com.br", "Comercial@2026");
        var comprasToken = await LoginAsync(client, "compras.rbac@afixcode.com.br", "Compras@2026");

        // 1. Admin -> acesso total
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        foreach (var rota in new[]
        {
            "/api/v1/auth/usuarios",
            "/api/v1/parametros/gerais",
            "/api/v1/servicos/referencias",
            "/api/v1/inventario/estoque",
            "/api/v1/estimativas",
            "/api/v1/compras/projetos",
            "/api/v1/logistica/dashboard",
            "/api/v1/localidades/ufs",
            "/api/v1/ia/gemini",
            "/api/v1/crm/config",
            "/api/v1/crm/status",
        })
        {
            await AssertStatusAsync(client, HttpMethod.Get, rota, HttpStatusCode.OK);
        }

        // 2. Comercial -> Orçamento, Estoque, Histórico, Logística, Localidades, Status CRM (200); Admin/Compras bloqueados (403)
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comercialToken);
        foreach (var rota in new[]
        {
            "/api/v1/auth/me",
            "/api/v1/servicos/referencias",
            "/api/v1/parametros/gerais",
            "/api/v1/inventario/estoque",
            "/api/v1/estimativas",
            "/api/v1/logistica/dashboard",
            "/api/v1/localidades/ufs",
            "/api/v1/crm/status",
        })
        {
            await AssertStatusAsync(client, HttpMethod.Get, rota, HttpStatusCode.OK);
        }

        foreach (var rota in new[]
        {
            "/api/v1/auth/usuarios",
            "/api/v1/compras/projetos",
            "/api/v1/ia/gemini",
            "/api/v1/crm/config",
        })
        {
            await AssertStatusAsync(client, HttpMethod.Get, rota, HttpStatusCode.Forbidden);
        }
        await AssertStatusAsync(client, HttpMethod.Put, "/api/v1/parametros/gerais", HttpStatusCode.Forbidden, new { });

        // 3. Compras -> Compras, Logística, Localidades (200); Comercial/Admin bloqueados (403)
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comprasToken);
        foreach (var rota in new[]
        {
            "/api/v1/auth/me",
            "/api/v1/compras/projetos",
            "/api/v1/logistica/dashboard",
            "/api/v1/localidades/ufs",
        })
        {
            await AssertStatusAsync(client, HttpMethod.Get, rota, HttpStatusCode.OK);
        }

        foreach (var rota in new[]
        {
            "/api/v1/servicos/referencias",
            "/api/v1/parametros/gerais",
            "/api/v1/inventario/estoque",
            "/api/v1/estimativas",
            "/api/v1/auth/usuarios",
            "/api/v1/ia/gemini",
            "/api/v1/crm/config",
            "/api/v1/crm/status",
        })
        {
            await AssertStatusAsync(client, HttpMethod.Get, rota, HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Hardening_producao_headers_swagger_404_e_fallback_spa()
    {
        using var factory = CriarFactory("Production", "AfixVendas-Test-Production-JwtSecret-Minimum-32-Chars!");
        using var client = factory.CreateClient();

        // /health -> 200 com headers de segurança
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("nosniff", health.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("SAMEORIGIN", health.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", health.Headers.GetValues("Referrer-Policy").Single());

        // Swagger desativado em Produção -> 404
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/v1/swagger.json")).StatusCode);

        // Rota /api inexistente e chunk com extensão -> 404 (sem devolver index.html)
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/nao-existe")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/chunk-inexistente.js")).StatusCode);

        // Deep link SPA -> 200 text/html com Cache-Control no-cache
        var spa = await client.GetAsync("/compras");
        Assert.Equal(HttpStatusCode.OK, spa.StatusCode);
        Assert.Equal("text/html", spa.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-cache", spa.Headers.CacheControl?.ToString() ?? string.Empty);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
