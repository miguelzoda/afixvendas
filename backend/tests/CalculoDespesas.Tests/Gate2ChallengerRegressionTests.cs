using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Localidade;
using CalculoDespesas.Infrastructure.Seed;
using CalculoDespesas.Infrastructure.Servicos;
using CalculoDespesas.Infrastructure.Viagem;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CalculoDespesas.Tests;

public class Gate2ChallengerRegressionTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly ParametrosViagemV2 Pv = new();
    private static readonly ParametrosComerciaisServicos Com = new();
    private static readonly IReadOnlyList<ParametroRegional> Regionais =
    [
        new() { Codigo = "SP - Capital", Uf = "SP", HospedagemDiariaDuplo = 0, AlimentacaoDiariaTecnico = 45, LocacaoCarroDiaria = 190, PassagemAerea = 0 },
        new() { Codigo = "SP - Interior", Uf = "SP", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190, PassagemAerea = 0 },
        new() { Codigo = "BA - Capital", Uf = "BA", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190, PassagemAerea = 1500 },
        new() { Codigo = "AM - Capital", Uf = "AM", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190, PassagemAerea = 2400 },
        new() { Codigo = "SC - Interior", Uf = "SC", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190, PassagemAerea = 1500 },
    ];

    [Fact]
    public async Task R2_Osrm_NoRoute_nao_lanca_excecao_e_emite_FallbackReto_preservando_arco_aereo()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        await using var db = new AppDbContext(opts);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        var handlerNoRoute = new FakeHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"code":"NoRoute","message":"Impossible route"}""", Encoding.UTF8, "application/json"),
        });

        var enricher = new ViagemRotaEnricher(new DistanciaService(new HttpClient(handlerNoRoute), db, NullLogger<DistanciaService>.Instance));
        var req = new CalculoViagemV2Request
        {
            ProdutividadePadrao = 150,
            AgruparPolos = true,
            Unidades =
            [
                new UnidadeViagemV2Input { Nome = "Campinas", Cidade = "Campinas", Uf = "SP", QtdeItens = 900, DistanciaKmOverride = 95m },
                new UnidadeViagemV2Input { Nome = "Salvador", Cidade = "Salvador", Uf = "BA", QtdeItens = 900 },
            ],
        };

        var calc = CalculadoraViagemV2.Calcular(req, Pv, Com, Regionais);
        var resp = await enricher.EnriquecerAsync(calc, Pv, CancellationToken.None);

        Assert.NotNull(resp.Mapa.Rotas);
        Assert.Contains(resp.Mapa.Rotas!, r => r.DestinoNome == "Campinas" && r.TipoTrajeto == "FallbackReto" && !r.RotaComprovada && r.Pontos.Count == 2);
        Assert.Contains(resp.Mapa.Rotas!, r => r.Modal == "AviaoCarro" && r.TipoTrajeto == "Aereo" && r.AeroportoIata == "SSA" && r.Pontos.Count == 28);
        Assert.Contains(resp.Mapa.Rotas!, r => r.Modal == "TransferAeroporto" && r.DestinoNome == "Salvador" && r.TipoTrajeto == "FallbackReto");
    }

    [Fact]
    public async Task R2_DistanciaKmOverride_preserva_precificacao_enquanto_desenha_rota_geografica()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        await using var db = new AppDbContext(opts);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        var osrmOk = """
            {"code":"Ok","routes":[{"distance":98000,"geometry":{"type":"LineString","coordinates":[[-46.6436,-23.6455],[-46.85,-23.25],[-47.0608,-22.9056]]}}]}
            """;
        var handler = new FakeHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(osrmOk, Encoding.UTF8, "application/json"),
        });

        var enricher = new ViagemRotaEnricher(new DistanciaService(new HttpClient(handler), db, NullLogger<DistanciaService>.Instance));
        var req = new CalculoViagemV2Request
        {
            ProdutividadePadrao = 150,
            Unidades =
            [
                new UnidadeViagemV2Input { Nome = "Campinas Ovr", Cidade = "Campinas", Uf = "SP", QtdeItens = 900, DistanciaKmOverride = 50m },
            ],
        };

        var calc = CalculadoraViagemV2.Calcular(req, Pv, Com, Regionais);
        var resp = await enricher.EnriquecerAsync(calc, Pv, CancellationToken.None);

        Assert.Equal(50m, resp.Unidades[0].DistanciaBaseKm);
        Assert.Single(resp.Mapa.Rotas!);
        Assert.Equal("Terrestre", resp.Mapa.Rotas![0].TipoTrajeto);
        Assert.Equal(3, resp.Mapa.Rotas![0].Pontos.Count);
        Assert.Equal(98m, resp.Mapa.Rotas![0].DistanciaKm);
    }

    [Fact]
    public void R2_Legacy_MapaViagemDto_json_sem_rotas_e_aeroportoLat_deserializa_limpo()
    {
        const string legacyJson = """
            {
              "resumo": {
                "hospedagem": 0,
                "alimentacao": 270,
                "aereo": 0,
                "veiculoEDeslocamento": 684,
                "locomocao": 0,
                "outros": 95.4,
                "subtotal": 1049.4,
                "aliquotaImposto": 0,
                "impostos": 0,
                "totalGeral": 1049.4
              },
              "unidades": [],
              "mapa": {
                "baseNome": "São Paulo/SP",
                "baseLat": -23.6455,
                "baseLon": -46.6436,
                "raioBateVoltaKm": 120,
                "pontos": [
                  {
                    "nome": "Campinas",
                    "cidade": "Campinas",
                    "uf": "SP",
                    "lat": -22.9056,
                    "lon": -47.0608,
                    "modal": "BateVoltaCarro",
                    "papelPolo": "Independente",
                    "aeroportoIata": "VCP",
                    "total": 1049.4
                  }
                ],
                "conexoesPolo": []
              }
            }
            """;

        var parsed = JsonSerializer.Deserialize<CalculoViagemV2Response>(legacyJson, JsonOpts);
        Assert.NotNull(parsed);
        Assert.Null(parsed!.Mapa.Rotas);
        Assert.Single(parsed.Mapa.Pontos);
        Assert.Null(parsed.Mapa.Pontos[0].AeroportoLat);
        Assert.Null(parsed.Mapa.Pontos[0].AeroportoLon);
    }

    [Fact]
    public void R3_AfixPrice_D30_6_itens_e_regra_cola_adesivo_conferem_centavo_a_centavo()
    {
        var placas = ServicosSeedData.Placas();
        Assert.Equal(6, placas.Count);

        var esperado = new (string Codigo, decimal Custo, decimal Preco, decimal Margem4, decimal Markup2)[]
        {
            ("plaq_alum", 0.50m, 0.60m, 0.1667m, 1.20m),
            ("plaq_inox", 1.60m, 2.00m, 0.2000m, 1.25m),
            ("etiq_void", 0.45m, 0.50m, 0.1000m, 1.11m),
            ("tag_rfid_metal", 2.90m, 4.90m, 0.4082m, 1.69m),
            ("tag_rfid_label", 1.10m, 2.10m, 0.4762m, 1.91m),
            ("cola_adesivo", 0.18m, 0.35m, 0.4857m, 1.94m),
        };

        foreach (var e in esperado)
        {
            var item = placas.Single(p => p.Codigo == e.Codigo);
            Assert.Equal(e.Custo, item.PrecoMinimo);
            Assert.Equal(e.Preco, item.PrecoSugerido);
            Assert.Equal(e.Margem4, Math.Round((item.PrecoSugerido - item.PrecoMinimo) / item.PrecoSugerido, 4));
            Assert.Equal(e.Markup2, Math.Round(item.PrecoSugerido / item.PrecoMinimo, 2));
        }

        // Caso do PoliticaVendaInsumosTests: 2000 plaq_alum + ceil(2000/500)=4 cola_adesivo -> 1201.40
        int tubosCola = (int)Math.Max(1, Math.Ceiling(2000m / 500m));
        Assert.Equal(4, tubosCola);

        var req = new CalculoServicosRequest
        {
            SetorId = 3,
            QtdInventario = 2000,
            Placas =
            [
                new PlacaSelecionadaInput { Codigo = "plaq_alum", Quantidade = 2000 },
                new PlacaSelecionadaInput { Codigo = "cola_adesivo", Quantidade = tubosCola },
            ],
        };

        var res = CalculadoraServicos.Calcular(
            req,
            new ParametrosComerciaisServicos(),
            ServicosSeedData.Cargos(),
            ServicosSeedData.Matrizes(),
            placas,
            ServicosSeedData.Civil());

        Assert.Equal(1201.40m, res.ResumoComercial.SubtotalExtras);
    }

    [Fact]
    public async Task R3_Reconciliacao_de_todos_os_9_codigos_legado_deve_manter_6_itens_oficiais_D30_ativos_incluindo_plaq_inox()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        await using var db = new AppDbContext(opts);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        // Simula banco pré-migração com TODOS os 9 códigos legado originais (incluindo PLAQ_INOX)
        db.CatalogoPlacas.AddRange(
            new ItemCatalogoPlaca { Codigo = "PLAQ_ALUM_GRF", Nome = "Plaqueta de Alumínio Anodizado (GRF)", Fornecedor = "GRF", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.50m, PrecoSugerido = 0.60m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "PLAQ_ALUM_AFIXGRAF", Nome = "Plaqueta de Alumínio Anodizado (AfixGraf)", Fornecedor = "AfixGraf", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.55m, PrecoSugerido = 0.68m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "PLAQ_INOX", Nome = "Plaqueta de Aço Inox", Fornecedor = "GRF", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 1.60m, PrecoSugerido = 2.00m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "ETIQ_VINIL", Nome = "Etiqueta Vinil 46x15", Fornecedor = "AfixGraf", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.25m, PrecoSugerido = 0.30m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "ETIQ_POLIESTER", Nome = "Etiqueta Poliéster Metalizado / Void 46x15", Fornecedor = "AfixGraf", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.45m, PrecoSugerido = 0.50m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "RFID_5515M", Nome = "Tag RFID 5515M (Metal)", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 4.10m, PrecoSugerido = 4.50m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "RFID_5020NM", Nome = "Etiqueta RFID 5020NM (Não Metal)", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 1.76m, PrecoSugerido = 1.95m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "RFID_5312", Nome = "Tag RFID Rígida 5312 (Metal)", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 7.70m, PrecoSugerido = 8.50m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "COLA_3M", Nome = "Adesivo Estrutural / Cola 3M VHB", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 100, PrecoMinimo = 0.18m, PrecoSugerido = 0.35m, Ativo = true });
        await db.SaveChangesAsync();

        await db.GarantirSeedAsync();

        var ativas = await db.CatalogoPlacas.AsNoTracking().Where(p => p.Ativo).ToListAsync();
        Assert.Equal(6, ativas.Count);
        Assert.Contains(ativas, p => p.Codigo.Equals("plaq_inox", StringComparison.OrdinalIgnoreCase));

        // E garantir que calcular com todas as placas do banco não lança ArgumentException por colisão de chave case-insensitive
        var todas = await db.CatalogoPlacas.AsNoTracking().ToListAsync();
        var res = CalculadoraServicos.Calcular(
            new CalculoServicosRequest
            {
                SetorId = 3,
                QtdInventario = 1000,
                Placas = [new PlacaSelecionadaInput { Codigo = "PLAQ_ALUM_GRF", Quantidade = 500 }],
            },
            new ParametrosComerciaisServicos(),
            ServicosSeedData.Cargos(),
            ServicosSeedData.Matrizes(),
            todas,
            ServicosSeedData.Civil());

        Assert.Contains(res.ItensProposta, i => i.Grupo == "Placas" && i.Total == 300m);
    }

    [Fact]
    public void R3_CalculadoraServicos_rejeita_preco_ou_quantidade_negativa_em_placas()
    {
        var reqPrecoNegativo = new CalculoServicosRequest
        {
            SetorId = 3,
            QtdInventario = 1000,
            Placas = [new PlacaSelecionadaInput { Codigo = "plaq_alum", Quantidade = 100, ValorUnitarioOverride = -5m }],
        };

        Assert.Throws<ValidacaoServicosException>(() =>
            CalculadoraServicos.Calcular(
                reqPrecoNegativo,
                new ParametrosComerciaisServicos(),
                ServicosSeedData.Cargos(),
                ServicosSeedData.Matrizes(),
                ServicosSeedData.Placas(),
                ServicosSeedData.Civil()));

        var reqQtdNegativa = new CalculoServicosRequest
        {
            SetorId = 3,
            QtdInventario = 1000,
            Placas = [new PlacaSelecionadaInput { Codigo = "plaq_alum", Quantidade = -10 }],
        };

        Assert.Throws<ValidacaoServicosException>(() =>
            CalculadoraServicos.Calcular(
                reqQtdNegativa,
                new ParametrosComerciaisServicos(),
                ServicosSeedData.Cargos(),
                ServicosSeedData.Matrizes(),
                ServicosSeedData.Placas(),
                ServicosSeedData.Civil()));
    }

    [Fact]
    public async Task R3_Orcamento_historico_com_codigo_legado_PLAQ_ALUM_GRF_reabre_e_duplica_na_API()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_gate2_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("DATABASE_PROVIDER", "Sqlite");
                builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(tempDir, "gate2.db")}");
            });

            using var client = factory.CreateClient();
            var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "admin@afixcode.com.br", senha = "Afix@2026!" });
            loginResp.EnsureSuccessStatusCode();
            var token = (await loginResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.CatalogoPlacas.Add(new ItemCatalogoPlaca
                {
                    Codigo = "PLAQ_ALUM_GRF",
                    Nome = "Plaqueta Alumínio GRF Legado",
                    Fornecedor = "GRF",
                    Unidade = "Un",
                    QtdMinima = 500,
                    PrecoMinimo = 0.50m,
                    PrecoSugerido = 0.60m,
                    Ativo = false,
                });
                await db.SaveChangesAsync();
            }

            var req = new CalculoServicosRequest
            {
                Titulo = "Histórico Legado GRF",
                RazaoSocial = "Cliente Histórico SA",
                AnoReferencia = 2025,
                SetorId = 3,
                QtdInventario = 1000,
                Placas = [new PlacaSelecionadaInput { Codigo = "PLAQ_ALUM_GRF", Quantidade = 1000 }],
            };

            var salvarResp = await client.PostAsJsonAsync("/api/v1/servicos/orcamentos", req);
            Assert.Equal(HttpStatusCode.OK, salvarResp.StatusCode);
            var salvo = await salvarResp.Content.ReadFromJsonAsync<OrcamentoServicoDetalheDto>(JsonOpts);
            Assert.Contains(salvo!.Response.ItensProposta, i => i.Grupo == "Placas" && i.Item == "Plaqueta Alumínio GRF Legado" && i.Total == 600m);

            var obtido = await client.GetFromJsonAsync<OrcamentoServicoDetalheDto>($"/api/v1/servicos/orcamentos/{salvo.Resumo.Id}", JsonOpts);
            Assert.Contains(obtido!.Response.ItensProposta, i => i.Grupo == "Placas" && i.Total == 600m);

            var dupResp = await client.PostAsync($"/api/v1/servicos/orcamentos/{salvo.Resumo.Id}/duplicar", null);
            Assert.Equal(HttpStatusCode.OK, dupResp.StatusCode);
            var rev2 = await dupResp.Content.ReadFromJsonAsync<OrcamentoServicoDetalheDto>(JsonOpts);
            Assert.Equal(2, rev2!.Resumo.Revisao);
            Assert.Contains(rev2.Response.ItensProposta, i => i.Grupo == "Placas" && i.Item == "Plaqueta Alumínio GRF Legado" && i.Total == 600m);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private sealed class FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
