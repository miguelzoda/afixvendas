using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Importacao;
using CalculoDespesas.Infrastructure.Servicos;

namespace CalculoDespesas.Tests;

public class VendaELocaisTests
{
    private static readonly ParametrosGerais G = new() { FdsComoPlanilhaOriginal = true };

    private static readonly PrecosUnitarios SemCarro = new() { AlimentacaoDiariaTecnico = 100, LocomocaoDiaria = 30 };

    [Fact]
    public void Custo_mo_dia_e_markup_da_planilha_do_glauco()
    {
        Assert.Equal(200m, G.CustoMoDia);                                    // 2.500 × 1,6 ÷ 20
        var u = new UnidadeResultado
        {
            Entrada = new UnidadeEntrada { QtdeItens = 240, QtdeTecnicos = 1, QtdeLocais = 1 },
            Resultado = new ResultadoUnidade { DiasTrabalho = 1, Subtotal = 744m },
        };
        var c = EstimativaService.AplicarVenda(new CenarioResultado { Unidades = [u], Totais = u.Resultado }, new CabecalhoEstimativa(), G);
        Assert.Equal(2.673797m, c.Venda!.Markup);                          // 1 ÷ (1 − 25,6% − 20% − 17%)
        var v = c.Unidades[0].Venda!;
        Assert.Equal(200m, v.CustoMaoDeObra);
        Assert.Equal(534.76m, v.PvMaoDeObra);                              // "PV p/Agência (somente MO)" = 534,76
        Assert.Equal(1000m, v.DespesasRepassadas);                          // 744 ÷ (1 − 25,6%)
        Assert.Equal(1534.76m, v.PrecoVenda);
        Assert.Equal(c.Venda.PvMaoDeObra, c.Venda.CustoMaoDeObra + c.Venda.ImpostosMaoDeObra + c.Venda.AdmComMaoDeObra + c.Venda.LucroMaoDeObra);
    }

    [Fact]
    public void Parametros_do_calculo_substituem_os_gerais()
    {
        var u = new UnidadeResultado { Entrada = new UnidadeEntrada { QtdeItens = 100, QtdeTecnicos = 2 }, Resultado = new ResultadoUnidade { DiasTrabalho = 3 } };
        var c = EstimativaService.AplicarVenda(new CenarioResultado { Unidades = [u] },
            new CabecalhoEstimativa { CustoMoDia = 150, ImpostosVenda = 0.1m, AdmComVenda = 0.1m, LucroVenda = 0.3m }, G);
        Assert.Equal(900m, c.Venda!.CustoMaoDeObra);                       // 3 dias × 2 técnicos × 150
        Assert.Equal(2m, c.Venda.Markup);
        Assert.Equal(1800m, c.Venda.PvMaoDeObra);
    }

    [Fact]
    public void Varios_locais_somam_tempo_e_custo_de_deslocamento()
    {
        // 10 agências, 2.400 itens, 2 técnicos, 240/dia: sem deslocamento = 5 dias
        var semLocais = CalculadoraDespesas.Calcular(2400, 2, 240, SemCarro, G);
        Assert.Equal(5, semLocais.DiasTrabalho);
        Assert.Equal(0, semLocais.TrocasLocais);

        var r = CalculadoraDespesas.Calcular(2400, 2, 240, SemCarro, G, qtdeLocais: 10);
        Assert.Equal(8, r.TrocasLocais);                                   // 10 locais − 2 técnicos
        Assert.Equal(8m, r.HorasDeslocamento);                             // 8 × 1 h
        Assert.Equal(6, r.DiasTrabalho);                                   // (10 + 8 h ÷ 8 h) ÷ 2 = 5,5 → 6
        Assert.Equal(200m, r.DeslocamentoLocais);                          // 8 × R$ 25 (sem carro)

        var comCarro = CalculadoraDespesas.Calcular(2400, 2, 240, SemCarro with { LocacaoCarroDiaria = 190 }, G, qtdeLocais: 10);
        Assert.Equal(0m, comCarro.DeslocamentoLocais);                     // o carro alugado cobre
    }

    [Fact]
    public void Importa_quantidade_de_agencias_da_planilha_do_glauco()
    {
        var texto = "UF\tCidade\tQuantidade de agencias\tQtde itens\tQtde técnicos p/agência\tAvg Agência\tPV p/Agência (somente MO)\n" +
                    "SP\tSão Paulo\t351\t84240\t1\t240\t534,76";
        var a = ImportadorUnidades.Analisar(ImportadorUnidades.LerTexto(texto));
        Assert.Equal(2, a.MapaSugerido["locais"]);
        Assert.Equal(3, a.MapaSugerido["itens"]);
        Assert.Equal(4, a.MapaSugerido["tecnicos"]);
    }
}
