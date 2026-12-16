using System.Net;
using System.Text;
using System.Text.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Localidade;
using CalculoDespesas.Infrastructure.Viagem;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CalculoDespesas.Tests;

public class ViagemV2Tests
{
    private static readonly ParametrosViagemV2 Pv = new();
    private static readonly ParametrosComerciaisServicos Com = new();
    private static readonly IReadOnlyList<ParametroRegional> Regionais =
    [
        new() { Codigo = "SP - Capital", Uf = "SP", HospedagemDiariaDuplo = 0, AlimentacaoDiariaTecnico = 45, LocacaoCarroDiaria = 190, PassagemAerea = 0 },
        new() { Codigo = "SP - Interior", Uf = "SP", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190, PassagemAerea = 0 },
        new() { Codigo = "AM - Capital", Uf = "AM", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190, PassagemAerea = 2400 },
        new() { Codigo = "SC - Interior", Uf = "SC", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190, PassagemAerea = 1500 },
    ];

    [Fact]
    public void BaseIbge_carrega_5571_cidades_e_aeroportos_proximos()
    {
        Assert.Equal(5571, BaseIbgeOffline.Todos.Count);

        var campinas = BaseIbgeOffline.Buscar("Campinas", "SP");
        Assert.NotNull(campinas);
        Assert.Equal("VCP", CatalogoAeroportosBrasil.MaisProximo(campinas!.Lat, campinas.Lon).Aeroporto.Iata);

        var chapeco = BaseIbgeOffline.Buscar("Chapeco", "SC");
        Assert.NotNull(chapeco);
        Assert.Equal("XAP", CatalogoAeroportosBrasil.MaisProximo(chapeco!.Lat, chapeco.Lon).Aeroporto.Iata);

        var manaus = BaseIbgeOffline.Buscar("Manaus", "AM");
        Assert.NotNull(manaus);
        Assert.Equal("MAO", CatalogoAeroportosBrasil.MaisProximo(manaus!.Lat, manaus.Lon).Aeroporto.Iata);
    }

    [Fact]
    public void Campinas_dentro_de_120km_faz_bate_volta_sem_hotel_fds_e_locomocao()
    {
        var req = new CalculoViagemV2Request
        {
            ProdutividadePadrao = 150,
            RegimeFiscal = RegimeDespesasViagem.Reembolso,
            Unidades = [new UnidadeViagemV2Input { Nome = "Campinas", Cidade = "Campinas", Uf = "SP", QtdeItens = 900, QtdeTecnicos = 3 }],
        };
        var dist = new Dictionary<string, decimal> { ["campinas|SP"] = 95m };

        var res = CalculadoraViagemV2.Calcular(req, Pv, Com, Regionais, dist);
        var u = res.Unidades.Single();

        Assert.Equal(ModalViagemV2.BateVoltaCarro, u.ModalEfetivo);
        Assert.Equal(0m, u.Hospedagem);
        Assert.Equal(0, u.NoitesHospedagem);
        Assert.Equal(0m, u.LocomocaoDiaria);
        Assert.Equal(2 * 45m * 3m, u.Alimentacao); // 2 dias x R$45 x 3 tec
        Assert.Equal(1, u.Carros); // 5 pax/carro -> 3 tec = 1 carro
        Assert.Equal(0m, u.Impostos);
    }

    [Fact]
    public void Ribeirao_carro_base_compara_ficar_vs_voltar_fds_e_escolhe_menor_custo()
    {
        var req = new CalculoViagemV2Request
        {
            ProdutividadePadrao = 150,
            EstrategiaFds = EstrategiaFds.AutomaticoMaisBarato,
            Unidades = [new UnidadeViagemV2Input { Nome = "Ribeirão", Cidade = "Ribeirão Preto", Uf = "SP", QtdeItens = 3000, QtdeTecnicos = 2 }],
        };
        var dist = new Dictionary<string, decimal> { ["ribeirao preto|SP"] = 315m };

        var res = CalculadoraViagemV2.Calcular(req, Pv, Com, Regionais, dist);
        var u = res.Unidades.Single();

        Assert.Equal(ModalViagemV2.CarroBase, u.ModalEfetivo);
        Assert.Equal(10, u.DiasUteis);
        Assert.NotNull(u.ComparativoFds);
        Assert.Equal(1, u.ComparativoFds!.FinaisDeSemana);
        Assert.True(u.ComparativoFds.CustoVoltar < u.ComparativoFds.CustoFicar);
        Assert.Equal("Voltar", u.ComparativoFds.OpcaoEscolhida);
        Assert.Equal(0m, u.LocomocaoDiaria);
    }

