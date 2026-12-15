using CalculoDespesas.Domain.Inventario;

namespace CalculoDespesas.Tests;

public class InventarioEstoqueTests
{
    // Cliente de referência do projeto original (Barueri): 9.213 SKUs, 58.121 peças, 80 SKUs/h, 3 contagens em 3 dias, R$ 160/h
    private static InventarioEstoqueRequest Referencia(Func<InventarioEstoqueRequest, InventarioEstoqueRequest>? ajuste = null)
    {
        var r = new InventarioEstoqueRequest
        {
            Skus = 9213, Itens = 58121, Locais = 1, GalpoesPorLocal = 1,
            PctPequeno = 100, ProdutividadeSku = 80, Dias = 3,
            Custos = new CustosInventario { Base = BaseCusto.Hora, Inventariante = 160 },
            Premissas = new PremissasInventario { Impostos = 0, Margem = 0 },
        };
        return ajuste is null ? r : ajuste(r);
    }

    [Fact]
    public void Reproduz_referencia_turno_8h_408_HH()
    {
        var res = CalculadoraInventario.Calcular(Referencia());
        Assert.Equal(13, res.Inventariantes);
        Assert.Equal(2, res.Lideres);
        Assert.Equal(17, res.TotalPessoas);
        Assert.Equal(408m, res.HorasHomemPagas);
        Assert.Equal(65280m, res.CustoTotal);
        Assert.Equal(65280m, res.PrecoCliente);
        Assert.Equal(3, res.Cronograma.Count);
        Assert.Equal(res.HorasHomemProdutivas, res.Cronograma.Sum(d => d.HorasHomem));
    }

    [Fact]
    public void Mudar_inventariantes_recalcula_dias()
    {
        var res = CalculadoraInventario.Calcular(Referencia(r => r with { Resolver = VariavelResolvida.Dias, Inventariantes = 7 }));
        Assert.Equal(7, res.Inventariantes);
        Assert.Equal(6, res.Dias); // 253,3 HH ÷ (7 × 6,5) = 5,57 → 6
    }

    [Fact]
    public void Mix_de_itens_reduz_produtividade_e_soma_100()
    {
        var res = CalculadoraInventario.Calcular(Referencia(r => r with { PctPequeno = 60, PctGrande = 30, PctPesagem = 10 }));
        // 1 ÷ (0,6/80 + 0,3/48 + 0,1/32) = 59,26
        Assert.Equal(59.26m, res.ProdutividadeEfetiva);
        Assert.Throws<ValidacaoInventarioException>(() =>
            CalculadoraInventario.Calcular(Referencia(r => r with { PctPequeno = 60, PctGrande = 30 })));
    }

    [Theory]
    [InlineData(TipoLocalInventario.Simples, 0)]
    [InlineData(TipoLocalInventario.Complexo, 0.20)]
    [InlineData(TipoLocalInventario.Desorganizado, 0.35)]
    public void Tipo_de_local_acresce_custo(TipoLocalInventario tipo, double pct)
    {
        var res = CalculadoraInventario.Calcular(Referencia(r => r with { TipoLocal = tipo }));
        Assert.Equal(Math.Round(65280m * (decimal)pct, 2), res.AcrescimoLocal);
        Assert.Equal(65280m + res.AcrescimoLocal, res.CustoTotal);
        Assert.False(res.PendenteAnaliseGlauco);
    }

    [Fact]
    public void Local_de_risco_marca_pendente_de_analise()
    {
        var res = CalculadoraInventario.Calcular(Referencia(r => r with { TipoLocal = TipoLocalInventario.Risco }));
        Assert.True(res.PendenteAnaliseGlauco);
        Assert.Contains(res.Avisos, a => a.Contains("Glauco"));
    }

    [Fact]
    public void Preco_ao_cliente_com_impostos_e_margem_e_custo_por_dia()
    {
        var res = CalculadoraInventario.Calcular(Referencia(r => r with
        {
            Custos = new CustosInventario { Base = BaseCusto.Dia, Inventariante = 1280 }, // = 160 × 8h
            Premissas = new PremissasInventario { Impostos = 0.18m, Margem = 0.20m },
        }));
        Assert.Equal(65280m, res.CustoTotal);
        Assert.Equal(Math.Round(65280m / 0.62m, 2), res.PrecoCliente);
        Assert.Equal(res.PrecoCliente, res.CustoTotal + res.ImpostosValor + res.MargemValor);
    }

    [Fact]
    public void Varios_locais_e_galpoes_aumentam_apoio()
    {
        var res = CalculadoraInventario.Calcular(Referencia(r => r with { Locais = 2, GalpoesPorLocal = 3 }));
        Assert.Equal(6, res.Lideres);       // 1 por galpão
        Assert.Equal(2, res.Coordenadores); // 1 por local
    }

    [Fact]
    public void Ativo_ainda_nao_disponivel()
    {
        Assert.Throws<ValidacaoInventarioException>(() =>
            CalculadoraInventario.Calcular(Referencia(r => r with { Tipo = TipoInventario.Ativo })));
    }

    [Theory]
    [InlineData("11.222.333/0001-81", true)]
    [InlineData("11222333000181", true)]
    [InlineData("11.222.333/0001-82", false)]
    [InlineData("00.000.000/0000-00", false)]
    public void Valida_cnpj(string cnpj, bool valido) => Assert.Equal(valido, CalculadoraInventario.CnpjValido(cnpj));
}
