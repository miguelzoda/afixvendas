using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;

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
    }
}