    [Fact]
    public void Manaus_override_aviao_sem_carro_aplica_locomocao_e_gross_up_inclusas_nf()
    {
        var req = new CalculoViagemV2Request
        {
            ProdutividadePadrao = 150,
            EmpresaFaturamento = EmpresaFaturamento.Patrimonio, // 17,60%
            RegimeFiscal = RegimeDespesasViagem.InclusasNaNf,
            Unidades = [new UnidadeViagemV2Input { Nome = "Manaus", Cidade = "Manaus", Uf = "AM", QtdeItens = 600, QtdeTecnicos = 2, ModalOverride = ModalViagemV2.AviaoSemCarro }],
        };

        var res = CalculadoraViagemV2.Calcular(req, Pv, Com, Regionais);
        var u = res.Unidades.Single();

        Assert.Equal(ModalViagemV2.AviaoSemCarro, u.ModalEfetivo);
        Assert.Equal(0m, u.LocacaoCarro);
        Assert.True(u.LocomocaoDiaria > 0m);
        Assert.Equal(Math.Round(u.Subtotal / (1m - 0.1760m), 2), u.Total);
        Assert.True(u.Impostos > 0m);
        Assert.Equal(8, u.OpcoesEquipe.Count);
        Assert.InRange(u.TecnicosRecomendados, 1, 8);
    }

    [Fact]
    public void Polos_agrupa_unidades_proximas_ate_40km()
    {
        var req = new CalculoViagemV2Request
        {
            ProdutividadePadrao = 150,
            AgruparPolos = true,
            Unidades =
            [
                new UnidadeViagemV2Input { Nome = "Blumenau", Cidade = "Blumenau", Uf = "SC", QtdeItens = 3000, QtdeTecnicos = 2 },
                new UnidadeViagemV2Input { Nome = "Gaspar", Cidade = "Gaspar", Uf = "SC", QtdeItens = 600, QtdeTecnicos = 2 },
            ],
        };

        var res = CalculadoraViagemV2.Calcular(req, Pv, Com, Regionais);

        Assert.Equal("Sede", res.Unidades[0].PapelPolo);
        Assert.Equal("Satelite", res.Unidades[1].PapelPolo);
        Assert.Equal(0m, res.Unidades[1].Total);
        Assert.Single(res.Mapa.ConexoesPolo);
        Assert.NotNull(res.Mapa.Pontos[0].AeroportoLat);
        Assert.NotNull(res.Mapa.Pontos[0].AeroportoLon);
    }

    [Fact]
    public async Task DistanciaService_RotaRodoviariaAsync_inverte_lon_lat_faz_downsample_e_usa_cache()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        await using var db = new AppDbContext(opts);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        // Gera 420 pontos [lon, lat]
        var coords = Enumerable.Range(0, 420)
            .Select(i => new[] { -46.6436 - i * 0.001, -23.6455 + i * 0.001 })
            .ToArray();
        var osrmPayload = JsonSerializer.Serialize(new
        {
            code = "Ok",
            routes = new[]
            {
                new
                {
                    distance = 96400.0,
                    geometry = new { type = "LineString", coordinates = coords },
                }
            }
        });

