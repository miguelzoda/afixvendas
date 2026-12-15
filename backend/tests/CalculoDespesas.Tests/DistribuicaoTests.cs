using CalculoDespesas.Domain;

namespace CalculoDespesas.Tests;

public class DistribuicaoTests
{
    // 3 locais com produtividade 100 itens/dia/técnico: 2.000, 1.000 e 300 itens = 20 + 10 + 3 técnico-dias
    private static readonly List<LocalDistribuicao> Locais =
    [
        new("Grande", 2000, 100, 1),
        new("Médio", 1000, 100, 1),
        new("Pequeno", 300, 100, 1),
    ];

    [Fact]
    public void Paralela_distribui_pela_carga_e_cumpre_o_prazo()
    {
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: 5, disponiveis: 8, ModoExecucao.Paralela, ObjetivoDistribuicao.UsarTodos);
        Assert.Equal(SituacaoDistribuicao.Cumpre, d.Situacao);
        Assert.Equal(7, d.TecnicosNecessariosParaPrazo);                  // 4 + 2 + 1
        Assert.Equal([5, 2, 1], d.Linhas.Select(l => l.TecnicosSugeridos)); // o técnico extra vai para o local mais demorado
        Assert.Equal(5, d.DiasPrevistos);
        Assert.Equal(8, d.TecnicosUsados);
    }

    [Fact]
    public void Minimo_para_prazo_usa_so_o_necessario()
    {
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: 5, disponiveis: 20, ModoExecucao.Paralela, ObjetivoDistribuicao.MinimoParaPrazo);
        Assert.Equal([4, 2, 1], d.Linhas.Select(l => l.TecnicosSugeridos));
        Assert.Equal(13, d.TecnicosSobrando);
        Assert.Equal(5, d.DiasPrevistos);
    }

    [Fact]
    public void Faltando_tecnicos_sugere_aumentar_equipe_ou_negociar_prazo()
    {
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: 5, disponiveis: 4, ModoExecucao.Paralela, ObjetivoDistribuicao.UsarTodos);
        Assert.Equal(SituacaoDistribuicao.NaoCumpre, d.Situacao);
        Assert.Equal(7, d.TecnicosNecessariosParaPrazo);
        // 4 técnicos: menor prazo D com ceil(20/D)+ceil(10/D)+ceil(3/D) <= 4 → D = 10 (2+1+1)
        Assert.Equal(10, d.PrazoMinimoComDisponiveis);
        Assert.Equal([2, 1, 1], d.Linhas.Select(l => l.TecnicosSugeridos));
        Assert.Contains(d.Recomendacoes, r => r.Contains("+3"));            // aumentar equipe
        Assert.Contains(d.Recomendacoes, r => r.Contains("+5 dia"));        // negociar prazo
    }

    [Fact]
    public void Menos_tecnicos_que_locais_em_paralelo()
    {
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: 30, disponiveis: 2, ModoExecucao.Paralela, ObjetivoDistribuicao.UsarTodos);
        Assert.Equal(SituacaoDistribuicao.NaoCumpre, d.Situacao);
        Assert.Contains(d.Recomendacoes, r => r.Contains("sequencial"));
        Assert.Contains(d.Comparacao, c => c.Execucao == ModoExecucao.Sequencial && c.Dias == 17);
    }

    [Fact]
    public void Sem_equipe_informa_minimo_para_o_prazo()
    {
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: 10, disponiveis: null, ModoExecucao.Paralela, ObjetivoDistribuicao.UsarTodos);
        Assert.Equal(SituacaoDistribuicao.SemEquipe, d.Situacao);
        Assert.Equal([2, 1, 1], d.Linhas.Select(l => l.TecnicosSugeridos));
        Assert.Equal(4, d.TecnicosNecessariosParaPrazo);
    }

    [Fact]
    public void Sem_prazo_mostra_quando_termina()
    {
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: null, disponiveis: 11, ModoExecucao.Paralela, ObjetivoDistribuicao.UsarTodos);
        Assert.Equal(SituacaoDistribuicao.SemPrazo, d.Situacao);
        Assert.Equal(4, d.PrazoMinimoComDisponiveis);                     // 5 + 3 + 1 = 9 técnicos → 4 dias
        Assert.Equal(4, d.DiasPrevistos);
    }

    [Fact]
    public void Sequencial_equipe_unica_percorre_os_locais()
    {
        // equipe de 5: 4 + 2 + 1 = 7 dias
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: 6, disponiveis: 5, ModoExecucao.Sequencial, ObjetivoDistribuicao.UsarTodos);
        Assert.Equal(7, d.DiasPrevistos);
        Assert.Equal(SituacaoDistribuicao.NaoCumpre, d.Situacao);
        Assert.All(d.Linhas, l => Assert.Equal(5, l.TecnicosSugeridos));
        Assert.Equal(7, d.TecnicosNecessariosParaPrazo);                  // 3 + 2 + 1 = 6 dias
    }

    [Fact]
    public void Mista_remaneja_quem_termina_e_supera_paralela_e_sequencial()
    {
        // 4 técnicos: paralela 10 dias, sequencial 9 dias; mista: o técnico do local pequeno segue para os outros
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: 9, disponiveis: 4, ModoExecucao.Mista, ObjetivoDistribuicao.UsarTodos);
        Assert.Equal(9, d.DiasPrevistos);                                  // limite: 33 técnico-dias ÷ 4 = 8,25 → 9
        Assert.Equal(SituacaoDistribuicao.Cumpre, d.Situacao);
        Assert.NotEmpty(d.Movimentos);
        Assert.Contains(d.Comparacao, c => c.Execucao == ModoExecucao.Paralela && c.Dias == 10);
        Assert.Contains(d.Comparacao, c => c.Execucao == ModoExecucao.Sequencial && c.Dias == 9);
        Assert.All(d.Linhas, l => Assert.True(l.DiaInicio == 1 && l.DiaFim <= 9));
    }

    [Fact]
    public void Mista_recomenda_quando_paralela_e_pior()
    {
        var d = DistribuidorTecnicos.Sugerir(Locais, prazo: 5, disponiveis: 4, ModoExecucao.Paralela, ObjetivoDistribuicao.UsarTodos);
        Assert.Contains("mista", d.Alternativa, StringComparison.OrdinalIgnoreCase);
        var m = DistribuidorTecnicos.Sugerir(Locais, prazo: 5, disponiveis: 4, ModoExecucao.Mista, ObjetivoDistribuicao.UsarTodos);
        Assert.Equal(SituacaoDistribuicao.NaoCumpre, m.Situacao);
        Assert.Equal(7, m.TecnicosNecessariosParaPrazo);                   // 33 ÷ 5 = 6,6 → 7
    }

    [Fact]
    public void Mista_com_muitos_locais_e_rapida()
    {
        var muitos = Enumerable.Range(1, 1000).Select(i => new LocalDistribuicao($"L{i}", 200 + i * 7 % 5000, 190, 0)).ToList();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var d = DistribuidorTecnicos.Sugerir(muitos, prazo: 20, disponiveis: 300, ModoExecucao.Mista, ObjetivoDistribuicao.UsarTodos);
        Assert.True(sw.ElapsedMilliseconds < 3000, $"levou {sw.ElapsedMilliseconds} ms");
        Assert.True(d.DiasPrevistos > 0);
    }
}
