using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Infrastructure.Seed;

namespace CalculoDespesas.Tests;

public class ServicosMotorTests
{
    private static readonly ParametrosComerciaisServicos Padrao = new();
    private static readonly IReadOnlyList<CargoMdo> Cargos = ServicosSeedData.Cargos();
    private static readonly IReadOnlyList<MatrizSetorPorte> Matrizes = ServicosSeedData.Matrizes();
    private static readonly IReadOnlyList<ItemCatalogoPlaca> Placas = ServicosSeedData.Placas();
    private static readonly IReadOnlyList<ItemCatalogoCivil> Civil = ServicosSeedData.Civil();

    [Fact]
    public void Industria_5000_itens_fecha_rateio_exato_e_pisos_verdes()
    {
        var req = new CalculoServicosRequest
        {
            SetorId = 6, // Indústrias
            QtdInventario = 5000,
            QtdContabil = 5000,
            IncluirSaneamento = true,
            QtdAvaliacao = 5000,
            EmpresaFaturamento = EmpresaFaturamento.Patrimonio,
            MargemPreset = PresetMargem.Padrao,
            Trimestre = 2,
            TipoServico = TipoServicoComercial.Padrao,
            PrazoPagamento = PrazoPagamentoComercial.Ate30,
        };

        var res = CalculadoraServicos.Calcular(req, Padrao, Cargos, Matrizes, Placas, Civil);

        Assert.Equal(5000, res.ResumoComercial.PorteReferencia);
        Assert.Equal(1.00m, res.ResumoComercial.FatorPorte);
        // 25% + 17.6% + 18% + 1% = 61.60%
        Assert.Equal(0.6160m, res.ResumoComercial.FatorV1);
        Assert.Equal(0.3840m, res.ResumoComercial.Divisor);
        Assert.True(Math.Abs(res.ResumoComercial.DiferencaArredondamento) <= 100m);
        Assert.Equal(3, res.ItensProposta.Count(i => i.Grupo == "Servico"));
        Assert.False(res.RequerAprovacaoGlauco);
        Assert.All(res.SemaforoPisos, s => Assert.True(s.Aprovado));
        Assert.True(res.ResumoCampoParaViagem.TecnicosCampo >= 2);
        Assert.True(res.ResumoCampoParaViagem.DiasUteisCampo >= 1);
    }

    [Fact]
    public void Corrige_bug_V8_projeto_so_avaliacao_5000_usa_fator_porte_1x()
    {
        var req = new CalculoServicosRequest
        {
            SetorId = 6,
            QtdInventario = 0, // Bug da planilha olhava só B12
            QtdContabil = 0,
            QtdAvaliacao = 5000,
            MargemPreset = PresetMargem.Padrao,
            Trimestre = 1,
        };

        var res = CalculadoraServicos.Calcular(req, Padrao, Cargos, Matrizes, Placas, Civil);

        Assert.Equal(5000, res.ResumoComercial.PorteReferencia);
        Assert.Equal(1.00m, res.ResumoComercial.FatorPorte);
    }

    [Fact]
    public void Trava_denominador_lanca_excecao_quando_fator_V1_atinge_90_porcento()
    {
        var req = new CalculoServicosRequest
        {
            SetorId = 6,
            QtdInventario = 800, // <=1000 -> fator porte 1.70x
            MargemPreset = PresetMargem.Top, // 40% * 1.70 = 68% + 25% + 17.6% > 90%
            Trimestre = 3,
        };

        var ex = Assert.Throws<ValidacaoServicosException>(() =>
            CalculadoraServicos.Calcular(req, Padrao, Cargos, Matrizes, Placas, Civil));

        Assert.NotEmpty(ex.Erros);
        Assert.Contains("90%", ex.Message);
    }

    [Theory]
    [InlineData("8531-7/00", 1)] // Educação
    [InlineData("6422-1/00", 2)] // Financeiro
    [InlineData("4711-3/01", 4)] // Varejo
    [InlineData("8610-1/01", 5)] // Saúde
    [InlineData("2814-3/02", 6)] // Indústrias
    [InlineData("8411-6/00", 7)] // Órgãos Públicos
    [InlineData("3511-5/01", 8)] // Energia
    [InlineData("6201-5/01", 3)] // Outras Serviços
    [InlineData(null, 3)]
    public void CnaeSetorMapper_classifica_todos_os_8_setores(string? cnae, int esperado)
    {
        var res = CnaeSetorMapper.Classificar(cnae);
        Assert.Equal(esperado, res.SetorId);
    }

