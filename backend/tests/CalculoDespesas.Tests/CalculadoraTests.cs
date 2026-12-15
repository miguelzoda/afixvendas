using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Servicos;

namespace CalculoDespesas.Tests;

public class CalculadoraTests
{
    // Valores da aba "Config. Est. despesas" (1S2026_v4)
    private static readonly ParametroRegional SpCapital = new()
    {
        Codigo = "SP - Capital", Uf = "SP", HospedagemDiariaDuplo = 0, AlimentacaoDiariaTecnico = 45, LocacaoCarroDiaria = 190,
        LocomocaoDiaria = 30, LocomocaoUnico = 0, UsaAereo = false, PassagemAerea = 0, PercentualOutros = 0.1m, TrabalhaFimDeSemana = false,
    };
    private static readonly ParametroRegional RjInterior = new()
    {
        Codigo = "RJ - Interior", Uf = "RJ", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190,
        LocomocaoDiaria = 30, LocomocaoUnico = 500, UsaAereo = false, PassagemAerea = 1856.82m, PassagemAereaAntecedencia = 1150.71m,
        PercentualOutros = 0.1m, TrabalhaFimDeSemana = true,
    };
    private static readonly ParametroRegional RsCapital = new()
    {
        Codigo = "RS - Capital", Uf = "RS", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190,
        LocomocaoDiaria = 30, LocomocaoUnico = 0, UsaAereo = true, PassagemAerea = 2477.73m, PassagemAereaAntecedencia = 1520.27m,
        PercentualOutros = 0.1m, TrabalhaFimDeSemana = true,
    };

    private static ParametrosGerais Gerais(bool comoPlanilha = false, bool impostos = false) => new()
    {
        ProdutividadePadrao = 190, PassageirosPorCarro = 5, SomaImpostos = impostos, AliquotaImpostos = 0.18m,
        FdsComoPlanilhaOriginal = comoPlanilha,
    };

    [Fact] // Linha 2 da planilha: Matriz - exemplo, SP - Capital, 10000 itens, 4 técnicos → R$ 7.920,00
    public void Matriz_reproduz_planilha_original()
    {
        var r = CalculadoraDespesas.Calcular(10000, 4, 190, PrecosUnitarios.DePlanilha(SpCapital, false), Gerais(comoPlanilha: true));
        Assert.Equal(14, r.DiasTrabalho);
        Assert.Equal(2, r.FinaisDeSemana);
        Assert.Equal(18, r.DiasDespesa);
        Assert.Equal(0, r.Hospedagem);
        Assert.Equal(3240m, r.Alimentacao);
        Assert.Equal(3420m, r.LocacaoCarro);
        Assert.Equal(540m, r.LocomocaoDiaria);
        Assert.Equal(720m, r.Outros);
        Assert.Equal(7920m, r.Subtotal);
    }

    [Fact] // Com a coluna ST_FDS respeitada, SP - Capital (ST_FDS = N) não soma finais de semana
    public void Matriz_com_regra_FDS_corrigida()
    {
        var r = CalculadoraDespesas.Calcular(10000, 4, 190, PrecosUnitarios.DePlanilha(SpCapital, false), Gerais());
        Assert.Equal(0, r.FinaisDeSemana);
        Assert.Equal(14, r.DiasDespesa);
        Assert.Equal(2520m, r.Alimentacao);
    }

    [Fact] // Linha 3: Filial - exemplo, RJ - Interior, 3000 itens, 2 técnicos → R$ 8.360,00
    public void Filial_rj_interior()
    {
        var r = CalculadoraDespesas.Calcular(3000, 2, 190, PrecosUnitarios.DePlanilha(RjInterior, false), Gerais());
        Assert.Equal(8, r.DiasTrabalho);
        Assert.Equal(10, r.DiasDespesa);
        Assert.Equal(2900m, r.Hospedagem);
        Assert.Equal(2000m, r.Alimentacao);
        Assert.Equal(1900m, r.LocacaoCarro);
        Assert.Equal(300m, r.LocomocaoDiaria);
        Assert.Equal(500m, r.LocomocaoUnico);
        Assert.Equal(0m, r.PassagemAerea);
        Assert.Equal(8360m, r.Subtotal);
    }

    [Fact] // Linha 4: Filial2 - exemplo, RS - Capital, 500 itens, 2 técnicos → R$ 7.013,01
    public void Filial2_rs_capital_com_aereo()
    {
        var r = CalculadoraDespesas.Calcular(500, 2, 190, PrecosUnitarios.DePlanilha(RsCapital, false), Gerais());
        Assert.Equal(2, r.DiasTrabalho);
        Assert.Equal(4955.46m, r.PassagemAerea);
        Assert.Equal(637.55m, r.Outros);
        Assert.Equal(7013.01m, r.Subtotal);
    }

