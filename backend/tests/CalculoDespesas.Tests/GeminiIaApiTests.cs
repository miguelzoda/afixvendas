using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CalculoDespesas.Domain.Ia;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Ia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CalculoDespesas.Tests;

public class GeminiIaApiTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_gem_api_" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    public GeminiIaApiTests()
    {
        Directory.CreateDirectory(_tempDir);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("DATABASE_PROVIDER", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempDir, "gem_api.db")}");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IGeminiClient>();
                services.AddSingleton<IGeminiClient>(new StubGeminiClient());
            });
        });
    }

    private sealed class StubGeminiClient : IGeminiClient
    {
        public Task<GeminiPromptResponse> GerarConteudoAsync(string apiKey, GeminiPromptRequest req, CancellationToken ct)
        {
            if (req.UserPrompt.Contains("Responda apenas: OK", StringComparison.Ordinal))
                return Task.FromResult(new GeminiPromptResponse("OK", 10, 2, 0, []));

            if (req.UsarGoogleSearch)
            {
                return Task.FromResult(new GeminiPromptResponse(
                    """{"hospedagemDiariaDuplo": 310.00, "passagemAerea": 1200.00, "locacaoCarroDiaria": 175.00}""",
                    150,
                    60,
                    2,
                    [new FonteWebIaDto("Fonte Viagem", "https://example.com/viagem")]));
            }

            return Task.FromResult(new GeminiPromptResponse(
                """{"tituloSugerido":"Escopo Stub","qtdInventario":1800,"unidades":[{"nome":"Joinville","cidade":"Joinville","uf":"SC","qtdeItens":1800}]}""",
                180,
                70,
                0,
                []));
        }
    }

    private async Task<string> LoginComoAsync(HttpClient client, string email, string senha)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, senha });
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task Rbac_admin_configura_gemini_e_comercial_usa_botoes_cirurgicos()
    {
        using var client = _factory.CreateClient();
        var adminToken = await LoginComoAsync(client, "admin@afixcode.com.br", "Afix@2026!");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var u = new Usuario { Nome = "Vendedor IA", Email = "comercial_ia@afixcode.com.br", Perfil = PerfilUsuario.Comercial, Ativo = true };
            u.SenhaHash = auth.HashSenha(u, "Vendas@2026");
            db.Usuarios.Add(u);
            await db.SaveChangesAsync();
        }
        var comercialToken = await LoginComoAsync(client, "comercial_ia@afixcode.com.br", "Vendas@2026");

        // 1. Comercial não pode acessar painel/config Admin (403)
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comercialToken);
        var getNegado = await client.GetAsync("/api/v1/ia/gemini");
        Assert.Equal(HttpStatusCode.Forbidden, getNegado.StatusCode);
        var putNegado = await client.PutAsJsonAsync("/api/v1/ia/gemini/config", new ConfigurarGeminiRequest("AIzaSyChaveTesteSegura123456", "gemini-2.5-flash", 25m));
        Assert.Equal(HttpStatusCode.Forbidden, putNegado.StatusCode);

        // 2. Admin configura chave, modelo e teto, e testa conexão (sem expor chave inteira)
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var putOk = await client.PutAsJsonAsync("/api/v1/ia/gemini/config", new ConfigurarGeminiRequest("AIzaSyChaveTesteSegura123456", "gemini-2.5-flash", 25m));
        Assert.Equal(HttpStatusCode.OK, putOk.StatusCode);
        var status = await putOk.Content.ReadFromJsonAsync<StatusGeminiDto>();
        Assert.NotNull(status);
        Assert.True(status!.Configurada);
        Assert.Equal("3456", status.Final);
        Assert.Equal(25m, status.TetoMensalUsd);

        var testeResp = await client.PostAsync("/api/v1/ia/gemini/testar", null);
        Assert.Equal(HttpStatusCode.OK, testeResp.StatusCode);
        var teste = await testeResp.Content.ReadFromJsonAsync<ResultadoTesteGeminiDto>();
        Assert.True(teste!.Ok);

        // 3. Comercial usa os dois botões operacionais (200 OK)
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comercialToken);
        var cotarResp = await client.PostAsJsonAsync("/api/v1/ia/cotar-viagem", new CotarViagemIaRequest([new("Joinville", "SC")]));
        Assert.Equal(HttpStatusCode.OK, cotarResp.StatusCode);
        var cotar = await cotarResp.Content.ReadFromJsonAsync<CotarViagemIaResponse>();
        Assert.NotNull(cotar);
        Assert.Single(cotar!.Cidades);
        Assert.Equal(310m, cotar.Cidades[0].HospedagemDiariaDuplo);
        Assert.Single(cotar.Cidades[0].Fontes);

        var extrairResp = await client.PostAsJsonAsync("/api/v1/ia/extrair-escopo", new ExtrairEscopoIaRequest("Inventário em Joinville/SC com 1800 bens."));
        Assert.Equal(HttpStatusCode.OK, extrairResp.StatusCode);
        var extrair = await extrairResp.Content.ReadFromJsonAsync<EscopoExtraidoIaResponse>();
        Assert.NotNull(extrair);
        Assert.Equal("Escopo Stub", extrair!.TituloSugerido);
        Assert.True(extrair.Unidades[0].CidadeValidadaIbge);
        Assert.Equal("JOI", extrair.Unidades[0].AeroportoIata);
    }

    public void Dispose()
    {
        _factory.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
