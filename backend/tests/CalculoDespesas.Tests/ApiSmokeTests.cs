using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CalculoDespesas.Tests;

public class ApiSmokeTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_smoke_" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    public ApiSmokeTests()
    {
        Directory.CreateDirectory(_tempDir);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("DATABASE_PROVIDER", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempDir, "smoke.db")}");
        });
    }

    [Fact]
    public async Task Health_401_sem_token_login_jwt_e_endpoints_protegidos()
    {
        using var client = _factory.CreateClient();

        // 1. /health aberto
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var healthJson = await health.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", healthJson.GetProperty("status").GetString());

        // 2. Rota protegida sem token -> 401
        var unauth = await client.GetAsync("/api/v1/parametros/gerais");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        // 3. Login com admin inicial -> 200 + JWT
        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "admin@afixcode.com.br",
            senha = "Afix@2026!",
        });
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var loginJson = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
        var token = loginJson.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.Equal("Admin", loginJson.GetProperty("usuario").GetProperty("perfil").GetString());

        // 4. Com Bearer -> 200
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var geraisResp = await client.GetAsync("/api/v1/parametros/gerais");
        Assert.Equal(HttpStatusCode.OK, geraisResp.StatusCode);

        var usuariosResp = await client.GetAsync("/api/v1/auth/usuarios");
        Assert.Equal(HttpStatusCode.OK, usuariosResp.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