    [Fact]
    public void Pisos_minimos_e_blocos_extras_funcionam_corretamente()
    {
        var req = new CalculoServicosRequest
        {
            SetorId = 1, // Educação
            QtdInventario = 10000,
            QtdContabil = 10000,
            IncluirSaneamento = false,
            EmpresaFaturamento = EmpresaFaturamento.SolAdm,
            MargemPreset = PresetMargem.Desespero, // 8% < 13% -> requer aprovação
            DescontoPercentual = 45m, // força preço abaixo do piso mínimo
            HorasPorCargoOverride = new Dictionary<string, decimal> { ["Campo:SUP_INV"] = 10m },
            Placas = [new PlacaSelecionadaInput { Codigo = "plaq_alum", Quantidade = 1000, ValorUnitarioOverride = 0.40m }],
            AvaliacoesCivis = [new CivilSelecionadaInput { Codigo = "FAB_1", Quantidade = 2, Escopo = EscopoAvaliacaoCivil.Completa, Distancia300a500Km = true }],
            ItensAdicionais = [new ItemAdicionalInput { Descricao = "AfixPat Start Anual", Unidade = "Lic", Quantidade = 1, ValorUnitario = 1800m }],
        };

        var res = CalculadoraServicos.Calcular(req, Padrao, Cargos, Matrizes, Placas, Civil);

        Assert.True(res.RequerAprovacaoGlauco);
        Assert.Contains(res.ItensProposta, i => i.Grupo == "Placas" && i.AbaixoMinimoCatalogo && i.Total == 400m);
        // 3250 * 1.20 = 3900 * 2 = 7800
        Assert.Contains(res.ItensProposta, i => i.Grupo == "Civil" && i.Total == 7800m);
        Assert.Contains(res.ItensProposta, i => i.Grupo == "Adicional" && i.Total == 1800m);
        Assert.Equal(10000m, res.ResumoComercial.SubtotalExtras);
    }

    [Fact]
    public void Montador_aceita_itens_customizados_e_preserva_codigos_legado_inativos()
    {
        var catalogoComLegadoInativo = Placas.Concat(
        [
            new ItemCatalogoPlaca
            {
                Codigo = "PLAQ_ALUM_GRF",
                Nome = "Plaqueta Alumínio Legado",
                Fornecedor = "GRF",
                Unidade = "Un",
                QtdMinima = 500,
                PrecoMinimo = 0.50m,
                PrecoSugerido = 0.60m,
                Ativo = false,
            }
        ]).ToList();

        var req = new CalculoServicosRequest
        {
            SetorId = 3,
            QtdInventario = 1000,
            Placas =
            [
                new PlacaSelecionadaInput { Codigo = "PLAQ_ALUM_GRF", Quantidade = 500 },
                new PlacaSelecionadaInput
                {
                    Codigo = "livre_1",
                    Quantidade = 200,
                    ValorUnitarioOverride = 0.80m,
                    CustomNome = "Placa Policarbonato 50x20",
                    CustomUnidade = "un",
                    CustomCustoUnitario = 1.00m,
                },
                new PlacaSelecionadaInput { Codigo = "inexistente_sem_nome", Quantidade = 100 },
            ],
        };

        var res = CalculadoraServicos.Calcular(req, Padrao, Cargos, Matrizes, catalogoComLegadoInativo, Civil);

        Assert.Contains(res.ItensProposta, i => i.Grupo == "Placas" && i.Item == "Plaqueta Alumínio Legado" && i.Total == 300m);
        Assert.Contains(res.ItensProposta, i => i.Grupo == "Placas" && i.Item == "Placa Policarbonato 50x20" && i.AbaixoMinimoCatalogo && i.Total == 160m);
        Assert.DoesNotContain(res.ItensProposta, i => i.Item.Contains("inexistente"));
        Assert.Contains(res.Alertas, a => a.Contains("Placa Policarbonato 50x20"));
    }
}
