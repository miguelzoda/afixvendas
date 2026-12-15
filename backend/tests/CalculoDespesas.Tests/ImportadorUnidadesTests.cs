using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Importacao;

namespace CalculoDespesas.Tests;

public class ImportadorUnidadesTests
{
    private static readonly Dictionary<string, List<string>> Ibge = new()
    {
        ["AP"] = ["Macapá", "Santana"],
        ["RR"] = ["Boa Vista"],
        ["AC"] = ["Rio Branco"],
        ["SP"] = ["São Paulo", "Campinas", "São José dos Campos"],
    };

    private static Task<ResultadoImportacaoUnidades> Ler(string texto, OpcoesImportacao? op = null,
        Func<List<(string uf, string cidade)>, Task<Dictionary<(string uf, string cidade), string?>>>? ceps = null)
    {
        var a = ImportadorUnidades.Analisar(ImportadorUnidades.LerTexto(texto));
        op ??= new OpcoesImportacao();
        return ImportadorUnidades.InterpretarAsync(a.Linhas,
            op with { TemCabecalho = op.Mapa is null ? a.CabecalhoDetectado : op.TemCabecalho, Mapa = op.Mapa ?? a.MapaSugerido },
            uf => Task.FromResult(Ibge.TryGetValue(uf, out var l) ? l : new List<string>()), 190, ceps);
    }

    [Fact] // caso relatado: cabeçalho copiado junto com as linhas
    public async Task Ignora_cabecalho_colado_junto()
    {
        var r = await Ler("Descrição\tUF\tCidade\tCEP\tQtde itens\tQtde técnicos\n" +
                          "Macapá\tAP\tMacapá\t\t440\t2\n" +
                          "Boa Vista\tRR\tBoa Vista\t\t440\t2\n" +
                          "Rio Branco\tAC\tRio Branco\t\t440\t2");
        Assert.True(r.CabecalhoDetectado);
        Assert.Equal(3, r.Unidades.Count);
        Assert.Empty(r.Rejeitadas);
        Assert.Equal(["AP", "RR", "AC"], r.Unidades.Select(u => u.Uf));
        Assert.All(r.Unidades, u => Assert.Equal(190, u.Produtividade));
    }

    [Fact]
    public async Task Colunas_em_outra_ordem_com_nomes_diferentes()
    {
        var r = await Ler("Município;Estado;Unidade;Técnicos;Quantidade de itens\n" +
                          "campinas;São Paulo;Filial Campinas;3;12.000\n" +
                          "Sao Jose dos Campos;sp;Filial SJC;2;1.500");
        Assert.Equal(2, r.Unidades.Count);
        Assert.Equal("Campinas", r.Unidades[0].Cidade);              // grafia corrigida pelo IBGE
        Assert.Equal("São José dos Campos", r.Unidades[1].Cidade);
        Assert.Equal(12000, r.Unidades[0].QtdeItens);                 // milhar com ponto
        Assert.Equal(3, r.Unidades[0].QtdeTecnicos);
        Assert.Contains(r.Correcoes, c => c.Para == "São José dos Campos");
    }

    [Fact]
    public async Task Uf_embutida_na_cidade_e_classificacao_da_planilha()
    {
        var r = await Ler("Descrição unidade\tCidade\tCód. Classificação Despesas\tQtde de itens local\tQtde técnicos\n" +
                          "Loja 1\tMacapá/AP\tAP - Capital\t440\t2\n" +
                          "Loja 2\tSantana - AP\t\t300\t1");
        Assert.Equal(2, r.Unidades.Count);
        Assert.Equal("AP", r.Unidades[1].Uf);
        Assert.Equal("Santana", r.Unidades[1].Cidade);
        Assert.Equal(TipoLocalidade.Capital, r.Unidades[0].Classificacao);
    }

    [Fact]
    public async Task Linhas_com_problema_nao_travam_as_outras()
    {
        var r = await Ler("Descrição\tUF\tCidade\tQtde itens\tQtde técnicos\n" +
                          "Boa\tRR\tBoa Vista\t440\t2\n" +
                          "Sem UF\tXX\tLugar\t10\t1\n" +
                          "Sem técnicos\tAC\tRio Branco\t50\t\n" +
                          "Cidade errada\tAP\tMacapa City\t10\t1\n" +
                          "Descrição\tUF\tCidade\tQtde itens\tQtde técnicos\n" +
                          "Total\t\t\t500\t3");
        Assert.Equal(2, r.Unidades.Count);
        Assert.Equal(1, r.Unidades[1].QtdeTecnicos);                  // técnicos vazio = padrão
        Assert.Equal(4, r.Rejeitadas.Count);
        Assert.Contains(r.Rejeitadas, x => x.Linha == 3 && x.Motivo.Contains("UF \"XX\""));
        Assert.Contains(r.Rejeitadas, x => x.Linha == 5 && x.Motivo.Contains("IBGE"));
        Assert.Contains(r.Rejeitadas, x => x.Motivo.Contains("cabeçalho"));
        Assert.Contains(r.Rejeitadas, x => x.Motivo.Contains("total"));
    }

    [Fact]
    public async Task Sem_tecnicos_padrao_rejeita_linha()
    {
        var r = await Ler("UF\tQtde itens\tQtde técnicos\nAC\t50\t", new OpcoesImportacao { TecnicosPadrao = null });
        Assert.Empty(r.Unidades);
        Assert.Contains("técnicos", Assert.Single(r.Rejeitadas).Motivo);
    }