    private static readonly ParametroRegional PrCapital = new()
    {
        Codigo = "PR - Capital", Uf = "PR", HospedagemDiariaDuplo = 290, AlimentacaoDiariaTecnico = 100, LocacaoCarroDiaria = 190,
        LocomocaoDiaria = 30, LocomocaoUnico = 0, UsaAereo = true, PassagemAerea = 1135.59m, PassagemAereaAntecedencia = 578.21m,
        PercentualOutros = 0.1m, TrabalhaFimDeSemana = true,
    };

    [Fact] // Caso reportado: EBANX Curitiba, PR - Capital, 3500 itens, 4 técnicos → planilha R$ 14.236,60
    public void Ebanx_curitiba_igual_planilha()
    {
        var r = CalculadoraDespesas.Calcular(3500, 4, 190, PrecosUnitarios.DePlanilha(PrCapital, false), Gerais(comoPlanilha: true));
        Assert.Equal(5, r.DiasTrabalho);
        Assert.Equal(1, r.FinaisDeSemana);
        Assert.Equal(7, r.DiasDespesa);
        Assert.Equal(4060m, r.Hospedagem);
        Assert.Equal(2800m, r.Alimentacao);
        Assert.Equal(1330m, r.LocacaoCarro);
        Assert.Equal(210m, r.LocomocaoDiaria);
        Assert.Equal(4542.36m, r.PassagemAerea);
        Assert.Equal(1294.24m, r.Outros);
        Assert.Equal(14236.60m, r.Total);
    }

    [Fact] // EBANX São Paulo, SP - Capital, 500 itens, 2 técnicos → planilha R$ 682,00
    public void Ebanx_sao_paulo_igual_planilha()
    {
        var r = CalculadoraDespesas.Calcular(500, 2, 190, PrecosUnitarios.DePlanilha(SpCapital, false), Gerais(comoPlanilha: true));
        Assert.Equal(682m, r.Total);
    }

    [Theory] // EBANX Curitiba (PR - Capital, 3500 itens, 4 técnicos, 7 dias de despesa, 1 carro)
    [InlineData(MeioTransporte.Planilha, 4542.36, 1330, 0)]        // automático = planilha (S): avião + carro
    [InlineData(MeioTransporte.Aviao, 4542.36, 0, 0)]              // sem locação
    [InlineData(MeioTransporte.AviaoCarro, 4542.36, 1330, 0)]
    [InlineData(MeioTransporte.CarroAlugado, 0, 1330, 652.8)]      // 408 km × 2 × 0,80 × 1 carro
    [InlineData(MeioTransporte.Onibus, 0, 0, 816)]                 // 408 × 2 × 0,25 = 204 × 4 técnicos
    public void Meios_de_transporte(MeioTransporte t, double aereo, double locacao, double terrestre)
    {
        var g = Gerais(comoPlanilha: true);
        var precos = PrecosUnitarios.DePlanilha(PrCapital, false).ComTransporte(t, 408, g);
        var r = CalculadoraDespesas.Calcular(3500, 4, 190, precos, g);
        Assert.Equal((decimal)aereo, r.PassagemAerea);
        Assert.Equal((decimal)locacao, r.LocacaoCarro);
        Assert.Equal((decimal)terrestre, r.DeslocamentoTerrestre);
        var baseOutros = r.Hospedagem + r.Alimentacao + r.LocacaoCarro + r.LocomocaoDiaria + r.LocomocaoUnico + r.PassagemAerea + r.DeslocamentoTerrestre;
        Assert.Equal(Math.Round(baseOutros * 0.1m, 2), r.Outros);
        var memoria = MemoriaCalculo.Gerar(3500, 4, 190, precos, g, r);
        Assert.Equal(r.Total.ToString("C2", new System.Globalization.CultureInfo("pt-BR")), memoria.Last().Resultado);
    }

    [Fact]
    public void Memoria_explica_hospedagem_com_os_numeros()
    {
        var g = Gerais(comoPlanilha: true);
        var precos = PrecosUnitarios.DePlanilha(PrCapital, false);
        var r = CalculadoraDespesas.Calcular(3500, 4, 190, precos, g);
        var hosp = MemoriaCalculo.Gerar(3500, 4, 190, precos, g, r).Single(l => l.Item == "Hospedagem");
        Assert.Contains("× 7 noite(s) × 2 quarto(s)", hosp.Calculo);
        Assert.Contains("4.060,00", hosp.Resultado);
    }

