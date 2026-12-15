namespace CalculoDespesas.Domain;

/// <summary>O que priorizar ao distribuir os técnicos disponíveis.</summary>
public enum ObjetivoDistribuicao
{
    /// <summary>Usa todos os técnicos informados para terminar o quanto antes.</summary>
    UsarTodos,
    /// <summary>Cumpre o prazo com o menor número de técnicos (menos passagens/diárias).</summary>
    MinimoParaPrazo,
}

public enum SituacaoDistribuicao
{
    /// <summary>Os técnicos disponíveis cumprem o prazo.</summary>
    Cumpre,
    /// <summary>Não cumpre o prazo: aumentar a equipe ou negociar mais prazo.</summary>
    NaoCumpre,
    /// <summary>Sem prazo informado: apenas a melhor distribuição dos técnicos.</summary>
    SemPrazo,
    /// <summary>Sem técnicos informados: apenas a equipe mínima para o prazo.</summary>
    SemEquipe,
}

public record LinhaDistribuicao
{
    public int Indice { get; init; }
    public string Descricao { get; init; } = "";
    public int Itens { get; init; }
    public int Produtividade { get; init; }
    public int TecnicosAtuais { get; init; }
    public int TecnicosSugeridos { get; init; }
    public int DiasPrevistos { get; init; }
    /// <summary>Menor equipe que conclui o local dentro do prazo (null = sem prazo).</summary>
    public int? MinimoParaPrazo { get; init; }
    /// <summary>Técnico-dias de trabalho do local (itens ÷ produtividade).</summary>
    public decimal TecnicoDias { get; init; }
    /// <summary>Dia útil (1 = primeiro) em que o local começa e termina (execução mista/sequencial).</summary>
    public int? DiaInicio { get; init; }
    public int? DiaFim { get; init; }
    /// <summary>Maior equipe simultânea no local (execução mista).</summary>
    public int? EquipeMaxima { get; init; }
}

public record ComparacaoExecucao(ModoExecucao Execucao, string Nome, int? Dias, bool Cumpre, string Observacao);

public record DistribuicaoTecnicos
{
    public ModoExecucao Execucao { get; init; }
    public ObjetivoDistribuicao Objetivo { get; init; }
    public int? PrazoDiasUteis { get; init; }
    public int? TecnicosDisponiveis { get; init; }
    public int TecnicosUsados { get; init; }
    public int TecnicosSobrando { get; init; }
    /// <summary>Menor equipe total que cumpre o prazo (null = sem prazo ou inviável).</summary>
    public int? TecnicosNecessariosParaPrazo { get; init; }
    /// <summary>Menor prazo possível com os técnicos disponíveis (null = sem equipe ou inviável).</summary>
    public int? PrazoMinimoComDisponiveis { get; init; }
    public int DiasPrevistos { get; init; }
    public decimal TecnicoDiasTotal { get; init; }
    public SituacaoDistribuicao Situacao { get; init; }
    public List<LinhaDistribuicao> Linhas { get; init; } = [];
    /// <summary>Resumo e ações recomendadas (aumentar equipe / negociar prazo / técnicos sobrando).</summary>
    public List<string> Recomendacoes { get; init; } = [];
    /// <summary>Recomendação de outro modo de execução, quando ele é melhor.</summary>
    public string? Alternativa { get; init; }
    /// <summary>Duração com os técnicos disponíveis em cada modo de execução.</summary>
    public List<ComparacaoExecucao> Comparacao { get; init; } = [];
    /// <summary>Remanejamentos da execução mista ("dia 4: 2 técnicos de A → B").</summary>
    public List<string> Movimentos { get; init; } = [];
}

public record LocalDistribuicao(string Descricao, int Itens, int Produtividade, int TecnicosAtuais);

/// <summary>
/// Distribui uma equipe total entre os locais conforme a quantidade de itens e a produtividade.
/// Paralela: cada local tem sua equipe fixa e todos trabalham ao mesmo tempo — o projeto dura o que durar o local mais demorado.
/// Sequencial: a equipe inteira percorre os locais um após o outro — o projeto dura a soma dos locais.
/// </summary>
public static class DistribuidorTecnicos
{
    private const int LimiteBusca = 100_000;