        int chamadasHttp = 0;
        var handler = new FakeHttpHandler(_ =>
        {
            chamadasHttp++;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(osrmPayload, Encoding.UTF8, "application/json")
            };
        });

        var svc = new DistanciaService(new HttpClient(handler), db, NullLogger<DistanciaService>.Instance);
        var res1 = await svc.RotaRodoviariaAsync(
            new Coordenada(-23.6455, -46.6436),
            new Coordenada(-22.9056, -47.0608),
            "sao paulo|SP",
            "campinas|SP",
            CancellationToken.None);

        Assert.NotNull(res1);
        Assert.True(res1!.RotaComprovada);
        Assert.Equal(96m, res1.Km);
        Assert.True(res1.Coordenadas.Count <= 350);
        // Primeiro ponto deve estar em [lat, lon]
        Assert.Equal(-23.6455, res1.Coordenadas[0][0]);
        Assert.Equal(-46.6436, res1.Coordenadas[0][1]);
        // Último ponto exato
        Assert.Equal(Math.Round(coords[^1][1], 5), res1.Coordenadas[^1][0]);
        Assert.Equal(Math.Round(coords[^1][0], 5), res1.Coordenadas[^1][1]);
        Assert.Equal(1, chamadasHttp);

        // Segunda chamada deve ler do PesquisasCache sem HTTP
        var res2 = await svc.RotaRodoviariaAsync(
            new Coordenada(-23.6455, -46.6436),
            new Coordenada(-22.9056, -47.0608),
            "sao paulo|SP",
            "campinas|SP",
            CancellationToken.None);

        Assert.NotNull(res2);
        Assert.True(res2!.RotaComprovada);
        Assert.Equal(1, chamadasHttp);
    }

    [Fact]
    public async Task ViagemRotaEnricher_gera_arco_aereo_transfer_aeroporto_polo_e_short_circuit_em_falha_osrm()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        await using var db = new AppDbContext(opts);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        // 1) Sucesso OSRM: verifica Terrestre + Aereo + TransferAeroporto + PoloTransfer
        var osrmOk = """
            {"code":"Ok","routes":[{"distance":95200,"geometry":{"type":"LineString","coordinates":[[-46.6436,-23.6455],[-46.85,-23.25],[-47.0608,-22.9056]]}}]}
            """;
        var handlerOk = new FakeHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(osrmOk, Encoding.UTF8, "application/json")
        });

        var enricherOk = new ViagemRotaEnricher(new DistanciaService(new HttpClient(handlerOk), db, NullLogger<DistanciaService>.Instance));

        var req = new CalculoViagemV2Request
        {
            ProdutividadePadrao = 150,
            AgruparPolos = true,
            Unidades =
            [
                new UnidadeViagemV2Input { Nome = "Campinas", Cidade = "Campinas", Uf = "SP", QtdeItens = 900, DistanciaKmOverride = 95m },
                new UnidadeViagemV2Input { Nome = "Chapecó", Cidade = "Chapecó", Uf = "SC", QtdeItens = 900, ModalOverride = ModalViagemV2.AviaoCarro },
                new UnidadeViagemV2Input { Nome = "Gaspar", Cidade = "Gaspar", Uf = "SC", QtdeItens = 600 },
                new UnidadeViagemV2Input { Nome = "Blumenau", Cidade = "Blumenau", Uf = "SC", QtdeItens = 3000 },
            ],
        };

        var calc = CalculadoraViagemV2.Calcular(req, Pv, Com, Regionais);
        var enriquecido = await enricherOk.EnriquecerAsync(calc, Pv, CancellationToken.None);

        Assert.NotNull(enriquecido.Mapa.Rotas);
        var rotas = enriquecido.Mapa.Rotas!;

        // Terrestre Campinas
        Assert.Contains(rotas, r => r.DestinoNome == "Campinas" && r.TipoTrajeto == "Terrestre" && r.RotaComprovada && r.Pontos.Count == 3);
        // Aéreo Chapecó (28 pontos em arco)
        Assert.Contains(rotas, r => r.TipoTrajeto == "Aereo" && r.RotaComprovada && r.AeroportoIata == "XAP" && r.Pontos.Count == 28);
        // PoloTransfer Blumenau -> Gaspar (não deve ter rota direta Base -> Gaspar)
        Assert.Contains(rotas, r => r.Modal == "PoloTransfer" && r.OrigemNome == "Blumenau" && r.DestinoNome == "Gaspar");
        Assert.DoesNotContain(rotas, r => r.OrigemNome == enriquecido.Mapa.BaseNome && r.DestinoNome == "Gaspar");

        // 2) Simula Aéreo com KmAeroporto > 10 (Itajaí -> NVT? ou Passo Fundo/Chapecó -> XAP) e falha OSRM com short-circuit
        int tentativasHttp = 0;
        var handlerFail = new FakeHttpHandler(_ =>
        {
            tentativasHttp++;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        await using var db2 = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("DataSource=:memory:").Options);
        await db2.Database.OpenConnectionAsync();
        await db2.Database.EnsureCreatedAsync();

        var enricherFail = new ViagemRotaEnricher(new DistanciaService(new HttpClient(handlerFail), db2, NullLogger<DistanciaService>.Instance));
        var reqFail = new CalculoViagemV2Request
        {
            ProdutividadePadrao = 150,
            AgruparPolos = false,
            Unidades =
            [
                new UnidadeViagemV2Input { Nome = "Campinas", Cidade = "Campinas", Uf = "SP", QtdeItens = 900, DistanciaKmOverride = 95m },
                new UnidadeViagemV2Input { Nome = "Sorocaba", Cidade = "Sorocaba", Uf = "SP", QtdeItens = 900, DistanciaKmOverride = 100m },
                new UnidadeViagemV2Input { Nome = "Guaratinguetá", Cidade = "Guaratinguetá", Uf = "SP", QtdeItens = 900, ModalOverride = ModalViagemV2.AviaoCarro, DistanciaKmOverride = 180m },
            ],
        };

        var calcFail = CalculadoraViagemV2.Calcular(reqFail, Pv, Com, Regionais);
        var respFail = await enricherFail.EnriquecerAsync(calcFail, Pv, CancellationToken.None);

        // Short-circuit: apenas 1 chamada HTTP feita apesar de múltiplos trechos rodoviários
        Assert.Equal(1, tentativasHttp);
        Assert.Contains(respFail.Mapa.Rotas!, r => r.DestinoNome == "Campinas" && r.TipoTrajeto == "FallbackReto" && !r.RotaComprovada && r.Pontos.Count == 2);
        Assert.Contains(respFail.Mapa.Rotas!, r => r.DestinoNome == "Sorocaba" && r.TipoTrajeto == "FallbackReto" && !r.RotaComprovada && r.Pontos.Count == 2);
        Assert.Contains(respFail.Mapa.Rotas!, r => r.TipoTrajeto == "Aereo" && r.Pontos.Count == 28);
        Assert.Contains(respFail.Mapa.Rotas!, r => r.Modal == "TransferAeroporto" && r.DestinoNome == "Guaratinguetá" && r.TipoTrajeto == "FallbackReto");
    }

    private sealed class FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
