using System.Net;
using System.Text;
using System.Text.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Ia;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Ia;
using CalculoDespesas.Infrastructure.Localidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace CalculoDespesas.Tests;

public class GeminiIaTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_gem_unit_" + Guid.NewGuid().ToString("N"));

    public GeminiIaTests() => Directory.CreateDirectory(_tempDir);

    private AppDbContext CriarDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_tempDir, "unit.db")}")
            .Options;
        var db = new AppDbContext(opts);
        db.GarantirSeedAsync().GetAwaiter().GetResult();
        return db;
    }

    private sealed class FakeGeminiClient(Func<GeminiPromptRequest, GeminiPromptResponse> handler) : IGeminiClient
    {
        public int Chamadas { get; private set; }

        public Task<GeminiPromptResponse> GerarConteudoAsync(string apiKey, GeminiPromptRequest req, CancellationToken ct)
        {
            Chamadas++;
            return Task.FromResult(handler(req));
        }
    }

    [Fact]
    public void Sanidade_rejeita_outliers_e_mantem_valores_coerentes()
    {
        var refSc = new ParametroRegional
        {
            Codigo = "SC - Interior",
            Uf = "SC",
            HospedagemDiariaDuplo = 300m,
            PassagemAerea = 1500m,
            LocacaoCarroDiaria = 180m,
        };

        var absurdo = SanidadePrecosViagem.Validar(15m, 9999m, -50m, refSc);
        Assert.Null(absurdo.HotelValido);
        Assert.Null(absurdo.AereoValido);
        Assert.Null(absurdo.CarroValido);
        Assert.Equal(3, absurdo.Alertas.Count);

        var coerente = SanidadePrecosViagem.Validar(340m, 1650m, 195m, refSc);
        Assert.Equal(340m, coerente.HotelValido);
        Assert.Equal(1650m, coerente.AereoValido);
        Assert.Equal(195m, coerente.CarroValido);
        Assert.Empty(coerente.Alertas);
    }

    [Fact]
    public async Task Cache_20_dias_e_vizinho_40km_evitam_novas_chamadas_gemini()
    {
        using var db = CriarDb();
        var cfg = new GeminiConfigService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = "AIzaSyTesteUnitario1234567890" })
            .Build());

        var fake = new FakeGeminiClient(_ => new GeminiPromptResponse(
            """{"hospedagemDiariaDuplo": 320.00, "passagemAerea": 1450.00, "locacaoCarroDiaria": 185.00}""",
            100,
            50,
            2,
            [new FonteWebIaDto("Booking Blumenau", "https://example.com/hotel")]));

        var svc = new GeminiIaService(db, cfg, fake, new CnpjService(new HttpClient()), NullLogger<GeminiIaService>.Instance);

        // 1. Blumenau/SC -> chama Gemini (1)
        var r1 = await svc.CotarViagemOnlineAsync(new CotarViagemIaRequest([new("Blumenau", "SC")]), CancellationToken.None);
        Assert.Equal(1, fake.Chamadas);
        Assert.Equal("Gemini", r1.Cidades[0].OrigemDados);
        Assert.Equal(320m, r1.Cidades[0].HospedagemDiariaDuplo);

        // 2. Blumenau/SC novamente -> Cache20d (ainda 1 chamada)
        var r2 = await svc.CotarViagemOnlineAsync(new CotarViagemIaRequest([new("Blumenau", "SC")]), CancellationToken.None);
        Assert.Equal(1, fake.Chamadas);
        Assert.Equal("Cache20d", r2.Cidades[0].OrigemDados);

        // 3. Gaspar/SC (~15 km de Blumenau) -> Vizinho40km (ainda 1 chamada!)
        var r3 = await svc.CotarViagemOnlineAsync(new CotarViagemIaRequest([new("Gaspar", "SC")]), CancellationToken.None);
        Assert.Equal(1, fake.Chamadas);
        Assert.Equal("Vizinho40km", r3.Cidades[0].OrigemDados);
        Assert.Contains("Blumenau/SC", r3.Cidades[0].CidadeVizinhaOrigem);
    }

    [Fact]
    public async Task Teto_mensal_bloqueia_novas_chamadas_quando_atingido()
    {
        using var db = CriarDb();
        var cfg = new GeminiConfigService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Gemini:ApiKey"] = "AIzaSyTesteUnitario1234567890",
                ["Gemini:TetoMensalUsd"] = "5.00",
            })
            .Build());

        db.UsosIa.Add(new UsoIa
        {
            Data = DateTime.UtcNow,
            Tipo = "CotacaoViagem",
            Descricao = "Gasto anterior",
            Modelo = "gemini-2.5-flash",
            CustoUsd = 5.20m,
            Sucesso = true,
        });
        await db.SaveChangesAsync();

        var fake = new FakeGeminiClient(_ => throw new InvalidOperationException("Não deveria ter chamado Gemini"));
        var svc = new GeminiIaService(db, cfg, fake, new CnpjService(new HttpClient()), NullLogger<GeminiIaService>.Instance);

        await Assert.ThrowsAsync<ValidacaoIaException>(() =>
            svc.CotarViagemOnlineAsync(new CotarViagemIaRequest([new("Curitiba", "PR")]), CancellationToken.None));
        await Assert.ThrowsAsync<ValidacaoIaException>(() =>
            svc.ExtrairEscopoTextoAsync(new ExtrairEscopoIaRequest("Cliente precisa inventário em Curitiba/PR com 2000 itens."), CancellationToken.None));
        Assert.Equal(0, fake.Chamadas);
    }

    [Fact]
    public async Task Extrair_escopo_valida_cidades_no_ibge_e_sinaliza_nao_encontradas()
    {
        using var db = CriarDb();
        var cfg = new GeminiConfigService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = "AIzaSyTesteUnitario1234567890" })
            .Build());

        var fake = new FakeGeminiClient(_ => new GeminiPromptResponse(
            """
            {
              "tituloSugerido": "Projeto Planta Campinas",
              "razaoSocial": "Industria Exemplo LTDA",
              "qtdInventario": null,
              "qtdContabil": 3000,
              "incluirSaneamento": true,
              "unidades": [
                { "nome": "Matriz", "cidade": "Campinas", "uf": "SP", "qtdeItens": 2500 },
                { "nome": "Filial X", "cidade": "CidadeQueNaoExiste", "uf": "SP", "qtdeItens": 500 }
              ]
            }
            """,
            200,
            80,
            0,
            []));

        var svc = new GeminiIaService(db, cfg, fake, new CnpjService(new HttpClient()), NullLogger<GeminiIaService>.Instance);
        var res = await svc.ExtrairEscopoTextoAsync(new ExtrairEscopoIaRequest("Precisamos inventariar Campinas e outra unidade."), CancellationToken.None);

        Assert.Equal("Projeto Planta Campinas", res.TituloSugerido);
        Assert.Equal(3000, res.QtdInventario); // soma sugerida 2500 + 500
        Assert.Equal(2, res.Unidades.Count);
        Assert.True(res.Unidades[0].CidadeValidadaIbge);
        Assert.Equal("VCP", res.Unidades[0].AeroportoIata);
        Assert.False(res.Unidades[1].CidadeValidadaIbge);
        Assert.Contains(res.Alertas, a => a.Contains("CidadeQueNaoExiste"));
    }

    private sealed class FakeGeminiHttpHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            if (url.Contains("gemini-modelo-inexistente:generateContent", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent("""{"error":{"code":404,"message":"models/gemini-modelo-inexistente is not found"}}""", Encoding.UTF8, "application/json"),
                });
            }

            if (url.Contains("/v1beta/models?", StringComparison.Ordinal))
            {
                var listJson = JsonSerializer.Serialize(new
                {
                    models = new[]
                    {
                        new { name = "models/gemini-3.8-flash", supportedGenerationMethods = new[] { "generateContent" } },
                    },
                });
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(listJson, Encoding.UTF8, "application/json"),
                });
            }

            if (url.Contains("gemini-3.8-flash:generateContent", StringComparison.Ordinal))
            {
                var okJson = """
                {
                  "candidates": [
                    {
                      "content": {
                        "parts": [
                          { "thought": true, "text": "pensando..." },
                          { "text": "{\"ok\":true}" }
                        ]
                      }
                    }
                  ],
                  "usageMetadata": {
                    "promptTokenCount": 12,
                    "candidatesTokenCount": 4,
                    "thoughtsTokenCount": 10
                  }
                }
                """;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(okJson, Encoding.UTF8, "application/json"),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
        }
    }

    [Fact]
    public async Task GeminiHttpClient_faz_fallback_automatico_em_404_e_ignora_partes_thought()
    {
        var http = new HttpClient(new FakeGeminiHttpHandler());
        var client = new GeminiHttpClient(http);

        var resp = await client.GerarConteudoAsync(
            "AIzaSyTesteUnitario1234567890",
            new GeminiPromptRequest("gemini-modelo-inexistente", "sys", "user", MaxOutputTokens: 256),
            CancellationToken.None);

        Assert.Equal("{\"ok\":true}", resp.Texto);
        Assert.Equal("gemini-3.8-flash", resp.ModeloEfetivo);
        Assert.Equal(12, resp.TokensEntrada);
        Assert.Equal(14, resp.TokensSaida); // 4 candidates + 10 thoughts
    }

    [Fact]
    public async Task Cotar_viagem_deduplica_cidades_repetidas_acima_de_25_entradas()
    {
        using var db = CriarDb();
        var cfg = new GeminiConfigService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = "AIzaSyTesteUnitario1234567890" })
            .Build());

        var fake = new FakeGeminiClient(_ => new GeminiPromptResponse(
            """{"hospedagemDiariaDuplo": 310.00, "passagemAerea": 1200.00, "locacaoCarroDiaria": 175.00}""",
            100, 40, 1, []));

        var svc = new GeminiIaService(db, cfg, fake, new CnpjService(new HttpClient()), NullLogger<GeminiIaService>.Instance);
        var entradas = Enumerable.Range(0, 35)
            .Select(_ => new ConsultaCidadeViagemIa("Curitiba", "PR"))
            .ToList();

        var resp = await svc.CotarViagemOnlineAsync(new CotarViagemIaRequest(entradas), CancellationToken.None);
        Assert.Single(resp.Cidades);
        Assert.Equal(1, fake.Chamadas);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