    public static DistribuicaoTecnicos Sugerir(IReadOnlyList<LocalDistribuicao> locais, int? prazo, int? disponiveis,
        ModoExecucao execucao, ObjetivoDistribuicao objetivo)
    {
        if (prazo is <= 0) prazo = null;
        if (disponiveis is <= 0) disponiveis = null;
        var ativos = locais.Select((l, i) => (l, i)).Where(x => x.l.Itens > 0).ToList();
        var td = locais.Sum(l => TecnicoDias(l));
        if (ativos.Count == 0)
            return new DistribuicaoTecnicos { Execucao = execucao, Objetivo = objetivo, PrazoDiasUteis = prazo, TecnicosDisponiveis = disponiveis,
                Situacao = SituacaoDistribuicao.SemPrazo, Recomendacoes = ["Informe a quantidade de itens das unidades."] };

        var r = execucao switch
        {
            ModoExecucao.Sequencial => Sequencial(locais, prazo, disponiveis, objetivo),
            ModoExecucao.Mista => Mista(locais, prazo, disponiveis, objetivo),
            _ => Paralela(locais, prazo, disponiveis, objetivo),
        };
        var comparacao = Comparar(locais, prazo, disponiveis ?? (r.Situacao == SituacaoDistribuicao.SemEquipe ? r.TecnicosUsados : null));
        var atual = comparacao.FirstOrDefault(c => c.Execucao == execucao);
        var melhor = comparacao.Where(c => c.Dias is not null).OrderBy(c => c.Dias).ThenBy(c => c.Execucao == ModoExecucao.Mista ? 0 : 1).FirstOrDefault();
        string? alternativa = melhor is not null && atual?.Dias is { } da && melhor.Dias < da
            ? $"Execução {melhor.Nome.ToLowerInvariant()} termina antes: {melhor.Dias} dia(s) úteis em vez de {da}." : null;
        return r with { TecnicoDiasTotal = Math.Round(td, 1), Alternativa = alternativa, Comparacao = comparacao };
    }

    // ---------------- paralela ----------------

    private static DistribuicaoTecnicos Paralela(IReadOnlyList<LocalDistribuicao> locais, int? prazo, int? disponiveis, ObjetivoDistribuicao objetivo)
    {
        int n = locais.Count(l => l.Itens > 0);
        int? necessarios = prazo is { } p ? locais.Sum(l => Minimo(l, p)) : null;
        int? prazoMin = disponiveis is { } t && t >= n ? MenorPrazoParalelo(locais, t) : null;
        var rec = new List<string>();
        int[] equipe;
        SituacaoDistribuicao sit;

        if (disponiveis is null)
        {
            // só prazo: equipe mínima de cada local
            equipe = locais.Select(l => Minimo(l, prazo!.Value)).ToArray();
            sit = SituacaoDistribuicao.SemEquipe;
            rec.Add($"Para cumprir {prazo} dias úteis são necessários {necessarios} técnico(s) no total, distribuídos como na tabela.");
        }
        else if (disponiveis < n)
        {
            // menos técnicos que locais: não dá para atender todos ao mesmo tempo
            equipe = locais.Select(l => l.Itens > 0 ? 1 : 0).ToArray();
            sit = prazo is null ? SituacaoDistribuicao.SemPrazo : SituacaoDistribuicao.NaoCumpre;
            rec.Add($"Com {disponiveis} técnico(s) não é possível atender os {n} locais ao mesmo tempo (mínimo 1 por local). " +
                    $"Aumente para pelo menos {Math.Max(n, necessarios ?? n)} técnico(s) ou use a execução sequencial.");
        }
        else
        {
            int alvo = prazo is { } pz && necessarios <= disponiveis && objetivo == ObjetivoDistribuicao.MinimoParaPrazo ? pz : prazoMin!.Value;
            equipe = locais.Select(l => Minimo(l, alvo)).ToArray();
            if (objetivo == ObjetivoDistribuicao.UsarTodos) DistribuirSobra(locais, equipe, disponiveis.Value - equipe.Sum());

            if (prazo is not { } p2) sit = SituacaoDistribuicao.SemPrazo;
            else if (necessarios <= disponiveis) sit = SituacaoDistribuicao.Cumpre;
            else sit = SituacaoDistribuicao.NaoCumpre;

            if (sit == SituacaoDistribuicao.SemPrazo)
                rec.Add($"Com {disponiveis} técnico(s) bem distribuídos o projeto termina em {prazoMin} dia(s) úteis.");
        }

        int dias = locais.Select((l, i) => Dias(l, equipe[i])).DefaultIfEmpty(0).Max();
        Recomendar(rec, sit, prazo, disponiveis, necessarios, prazoMin, dias, equipe.Sum(), "paralela");
        return Montar(locais, equipe, prazo, disponiveis, necessarios, prazoMin, dias, sit, rec, ModoExecucao.Paralela, objetivo);
    }