    [Theory]
    [InlineData("SP", "SP")]
    [InlineData("sp", "SP")]
    [InlineData("SP- São Paulo", "SP")]
    [InlineData("SP - São Paulo", "SP")]
    [InlineData("São Paulo", "SP")]
    [InlineData("sao paulo", "SP")]
    [InlineData("São Paulo/SP", "SP")]
    [InlineData("Estado de São Paulo", "SP")]
    [InlineData("(MS)", "MS")]
    [InlineData("Mato Grosso do Sul", "MS")]
    [InlineData("Mato Grosso", "MT")]
    [InlineData("Paraná", "PR")]
    [InlineData("Pará", "PA")]
    [InlineData("RJ - Rio de Janeiro", "RJ")]
    [InlineData("Rio Grande do Norte", "RN")]
    [InlineData("35", "SP")]
    [InlineData("XX", null)]
    [InlineData("", null)]
    public void Uf_em_qualquer_formato(string txt, string? esperado) => Assert.Equal(esperado, ImportadorUnidades.ResolverUf(txt));

    [Fact]
    public async Task Linhas_sem_quantidade_sao_ignoradas_sem_erro()
    {
        var r = await Ler("Unidade\tUF\tCidade\tQtde ativos\tTécnicos\n" +
                          "A\tSP- São Paulo\tCampinas\t100\t2\n" +
                          "B\tSão Paulo\tCampinas\t\t2\n" +
                          "C\tSP\tCampinas\t0\t2\n" +
                          "D\tAmapá\tMacapá\t30\t1");
        Assert.Equal(2, r.Unidades.Count);
        Assert.Equal(2, r.IgnoradasSemQuantidade);
        Assert.Empty(r.Rejeitadas);
        Assert.Equal(["SP", "AP"], r.Unidades.Select(u => u.Uf));
    }

    [Fact]
    public async Task Cidade_opcional_usa_capital_ou_interior()
    {
        var r = await Ler("UF\tQtde itens\nSP\t100");
        var u = Assert.Single(r.Unidades);
        Assert.Equal("São Paulo", u.Cidade);
        Assert.Equal(TipoLocalidade.Capital, u.Classificacao);

        r = await Ler("UF\tQtde itens\nSP\t100", new OpcoesImportacao { SemCidade = TipoLocalidade.Interior });
        u = Assert.Single(r.Unidades);
        Assert.Equal("", u.Cidade);
        Assert.Equal(TipoLocalidade.Interior, u.Classificacao);
        Assert.Equal("Unidade 2", u.Descricao);
    }

    [Fact]
    public async Task De_para_manual_e_busca_de_cep()
    {
        // colunas com nomes que o sistema não reconhece: o usuário faz o De-para
        var texto = "Col1\tCol2\tCol3\nLoja X\tAP\t440\nLoja Y\tSP\t10";
        var r = await Ler(texto, new OpcoesImportacao { Mapa = new() { ["descricao"] = 0, ["uf"] = 1, ["itens"] = 2 } },
            cidades => Task.FromResult(cidades.ToDictionary(c => c, c => c.cidade == "Macapá" ? "68900-000" : (string?)null)));
        Assert.Equal(2, r.Unidades.Count);
        Assert.Equal("Loja X", r.Unidades[0].Descricao);
        Assert.Equal("68900-000", r.Unidades[0].Cep);
        Assert.Null(r.Unidades[1].Cep);
        Assert.Equal(1, r.CepsEncontrados);
        Assert.Equal(1, r.CepsNaoEncontrados);
    }

    [Fact]
    public void Analise_sugere_de_para_e_mostra_exemplos()
    {
        var a = ImportadorUnidades.Analisar(ImportadorUnidades.LerTexto("Nome da loja;Estado (UF);Qtd. de ativos;Equipe\nLoja 1;SP;10;2"));
        Assert.True(a.CabecalhoDetectado);
        Assert.Equal(0, a.MapaSugerido["descricao"]);
        Assert.Equal(1, a.MapaSugerido["uf"]);
        Assert.Equal(2, a.MapaSugerido["itens"]);
        Assert.Equal(3, a.MapaSugerido["tecnicos"]);
        Assert.Equal(["SP"], a.Colunas[1].Exemplos);
    }

    [Fact]
    public async Task Sem_cabecalho_usa_ordem_padrao_e_transporte()
    {
        var r = await Ler("Matriz\tSP\tSão Paulo\t01310100\t10000\t4\t200\tAvião + carro alugado");
        var u = Assert.Single(r.Unidades);
        Assert.False(r.CabecalhoDetectado);
        Assert.Equal("01310-100", u.Cep);
        Assert.Equal(200, u.Produtividade);
        Assert.Equal(MeioTransporte.AviaoCarro, u.Transporte);
    }

    [Theory]
    [InlineData("1.234", 1234)]
    [InlineData("1,234", 1234)]
    [InlineData("440", 440)]
    [InlineData("440,0", 440)]
    [InlineData("10 000", 10000)]
    [InlineData("abc", null)]
    public void Numeros(string txt, int? esperado) => Assert.Equal(esperado, ImportadorUnidades.Inteiro(txt));
}