    [Fact]
    public void Passagem_com_antecedencia_e_impostos()
    {
        var r = CalculadoraDespesas.Calcular(500, 2, 190, PrecosUnitarios.DePlanilha(RsCapital, true), Gerais(impostos: true));
        Assert.Equal(1520.27m * 2, r.PassagemAerea);
        Assert.Equal(Math.Round(r.Subtotal / 0.82m - r.Subtotal, 2), r.Impostos);
        Assert.Equal(r.Subtotal + r.Impostos, r.Total);
    }

    [Theory]
    [InlineData("SP", "São Paulo", TipoLocalidade.Capital)]
    [InlineData("SP", "sao paulo", TipoLocalidade.Capital)]
    [InlineData("SP", "Campinas", TipoLocalidade.Interior)]
    [InlineData("MG", "Belo Horizonte", TipoLocalidade.Capital)]
    [InlineData("DF", "Brasília", TipoLocalidade.Capital)]
    public void Classifica_capital_interior(string uf, string cidade, TipoLocalidade esperado) =>
        Assert.Equal(esperado, Localidades.Classificar(uf, cidade));

    [Fact]
    public void Prazo_insuficiente_gera_alerta_de_atraso_com_sugestao()
    {
        var u = new UnidadeEntrada { Descricao = "Matriz", QtdeItens = 10000, QtdeTecnicos = 2 };
        var a = EstimativaService.AnalisarPrazo([(u, 190)], new CabecalhoEstimativa { PrazoDias = 10 }, new DateOnly(2026, 10, 12));
        Assert.Equal(TipoAlertaPrazo.Atraso, a.Status);
        Assert.Equal(27, a.DiasNecessarios);
        Assert.Equal(6, a.Alertas[0].TecnicosSugeridos); // 10000/190/10 = 5,26 → 6
    }

    [Fact]
    public void Equipe_superdimensionada_gera_aviso()
    {
        var u = new UnidadeEntrada { Descricao = "Filial", QtdeItens = 1000, QtdeTecnicos = 8 };
        var a = EstimativaService.AnalisarPrazo([(u, 190)], new CabecalhoEstimativa { PrazoDias = 10 }, new DateOnly(2026, 10, 12));
        Assert.Equal(TipoAlertaPrazo.EquipeSuperdimensionada, a.Status);
        Assert.Equal(1, a.Alertas[0].TecnicosSugeridos);
    }

    [Fact]
    public void Prazo_por_data_conta_dias_uteis_e_sequencial_soma()
    {
        var u1 = new UnidadeEntrada { Descricao = "A", QtdeItens = 1900, QtdeTecnicos = 2 }; // 5 dias
        var u2 = new UnidadeEntrada { Descricao = "B", QtdeItens = 1900, QtdeTecnicos = 2 }; // 5 dias
        var cab = new CabecalhoEstimativa { PrazoData = new DateOnly(2026, 10, 23), Execucao = ModoExecucao.Sequencial };
        var a = EstimativaService.AnalisarPrazo([(u1, 190), (u2, 190)], cab, new DateOnly(2026, 10, 12));
        Assert.Equal(10, a.PrazoDiasUteis); // seg 12/10 a sex 23/10
        Assert.Equal(10, a.DiasNecessarios);
        Assert.Equal(TipoAlertaPrazo.Ok, a.Status);
        Assert.Equal(new DateOnly(2026, 10, 23), a.DataTerminoPrevista);
    }
    [Fact] // Ebanx/Curitiba: 3000 itens, 4 técnicos, 200/dia, ida no domingo → 4 dias de trabalho, 5 de despesa, 4 noites
    public void Dias_de_viagem_somam_despesas_e_hotel_conta_noites()
    {
        var precos = PrecosUnitarios.DePlanilha(RsCapital, false) with
        {
            UsaAereo = false, AlimentacaoDiariaTecnico = 115, Transporte = MeioTransporte.CarroAlugado, DistanciaKm = 408, CustoKmCarro = 0.80m,
        };
        var r = CalculadoraDespesas.Calcular(3000, 4, 200, precos, Gerais(comoPlanilha: true), diasViagem: 1);
        Assert.Equal(4, r.DiasTrabalho);
        Assert.Equal(5, r.DiasDespesa);
        Assert.Equal(4, r.NoitesHospedagem);
        Assert.Equal(2320m, r.Hospedagem);       // 2 quartos × 4 noites × 290
        Assert.Equal(2300m, r.Alimentacao);      // 4 × 5 × 115
        Assert.Equal(950m, r.LocacaoCarro);      // 5 × 190
        Assert.Equal(652.80m, r.DeslocamentoTerrestre);
        Assert.Equal(7010.08m, r.Subtotal);
    }
}