    /// <summary>Busca binária do menor prazo D em que Σ equipe mínima(D) ≤ técnicos.</summary>
    private static int MenorPrazoParalelo(IReadOnlyList<LocalDistribuicao> locais, int tecnicos)
    {
        int lo = 1, hi = Math.Max(1, locais.Max(l => Dias(l, 1)));
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (locais.Sum(l => Minimo(l, mid)) <= tecnicos) hi = mid; else lo = mid + 1;
        }
        return lo;
    }

    /// <summary>Técnicos que sobram vão para os locais mais demorados enquanto isso encurtar o local.</summary>
    private static void DistribuirSobra(IReadOnlyList<LocalDistribuicao> locais, int[] equipe, int sobra)
    {
        while (sobra > 0)
        {
            int melhor = -1, ganho = 0;
            for (int i = 0; i < locais.Count; i++)
            {
                if (locais[i].Itens <= 0) continue;
                int g = Dias(locais[i], equipe[i]) - Dias(locais[i], equipe[i] + 1);
                // prioriza o local mais demorado; depois o que mais ganha
                if (g > 0 && (melhor < 0 || Dias(locais[i], equipe[i]) > Dias(locais[melhor], equipe[melhor])
                              || (Dias(locais[i], equipe[i]) == Dias(locais[melhor], equipe[melhor]) && g > ganho)))
                { melhor = i; ganho = g; }
            }
            if (melhor < 0) break;
            equipe[melhor]++;
            sobra--;
        }
    }

    // ---------------- sequencial ----------------

    private static DistribuicaoTecnicos Sequencial(IReadOnlyList<LocalDistribuicao> locais, int? prazo, int? disponiveis, ObjetivoDistribuicao objetivo)
    {
        int n = locais.Count(l => l.Itens > 0);
        int? necessarios = prazo is { } p ? MenorEquipeSequencial(locais, p) : null;
        int? prazoMin = disponiveis is { } t ? DiasSequencial(locais, t) : null;
        var rec = new List<string>();
        int equipeUnica;
        SituacaoDistribuicao sit;

        if (disponiveis is null)
        {
            equipeUnica = necessarios ?? 1;
            sit = SituacaoDistribuicao.SemEquipe;
            if (necessarios is null) rec.Add($"Em sequência são necessários ao menos {n} dia(s) úteis (1 por local) — o prazo de {prazo} é inviável.");
            else rec.Add($"Para cumprir {prazo} dias úteis a equipe precisa ter {necessarios} técnico(s), percorrendo os locais em sequência.");
        }
        else
        {
            equipeUnica = prazo is { } pz && necessarios is { } k && k <= disponiveis && objetivo == ObjetivoDistribuicao.MinimoParaPrazo ? k : disponiveis.Value;
            sit = prazo is null ? SituacaoDistribuicao.SemPrazo : necessarios is { } k2 && k2 <= disponiveis ? SituacaoDistribuicao.Cumpre : SituacaoDistribuicao.NaoCumpre;
            if (sit == SituacaoDistribuicao.SemPrazo)
                rec.Add($"Com a equipe de {disponiveis} técnico(s) percorrendo os locais em sequência, o projeto leva {prazoMin} dia(s) úteis.");
        }

        var equipe = locais.Select(l => l.Itens > 0 ? equipeUnica : 0).ToArray();
        int dias = DiasSequencial(locais, equipeUnica);
        Recomendar(rec, sit, prazo, disponiveis, necessarios, prazoMin, dias, equipeUnica, "sequencial");
        return Montar(locais, equipe, prazo, disponiveis, necessarios, prazoMin, dias, sit, rec, ModoExecucao.Sequencial, objetivo, equipeUnica);
    }

    private static int DiasSequencial(IReadOnlyList<LocalDistribuicao> locais, int tecnicos) => locais.Sum(l => Dias(l, tecnicos));

    private static int? MenorEquipeSequencial(IReadOnlyList<LocalDistribuicao> locais, int prazo)
    {
        int maxUtil = Math.Max(1, locais.Max(l => Minimo(l, 1)));
        if (DiasSequencial(locais, maxUtil) > prazo) return null; // nem com equipe enorme (1 dia por local)
        int lo = 1, hi = maxUtil;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (DiasSequencial(locais, mid) <= prazo) hi = mid; else lo = mid + 1;
        }
        return lo;
    }

    // ---------------- textos ----------------

    private static void Recomendar(List<string> rec, SituacaoDistribuicao sit, int? prazo, int? disp, int? necessarios, int? prazoMin,
        int dias, int usados, string modo)
    {
        if (sit == SituacaoDistribuicao.Cumpre)
        {
            rec.Insert(0, $"✔ Cumpre o prazo: {dias} dia(s) úteis de {prazo} (folga de {prazo - dias}).");
            if (disp > necessarios)
                rec.Add($"{necessarios} técnico(s) já bastariam para o prazo — {disp - necessarios} a mais encurtam a execução, mas aumentam passagens e alimentação.");
            if (disp > usados)
                rec.Add($"{disp - usados} técnico(s) não seriam aproveitados (os locais já estão no mínimo de dias possível).");
        }
        else if (sit == SituacaoDistribuicao.NaoCumpre)
        {
            rec.Insert(0, $"✖ Não cumpre o prazo de {prazo} dia(s) úteis com {disp} técnico(s).");
            if (necessarios is { } k)
                rec.Add($"Opção 1 — aumentar a equipe: {k} técnico(s) no total (+{k - disp}).");
            else
                rec.Add($"Opção 1 — aumentar a equipe: não resolve; o prazo é menor que o mínimo possível em execução {modo}.");
            if (prazoMin is { } d)
                rec.Add($"Opção 2 — negociar prazo: {d} dia(s) úteis com os {disp} técnico(s) (+{d - prazo} dia(s)).");
        }
        else if (sit == SituacaoDistribuicao.SemPrazo && disp > usados && modo == "paralela")
            rec.Add($"{disp - usados} técnico(s) não seriam aproveitados (os locais já estão no mínimo de dias possível).");
    }

    private static List<ComparacaoExecucao> Comparar(IReadOnlyList<LocalDistribuicao> locais, int? prazo, int? tecnicos)
    {
        if (tecnicos is not { } t) return [];
        int n = locais.Count(l => l.Itens > 0);
        bool Cumpre(int? d) => d is { } x && (prazo is null || x <= prazo);
        int? par = t >= n ? MenorPrazoParalelo(locais, t) : null;
        int seq = DiasSequencial(locais, t);
        int mis = Simular(locais, t).Dias;
        return
        [
            new(ModoExecucao.Paralela, "Paralela", par, Cumpre(par), par is null ? $"precisa de ao menos {n} técnicos (1 por local)" : "equipe fixa em cada local"),
            new(ModoExecucao.Sequencial, "Sequencial", seq, Cumpre(seq), "a equipe inteira percorre os locais, um após o outro"),
            new(ModoExecucao.Mista, "Mista", mis, Cumpre(mis), "todos começam juntos; quem termina segue para outro local"),
        ];
    }

    // ---------------- mista ----------------

    private static DistribuicaoTecnicos Mista(IReadOnlyList<LocalDistribuicao> locais, int? prazo, int? disponiveis, ObjetivoDistribuicao objetivo)
    {
        int? necessarios = prazo is { } p ? MenorEquipeMista(locais, p) : null;
        int? prazoMin = disponiveis is { } t ? Simular(locais, t).Dias : null;
        var rec = new List<string>();
        SituacaoDistribuicao sit;
        int equipe;
        if (disponiveis is null)
        {
            equipe = necessarios!.Value;
            sit = SituacaoDistribuicao.SemEquipe;
            rec.Add($"Para cumprir {prazo} dias úteis bastam {necessarios} técnico(s), remanejando quem termina para os locais com mais trabalho.");
        }
        else
        {
            equipe = prazo is { } pz && necessarios <= disponiveis && objetivo == ObjetivoDistribuicao.MinimoParaPrazo ? necessarios!.Value : disponiveis.Value;
            sit = prazo is null ? SituacaoDistribuicao.SemPrazo : necessarios <= disponiveis ? SituacaoDistribuicao.Cumpre : SituacaoDistribuicao.NaoCumpre;
            if (sit == SituacaoDistribuicao.SemPrazo)
                rec.Add($"Com {disponiveis} técnico(s), remanejando quem termina, o projeto leva {prazoMin} dia(s) úteis.");
        }

        var sim = Simular(locais, equipe, registrar: true);
        Recomendar(rec, sit, prazo, disponiveis, necessarios, prazoMin, sim.Dias, sim.Usados, "mista");
        var r = Montar(locais, sim.EquipeEfetiva, prazo, disponiveis, necessarios, prazoMin, sim.Dias, sit, rec, ModoExecucao.Mista, objetivo, sim.Usados);
        return r with
        {
            Movimentos = sim.Movimentos,
            Linhas = r.Linhas.Select(l => l with
            {
                DiaInicio = sim.Inicio[l.Indice], DiaFim = sim.Fim[l.Indice], EquipeMaxima = sim.EquipeMaxima[l.Indice] > 0 ? sim.EquipeMaxima[l.Indice] : null,
                DiasPrevistos = sim.Fim[l.Indice] is { } f && sim.Inicio[l.Indice] is { } i ? f - i + 1 : 0,
            }).ToList(),
        };
    }

    private static int MenorEquipeMista(IReadOnlyList<LocalDistribuicao> locais, int prazo)
    {
        int lo = 1, hi = Math.Max(1, locais.Sum(l => Minimo(l, 1)));
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (Simular(locais, mid).Dias <= prazo) hi = mid; else lo = mid + 1;
        }
        return lo;
    }

    private sealed record Simulacao(int Dias, int Usados, int[] EquipeEfetiva, int?[] Inicio, int?[] Fim, int[] EquipeMaxima, List<string> Movimentos);

    /// <summary>
    /// Execução mista, por eventos: no início cada técnico vai para o local que terminaria por último
    /// (o que ainda não começou tem prioridade, pelo maior volume). Quando um local termina, a equipe dele
    /// é remanejada no dia útil seguinte, pela mesma regra. Ninguém sai de um local antes de ele terminar.
    /// </summary>
    private static Simulacao Simular(IReadOnlyList<LocalDistribuicao> locais, int tecnicos, bool registrar = false)
    {
        int n = locais.Count;
        var resto = locais.Select(l => (long)Math.Max(0, l.Itens)).ToArray();
        var prod = locais.Select(l => Math.Max(1, l.Produtividade)).ToArray();
        var equipe = new int[n];
        var maxEquipe = new int[n];
        var inicio = new int?[n];
        var fim = new int?[n];
        var movimentos = new List<string>();
        int livres = Math.Max(0, tecnicos), dia = 0, usadosMax = 0;
        var origem = new List<(int qtd, int local)>(); // equipes liberadas aguardando remanejamento

        void Alocar()
        {
            var destino = new Dictionary<(int de, int para), int>();
            while (livres > 0)
            {
                int melhor = -1;
                double tempoMelhor = -1;
                for (int i = 0; i < n; i++)
                {
                    if (resto[i] <= 0) continue;
                    // não adianta mais gente do que o necessário para terminar em 1 dia
                    if (equipe[i] >= (long)Math.Ceiling(resto[i] / (double)prod[i])) continue;
                    double tempo = equipe[i] == 0 ? double.MaxValue / 2 + resto[i] / (double)prod[i] : resto[i] / (double)(prod[i] * equipe[i]);
                    if (tempo > tempoMelhor) { tempoMelhor = tempo; melhor = i; }
                }
                if (melhor < 0) break;
                equipe[melhor]++;
                livres--;
                inicio[melhor] ??= dia + 1;
                maxEquipe[melhor] = Math.Max(maxEquipe[melhor], equipe[melhor]);
                if (registrar && origem.Count > 0)
                {
                    var (q, de) = origem[0];
                    destino[(de, melhor)] = destino.GetValueOrDefault((de, melhor)) + 1;
                    if (q == 1) origem.RemoveAt(0); else origem[0] = (q - 1, de);
                }
            }
            if (registrar)
                foreach (var ((de, para), q) in destino)
                    if (movimentos.Count < 300)
                        movimentos.Add($"Dia {dia + 1}: {q} técnico(s) de {locais[de].Descricao} → {locais[para].Descricao}");
            origem.Clear();
        }

        Alocar();
        usadosMax = equipe.Sum();
        while (resto.Any(r => r > 0))
        {
            // próximo evento: o local ativo que termina primeiro
            int passo = int.MaxValue;
            for (int i = 0; i < n; i++)
                if (resto[i] > 0 && equipe[i] > 0)
                    passo = Math.Min(passo, (int)Math.Ceiling(resto[i] / (double)(prod[i] * (long)equipe[i])));
            if (passo == int.MaxValue) { dia = 100_000; break; } // sem técnicos
            dia += passo;
            for (int i = 0; i < n; i++)
            {
                if (resto[i] <= 0 || equipe[i] == 0) continue;
                resto[i] -= (long)prod[i] * equipe[i] * passo;
                if (resto[i] <= 0)
                {
                    resto[i] = 0;
                    fim[i] = dia;
                    livres += equipe[i];
                    origem.Add((equipe[i], i));
                    equipe[i] = 0;
                }
            }
            if (resto.Any(r => r > 0)) Alocar();
        }

        // equipe "média" em cada local: o que o cálculo de custos usa (dias no local ≈ itens ÷ (equipe × produtividade))
        var efetiva = new int[n];
        for (int i = 0; i < n; i++)
            if (locais[i].Itens > 0 && inicio[i] is { } a && fim[i] is { } b)
                efetiva[i] = Math.Max(1, (int)Math.Ceiling(locais[i].Itens / (double)prod[i] / (b - a + 1)));
        return new Simulacao(dia, usadosMax, efetiva, inicio, fim, maxEquipe, movimentos);
    }

    private static DistribuicaoTecnicos Montar(IReadOnlyList<LocalDistribuicao> locais, int[] equipe, int? prazo, int? disp, int? necessarios,
        int? prazoMin, int dias, SituacaoDistribuicao sit, List<string> rec, ModoExecucao exec, ObjetivoDistribuicao obj, int? equipeUnica = null)
    {
        int usados = equipeUnica ?? equipe.Sum();
        return new DistribuicaoTecnicos
        {
            Execucao = exec,
            Objetivo = obj,
            PrazoDiasUteis = prazo,
            TecnicosDisponiveis = disp,
            TecnicosUsados = usados,
            TecnicosSobrando = disp is { } t ? Math.Max(0, t - usados) : 0,
            TecnicosNecessariosParaPrazo = necessarios,
            PrazoMinimoComDisponiveis = prazoMin,
            DiasPrevistos = dias,
            Situacao = sit,
            Recomendacoes = rec,
            Linhas = locais.Select((l, i) => new LinhaDistribuicao
            {
                Indice = i,
                Descricao = l.Descricao,
                Itens = l.Itens,
                Produtividade = l.Produtividade,
                TecnicosAtuais = l.TecnicosAtuais,
                TecnicosSugeridos = equipe[i],
                DiasPrevistos = Dias(l, equipe[i]),
                MinimoParaPrazo = prazo is { } p && l.Itens > 0 ? (exec == ModoExecucao.Paralela ? Minimo(l, p) : null) : null,
                TecnicoDias = Math.Round(TecnicoDias(l), 1),
            }).ToList(),
        };
    }

    private static int Dias(LocalDistribuicao l, int tecnicos) =>
        l.Itens <= 0 ? 0 : tecnicos <= 0 ? LimiteBusca : CalculadoraDespesas.DiasNecessarios(l.Itens, tecnicos, Math.Max(1, l.Produtividade));

    private static int Minimo(LocalDistribuicao l, int prazo) =>
        l.Itens <= 0 ? 0 : CalculadoraDespesas.TecnicosMinimos(l.Itens, Math.Max(1, l.Produtividade), prazo);

    private static decimal TecnicoDias(LocalDistribuicao l) => l.Itens <= 0 ? 0 : l.Itens / (decimal)Math.Max(1, l.Produtividade);
}
