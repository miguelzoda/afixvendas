using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Localidade;
using CalculoDespesas.Infrastructure.Pesquisa;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace CalculoDespesas.Infrastructure.Servicos;

public class ValidacaoException(List<string> erros) : Exception(string.Join(" ", erros))
{
    public List<string> Erros { get; } = erros;
}

public class EstimativaService(AppDbContext db, PesquisaPrecosService pesquisa, DistanciaService distancias, TimeProvider relogio)
{
    /// <param name="baseProxima">Base com equipe própria a até <c>RaioSemHospedagemKm</c> (ex.: "São Paulo/SP, 32 km") — sem hospedagem.</param>
    private record Prep(int i, UnidadeEntrada u, TipoLocalidade tipo, ParametroRegional reg, int prod, decimal km, string? baseProxima = null,
        PoloInfo? polo = null, string? obsRota = null);

    /// <param name="SedeIndice">Satélite: índice da sede. Sede: o próprio índice.</param>
    /// <param name="Satelites">Só na sede: locais atendidos a partir dela (km por estrada até a sede).</param>
    private record PoloInfo(string Nome, int SedeIndice, string SedeDescricao, decimal KmAteSede, List<(Prep p, decimal km)>? Satelites)
    {
        public bool Satelite => Satelites is null;
    }

    private static readonly System.Globalization.CultureInfo Pt = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Tempo máximo, por cálculo, localizando cidades novas no mapa (Nominatim: 1 por segundo; ficam guardadas).</summary>
    private static readonly TimeSpan OrcamentoMapa = TimeSpan.FromSeconds(60);

    /// <summary>Coordenadas das cidades do cálculo: banco primeiro, mapa online dentro do orçamento de tempo.</summary>
    private sealed class Mapa(DistanciaService distancias, Dictionary<string, Coordenada> guardadas)
    {
        private readonly Stopwatch relogio = Stopwatch.StartNew();
        private readonly HashSet<string> tentadas = [];
        public int SemCoordenada => tentadas.Count(t => !guardadas.ContainsKey(t));

        public async Task<Coordenada?> ObterAsync(string cidade, string uf, CancellationToken ct)
        {
            var k = DistanciaService.ChaveCidade(cidade, uf);
            if (guardadas.TryGetValue(k, out var c)) return c;
            if (!tentadas.Add(k) || relogio.Elapsed > OrcamentoMapa) return null;
            var x = await distancias.CoordenadaAsync(cidade, uf, ct);
            if (x is { } v) guardadas[k] = v;
            return x;
        }
    }

    public async Task<EstimativaResponse> CalcularAsync(EstimativaRequest req, CancellationToken ct)
    {
        var gerais = await db.ParametrosGerais.AsNoTracking().FirstAsync(ct);
        var regionais = await db.ParametrosRegionais.AsNoTracking().ToDictionaryAsync(r => r.Codigo, ct);
        var cab = req.Cabecalho;
        var avisos = new List<string>();

        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        var inicio = cab.DataInicio ?? ProximoDiaUtil(hoje.AddDays(1));
        bool antecedencia = gerais.UsarPassagemAntecedencia && inicio.DayNumber - hoje.DayNumber >= gerais.DiasAntecedenciaPassagem;
        int prodPadrao = cab.ProdutividadePadrao is > 0 ? cab.ProdutividadePadrao.Value : gerais.ProdutividadePadrao;

        // ---- Validação e preparação das unidades ----
        var erros = new List<string>();
        if (req.Unidades.Count == 0) erros.Add("Informe ao menos uma unidade.");
        var preparadas = new List<Prep>();
        for (int i = 0; i < req.Unidades.Count; i++)
        {
            var u = req.Unidades[i];
            var nome = $"Linha {i + 1} ({(string.IsNullOrWhiteSpace(u.Descricao) ? "sem descrição" : u.Descricao)})";
            if (string.IsNullOrWhiteSpace(u.Descricao)) erros.Add($"{nome}: informe a descrição da unidade.");
            if (Localidades.Buscar(u.Uf) is null) { erros.Add($"{nome}: UF \"{u.Uf}\" inválida (use a sigla, ex.: SP)."); continue; }
            if (u.QtdeItens <= 0) erros.Add($"{nome}: quantidade de itens deve ser maior que zero.");
            if (u.QtdeTecnicos <= 0) erros.Add($"{nome}: quantidade de técnicos deve ser maior que zero.");
            if (u.Produtividade is <= 0) erros.Add($"{nome}: produtividade deve ser maior que zero.");

            // cidade é opcional: sem ela vale a classificação escolhida (ou capital) e a capital da UF como referência de preços/distância
            var semCidade = string.IsNullOrWhiteSpace(u.Cidade);
            var tipo = u.Classificacao ?? (semCidade ? TipoLocalidade.Capital : Localidades.Classificar(u.Uf, u.Cidade));
            var codigo = ParametroRegional.MontarCodigo(u.Uf, tipo);
            if (!regionais.TryGetValue(codigo, out var reg)) { erros.Add($"{nome}: classificação \"{codigo}\" não existe nos parâmetros."); continue; }
            if (u.DistanciaKm is < 0) erros.Add($"{nome}: distância inválida.");
            preparadas.Add(new Prep(i, u with { Uf = u.Uf.ToUpperInvariant() }, tipo, reg, u.Produtividade ?? prodPadrao, u.DistanciaKm ?? 0));
        }
        if (cab.PrazoData is { } pd && pd < inicio) erros.Add("A data de prazo é anterior à data de início.");
        if (erros.Count > 0) throw new ValidacaoException(erros);

        // ---- Distância rodoviária (carro alugado / ônibus) ----
        for (int k = 0; k < preparadas.Count; k++)
        {
            var p = preparadas[k];
            if (!MeiosTransporte.PrecisaDistancia(p.u.Transporte) || p.u.DistanciaKm is not null) continue;
            var km = await distancias.RodoviariaKmAsync(gerais.CidadeOrigem, gerais.UfOrigem, CidadeRef(p.u), p.u.Uf, ct);
            if (km is null)
                avisos.Add($"{p.u.Descricao}: não foi possível calcular a distância de {gerais.CidadeOrigem}/{gerais.UfOrigem} — informe os km na unidade.");
            preparadas[k] = p with { km = km ?? 0, u = p.u with { DistanciaKm = km } };
        }

        // ---- Perto das bases (equipe própria): sem hospedagem ----
        await MarcarPertoDasBasesAsync(preparadas, gerais, avisos, ct);

        // ---- Logística: polos (locais próximos com uma hospedagem) e rota de visita ----
        var mapa = new Mapa(distancias, await distancias.CoordenadasGuardadasAsync(ct));
        var logistica = await PlanejarLogisticaAsync(preparadas, cab, gerais, mapa, avisos, ct);

        // ---- Cenário padrão (planilha) — sempre calculado: base de dias e da comparação ----
        CenarioResultado padrao = MontarCenario(ModoCalculo.Padrao, preparadas.Select(p =>
        {
            var precos = Base(p, antecedencia, gerais);
            var obs = ObsTransporte(p, precos);
            if (p.reg.UsaAereo && antecedencia && p.reg.PassagemAereaAntecedencia > 0)
                obs.Add($"Passagem com antecedência (início a {inicio.DayNumber - hoje.DayNumber} dias).");
            return Unidade(p, precos, gerais,
                [new FontePreco("Todos os custos", $"Planilha: {gerais.FonteParametros}")], obs);
        }).ToList());

        CenarioResultado? otimizado = null;
        if (req.Modo != ModoCalculo.Padrao)
        {
            int reaproveitadas;
            (otimizado, reaproveitadas) = await CalcularOtimizadoAsync(preparadas, padrao, cab, gerais, inicio, antecedencia, mapa, avisos, ct);
            if (logistica is not null) logistica = logistica with { PesquisasReaproveitadas = reaproveitadas };
            else if (reaproveitadas > 0)
                logistica = new LogisticaResultado { RaioKm = gerais.RaioProximidadeKm, PesquisasReaproveitadas = reaproveitadas };
        }
        if (logistica is not null) logistica = logistica with { CidadesSemCoordenada = mapa.SemCoordenada };
        if (mapa.SemCoordenada > 0)
            avisos.Add($"{mapa.SemCoordenada} cidade(s) ainda sem localização no mapa ficaram fora dos polos/rota e da vizinhança de pesquisas " +
                       "(o mapa é consultado aos poucos e guardado — calcule de novo para completar).");

        var prazo = AnalisarPrazo(preparadas.Select(p => (p.u, p.prod)).ToList(), cab, inicio, gerais);
        var distribuicao = cab.TecnicosDisponiveis is > 0 ? Distribuir(preparadas.Select(p => (p.u, p.prod)).ToList(), cab, inicio, gerais) : null;

        // ---- Mão de obra e preço de venda ----
        if (cab.CalcularVenda)
        {
            padrao = AplicarVenda(padrao, cab, gerais);
            if (otimizado is not null) otimizado = AplicarVenda(otimizado, cab, gerais);
        }

        return new EstimativaResponse
        {
            Modo = req.Modo,
            Cabecalho = cab with { DataInicio = inicio, ProdutividadePadrao = prodPadrao },
            Prazo = prazo,
            Padrao = req.Modo == ModoCalculo.Otimizado ? null : padrao,
            Otimizado = otimizado,
            Comparativo = req.Modo == ModoCalculo.Comparativo && otimizado is not null ? Comparar(padrao, otimizado) : null,
            Distribuicao = distribuicao,
            Logistica = logistica,
            Avisos = avisos,
            CalculadoEm = DateTime.UtcNow,
        };
    }

    /// <summary>Sugere quantos técnicos ficam em cada local a partir do prazo e/ou do total de técnicos (sem calcular custos).</summary>
    public async Task<DistribuicaoTecnicos> DistribuirAsync(EstimativaRequest req, CancellationToken ct)
    {
        var gerais = await db.ParametrosGerais.AsNoTracking().FirstAsync(ct);
        var cab = req.Cabecalho;
        var erros = new List<string>();
        if (req.Unidades.Count == 0) erros.Add("Informe ao menos uma unidade.");
        if (cab.TecnicosDisponiveis is not > 0 && cab.PrazoDias is not > 0 && cab.PrazoData is null)
            erros.Add("Informe o prazo máximo e/ou o total de técnicos disponíveis.");
        if (erros.Count > 0) throw new ValidacaoException(erros);
        var hoje = DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);
        var inicio = cab.DataInicio ?? ProximoDiaUtil(hoje.AddDays(1));
        int prodPadrao = cab.ProdutividadePadrao is > 0 ? cab.ProdutividadePadrao.Value : gerais.ProdutividadePadrao;
        return Distribuir(req.Unidades.Select(u => (u, u.Produtividade is > 0 ? u.Produtividade.Value : prodPadrao)).ToList(), cab, inicio, gerais);
    }

    public static DistribuicaoTecnicos Distribuir(List<(UnidadeEntrada u, int prod)> unidades, CabecalhoEstimativa cab, DateOnly inicio,
        ParametrosGerais? gerais = null)
    {
        int? prazo = cab.PrazoDias is > 0 ? cab.PrazoDias
            : cab.PrazoData is { } data ? CalculadoraDespesas.DiasUteis(inicio, data) : null;
        var locais = unidades.Select((x, i) => new LocalDistribuicao(
            string.IsNullOrWhiteSpace(x.u.Descricao) ? $"Linha {i + 1}" : x.u.Descricao,
            CalculadoraDespesas.ItensEquivalentes(x.u.QtdeItens, x.prod, x.u.QtdeLocais ?? 1, gerais), x.prod, x.u.QtdeTecnicos)).ToList();
        return DistribuidorTecnicos.Sugerir(locais, prazo, cab.TecnicosDisponiveis, cab.Execucao, cab.ObjetivoDistribuicao);
    }

    /// <summary>Acima disso o cálculo otimizado pesquisa por região (capital/interior da UF) em vez de cidade a cidade.</summary>
    public const int MaxCidadesPesquisa = 15;

    /// <summary>
    /// Marca as unidades a até <see cref="ParametrosGerais.RaioSemHospedagemKm"/> km (rodoviários) de uma base.
    /// Só mede as cidades das UFs das bases (fora delas não há como estar a 60 km); distâncias ficam guardadas.
    /// </summary>
    private async Task MarcarPertoDasBasesAsync(List<Prep> preparadas, ParametrosGerais gerais, List<string> avisos, CancellationToken ct)
    {
        var bases = gerais.Bases();
        if (gerais.RaioSemHospedagemKm <= 0 || bases.Count == 0) return;
        var ufs = bases.Select(b => b.uf).ToHashSet();
        int semDistancia = 0, perto = 0;
        for (int k = 0; k < preparadas.Count; k++)
        {
            var p = preparadas[k];
            if (!ufs.Contains(p.u.Uf)) continue;
            string? melhor = null;
            decimal melhorKm = decimal.MaxValue;
            bool algum = false;
            foreach (var (cidade, uf) in bases.Where(b => b.uf == p.u.Uf))
            {
                var km = await distancias.RodoviariaKmAsync(cidade, uf, CidadeRef(p.u), p.u.Uf, ct);
                if (km is null) continue;
                algum = true;
                if (km < melhorKm) { melhorKm = km.Value; melhor = $"{km:0} km de {cidade}/{uf}"; }
            }
            if (!algum) semDistancia++;
            else if (melhorKm <= gerais.RaioSemHospedagemKm) { preparadas[k] = p with { baseProxima = melhor }; perto++; }
        }
        if (perto > 0)
            avisos.Add($"{perto} unidade(s) a até {gerais.RaioSemHospedagemKm} km de {string.Join(" ou ", bases.Select(b => $"{b.cidade}/{b.uf}"))}: sem hospedagem.");
        if (semDistancia > 0)
            avisos.Add($"{semDistancia} unidade(s) sem distância calculada até a base — mantida a hospedagem.");
    }

    /// <summary>
    /// Polos: locais com hospedagem a até <see cref="ParametrosGerais.RaioProximidadeKm"/> km uns dos outros ficam na hospedagem
    /// do maior (sede) e são feitos em bate-volta — itens somados, respeitando a produtividade diária, e só a sede tem viagem.
    /// Rota: ordem de visita base → sedes/locais → base; no modo sequencial de carro, o deslocamento segue os trechos da rota.
    /// </summary>
    private async Task<LogisticaResultado?> PlanejarLogisticaAsync(List<Prep> preparadas, CabecalhoEstimativa cab, ParametrosGerais gerais,
        Mapa mapa, List<string> avisos, CancellationToken ct)
    {
        if (!cab.AgruparProximos && !cab.OtimizarRota) return null;
        var coords = new Dictionary<int, Coordenada>();
        foreach (var p in preparadas)
            if (p.baseProxima is null && await mapa.ObterAsync(CidadeRef(p.u), p.u.Uf, ct) is { } c) coords[p.i] = c;
        var porIndice = preparadas.ToDictionary(p => p.i);
        var obs = new List<string>();
        var polos = new List<PoloResultado>();

        // ---- Polos ----
        int raio = gerais.RaioProximidadeKm;
        if (cab.AgruparProximos && raio > 0)
        {
            bool TemHospedagem(Prep p) => p.baseProxima is null && p.reg.HospedagemDiariaDuplo > 0 && p.u.HospedagemDiaria is not 0;
            var elegiveis = preparadas.Where(p => TemHospedagem(p) && coords.ContainsKey(p.i))
                .Select(p => (p.i, coords[p.i], p.u.QtdeItens)).ToList();
            foreach (var polo in Logistica.Agrupar(elegiveis, raio))
            {
                var sede = porIndice[polo.Sede];
                var nome = $"Polo {CidadeRef(sede.u)}/{sede.u.Uf}";
                var sats = polo.Satelites.Select(x => (p: porIndice[x.indice], x.km)).ToList();
                porIndice[sede.i] = sede with { polo = new PoloInfo(nome, sede.i, sede.u.Descricao, 0, sats) };
                foreach (var (sp, km) in sats)
                    porIndice[sp.i] = sp with { polo = new PoloInfo(nome, sede.i, sede.u.Descricao, km, null) };

                var (itens, tecnicos, locais) = SomaPolo(sede, sats, gerais);
                polos.Add(new PoloResultado
                {
                    Nome = nome,
                    Sede = Membro(sede, 0),
                    Satelites = sats.Select(x => Membro(x.p, x.km)).ToList(),
                    Itens = itens, Tecnicos = tecnicos,
                    DiasTrabalho = CalculadoraDespesas.DiasComLocais(itens, tecnicos, sede.prod, locais, gerais),
                });
            }
            if (polos.Count > 0)
                avisos.Add($"{polos.Count} polo(s): {polos.Sum(p => p.Satelites.Count)} local(is) a até {raio} km de outro são feitos em bate-volta " +
                           "a partir da mesma hospedagem — sem viagem e hospedagem próprias (veja \"Logística\").");
        }

        // ---- Rota: só quem viaja (fora das bases e não satélite) ----
        RotaResultado? rota = null;
        if (cab.OtimizarRota && await mapa.ObterAsync(gerais.CidadeOrigem, gerais.UfOrigem, ct) is { } origem)
        {
            var paradas = porIndice.Values.Where(p => p.polo is not { Satelite: true } && coords.ContainsKey(p.i))
                .OrderBy(p => p.i).Select(p => (p.i, coords[p.i])).ToList();
            if (paradas.Count >= 2)
            {
                var r = Logistica.Ordenar(origem, paradas);
                var lista = r.Ordem.Select((idx, k) =>
                {
                    var p = porIndice[idx];
                    return new ParadaRota(k + 1, idx, p.u.Descricao, CidadeRef(p.u), p.u.Uf, r.Trechos[k]);
                }).ToList();
                decimal semRota = paradas.Sum(x => 2 * Logistica.KmEstrada(origem, x.Item2));
                bool aplicar = cab.Execucao == ModoExecucao.Sequencial
                               && r.Ordem.All(idx => porIndice[idx].u.Transporte == MeioTransporte.CarroAlugado);
                if (aplicar)
                    for (int k = 0; k < r.Ordem.Count; k++)
                    {
                        // custo do carro = km × 2: cada parada leva metade do trecho de chegada (a última, também a volta)
                        var p = porIndice[r.Ordem[k]];
                        decimal km = r.Trechos[k] / 2 + (k == r.Ordem.Count - 1 ? r.Trechos[^1] / 2 : 0);
                        var de = k == 0 ? $"{gerais.CidadeOrigem}/{gerais.UfOrigem}" : $"{lista[k - 1].Cidade}/{lista[k - 1].Uf}";
                        porIndice[p.i] = p with
                        {
                            km = km, u = p.u with { DistanciaKm = km },
                            obsRota = $"Rota: parada {k + 1} de {r.Ordem.Count}, vindo de {de} ({r.Trechos[k]:N0} km)" +
                                      (k == r.Ordem.Count - 1 ? $"; depois volta à base ({r.Trechos[^1]:N0} km)." : "."),
                        };
                    }
                rota = new RotaResultado
                {
                    Origem = $"{gerais.CidadeOrigem}/{gerais.UfOrigem}", Paradas = lista, KmVolta = r.Trechos[^1], TotalKm = r.TotalKm,
                    KmSemRota = semRota, AplicadaNoCusto = aplicar,
                };
                obs.Add(aplicar
                    ? $"Execução sequencial de carro: o deslocamento segue a rota ({r.TotalKm:N0} km) em vez de ir e voltar da base a cada local ({semRota:N0} km)."
                    : "Rota sugerida para a ordem de visita. O custo de deslocamento só segue a rota na execução sequencial com carro alugado (uma equipe percorrendo os locais).");
            }
        }

        for (int k = 0; k < preparadas.Count; k++) preparadas[k] = porIndice[preparadas[k].i];
        if (polos.Count == 0 && rota is null) return null;
        obs.Add("Distâncias de polos e rota estimadas pelo mapa (linha reta × 1,25).");
        return new LogisticaResultado { RaioKm = raio, Polos = polos, Rota = rota, Observacoes = obs };

        MembroPolo Membro(Prep p, decimal km) => new(p.i, p.u.Descricao, CidadeRef(p.u), p.u.Uf, p.u.QtdeItens, km);
    }

    /// <summary>
    /// Itens (na produtividade da sede), técnicos e locais do polo inteiro. A equipe é a da sede, que absorve os locais próximos
    /// respeitando a produtividade diária; só cresce (até a soma das equipes) se o polo passar dos dias do local mais demorado.
    /// </summary>
    private static (int itens, int tecnicos, int locais) SomaPolo(Prep sede, List<(Prep p, decimal km)> sats, ParametrosGerais g)
    {
        int itens = sede.u.QtdeItens + sats.Sum(x => ItensNaProdutividade(x.p, sede.prod));
        int locais = Math.Max(1, sede.u.QtdeLocais ?? 1) + sats.Sum(x => Math.Max(1, x.p.u.QtdeLocais ?? 1));
        int DiasSozinho(Prep p) => CalculadoraDespesas.DiasComLocais(p.u.QtdeItens, p.u.QtdeTecnicos, p.prod, p.u.QtdeLocais ?? 1, g);
        int limite = Math.Max(DiasSozinho(sede), sats.Max(x => DiasSozinho(x.p)));
        int maximo = sede.u.QtdeTecnicos + sats.Sum(x => x.p.u.QtdeTecnicos);
        int tecnicos = sede.u.QtdeTecnicos;
        while (tecnicos < maximo && CalculadoraDespesas.DiasComLocais(itens, tecnicos, sede.prod, locais, g) > limite) tecnicos++;
        return (itens, tecnicos, locais);
    }

    /// <summary>Converte os itens de um local para a produtividade de outro (mesmo tempo de trabalho).</summary>
    private static int ItensNaProdutividade(Prep p, int prod) =>
        p.prod == prod ? p.u.QtdeItens : (int)Math.Ceiling(p.u.QtdeItens * (decimal)prod / p.prod);

    /// <summary>Cidade usada na pesquisa de preços e na distância (sem cidade = capital da UF).</summary>
    private static string CidadeRef(UnidadeEntrada u) =>
        string.IsNullOrWhiteSpace(u.Cidade) ? Localidades.Buscar(u.Uf)!.Capital : u.Cidade.Trim();

    /// <returns>O cenário e quantas pesquisas foram evitadas (cidade vizinha ou satélite de polo).</returns>
    private async Task<(CenarioResultado cenario, int reaproveitadas)> CalcularOtimizadoAsync(
        List<Prep> preparadas,
        CenarioResultado padrao, CabecalhoEstimativa cab, ParametrosGerais gerais, DateOnly inicio, bool antecedencia,
        Mapa mapa, List<string> avisos, CancellationToken ct)
    {
        // Muitas cidades: pesquisa por região (capital / interior de cada UF), como a planilha — no máximo 54 pesquisas
        int cidades = preparadas.Select(p => (Localidades.Normalizar(CidadeRef(p.u)), p.u.Uf)).Distinct().Count();
        bool porRegiao = cidades > MaxCidadesPesquisa;
        string LocalPesquisa(Prep p) => !porRegiao ? CidadeRef(p.u)
            : p.tipo == TipoLocalidade.Capital ? Localidades.Buscar(p.u.Uf)!.Capital : $"interior de {Localidades.Buscar(p.u.Uf)!.Estado}";
        var diasPorIndice = padrao.Unidades.ToDictionary(x => x.Indice, x => x.Resultado.DiasDespesa);

        // Monta as consultas — só pesquisa o que é usado e não veio preenchido no cabeçalho
        var consultas = preparadas.Select(p =>
        {
            if (p.polo is { Satelite: true })  // atendido pela sede: custos e preços vêm dela
                return new ConsultaPrecos(LocalPesquisa(p), p.u.Uf, gerais.CidadeOrigem, gerais.UfOrigem, inicio, 0, false, false, false, false);
            var dias = diasPorIndice[p.i];
            var plan = Base(p, false, gerais);
            return new ConsultaPrecos(LocalPesquisa(p), p.u.Uf, gerais.CidadeOrigem, gerais.UfOrigem, inicio, dias,
                PesquisarPassagem: plan.UsaAereo && cab.ValorPassagemPadrao is null,
                PesquisarHotel: p.reg.HospedagemDiariaDuplo > 0 && p.baseProxima is null && cab.ValorHospedagemPadrao is null,
                PesquisarRefeicao: cab.ValorRefeicaoPadrao is null,
                PesquisarCarro: plan.LocacaoCarroDiaria > 0 && cab.ValorLocacaoCarroPadrao is null,
                // perto da base o ônibus é urbano/metropolitano: não há passagem rodoviária a pesquisar
                PesquisarOnibus: plan.Transporte == MeioTransporte.Onibus && p.baseProxima is null && cab.ValorPassagemOnibusPadrao is null);
        }).ToList();

        var necessarias = consultas.Where(c => c.PesquisarPassagem || c.PesquisarHotel || c.PesquisarRefeicao || c.PesquisarCarro || c.PesquisarOnibus);
        if (porRegiao)
            avisos.Add($"{cidades} cidades diferentes: os preços foram pesquisados por região (capital e interior de cada UF) — " +
                       $"{necessarias.Select(PesquisaPrecosService.Chave).Distinct().Count()} pesquisa(s) em vez de {cidades}, para o cálculo não demorar.");
        int satelites = preparadas.Count(p => p.polo is { Satelite: true });

        // Cidade vizinha (até RaioProximidadeKm) já pesquisada nos últimos 20 dias: hotel, refeição e carro vêm dela
        var vizinhas = porRegiao || cab.ForcarNovaPesquisa || gerais.RaioProximidadeKm <= 0
            ? new Dictionary<string, (PesquisaPrecos r, decimal km)>()
            : await VizinhasAsync(necessarias.DistinctBy(PesquisaPrecosService.Chave).ToList(), gerais.RaioProximidadeKm, mapa, ct);
        // chave da consulta original → consulta enxugada (sem o que veio da vizinha)
        var reduzidas = necessarias.DistinctBy(PesquisaPrecosService.Chave).ToDictionary(PesquisaPrecosService.Chave, c =>
        {
            if (!vizinhas.TryGetValue(PesquisaPrecosService.Chave(c), out var v)) return c;
            return c with
            {
                PesquisarHotel = c.PesquisarHotel && v.r.HotelDiariaDuplo is null,
                PesquisarRefeicao = c.PesquisarRefeicao && v.r.AlmocoMedio is null && v.r.JantarMedio is null,
                PesquisarCarro = c.PesquisarCarro && v.r.LocacaoCarroDiaria is null,
            };
        });
        var buscadas = await pesquisa.PesquisarVariasAsync(
            reduzidas.Values.Where(c => c.PesquisarPassagem || c.PesquisarHotel || c.PesquisarRefeicao || c.PesquisarCarro || c.PesquisarOnibus),
            cab.ForcarNovaPesquisa, ct);

        var resultados = new Dictionary<string, PesquisaPrecos>();
        foreach (var (chave, c) in reduzidas)
        {
            buscadas.TryGetValue(PesquisaPrecosService.Chave(c), out var proprio);
            if (!vizinhas.TryGetValue(chave, out var v)) { if (proprio is not null) resultados[chave] = proprio; continue; }
            resultados[chave] = Combinar(proprio, v.r, v.km, c);
        }

        var esgotadas = resultados.Values.Where(r => r.TempoEsgotado).ToList();
        if (esgotadas.Count > 0)
            avisos.Add($"{esgotadas.Count} pesquisa(s) não terminaram em {PesquisaPrecosService.LimiteTotal.TotalMinutes:0} minutos " +
                       $"({string.Join(", ", esgotadas.Take(6).Select(r => $"{r.Cidade}/{r.Uf}"))}{(esgotadas.Count > 6 ? "…" : "")}) e usaram os valores da planilha. " +
                       "Calcule de novo para completar — o que já foi pesquisado fica guardado e não é pago de novo.");
        avisos.AddRange(resultados.Values.Where(r => !r.Sucesso && !r.TempoEsgotado)
            .Select(r => $"{r.Cidade}/{r.Uf}: {r.Observacao}").Distinct().Take(10));

        var unidades = preparadas.Select((p, idx) =>
        {
            var c = consultas[idx];
            resultados.TryGetValue(PesquisaPrecosService.Chave(c), out var r);
            var ok = r is { Sucesso: true };
            var plan = Base(p, antecedencia, gerais);
            var fontes = new List<FontePreco>();
            var obs = new List<string>();
            var origemPlanilha = $"Planilha ({p.reg.Codigo})";

            decimal Escolher(string item, decimal? manual, bool pesquisou, decimal? pesquisado, decimal planilha)
            {
                if (manual is not null) { fontes.Add(new(item, "Valor padrão informado")); return manual.Value; }
                if (pesquisou && ok && pesquisado is not null)
                {
                    var urls = r!.Fontes.Where(f => MesmoItem(f.Item, item)).ToList();
                    fontes.AddRange(urls.Count > 0 ? urls.Select(f => f with { Item = item }) : [new(item, r.Provedor)]);
                    return pesquisado.Value;
                }
                if (pesquisou) obs.Add($"{item}: pesquisa sem resultado — usado valor da planilha.");
                fontes.Add(new(item, origemPlanilha));
                return planilha;
            }

            decimal? refeicaoPesq = ok && r!.AlmocoMedio is not null && r.JantarMedio is not null
                ? r.AlmocoMedio + r.JantarMedio
                : ok && (r!.AlmocoMedio ?? r.JantarMedio) is { } umaRef ? umaRef * 2 : null;

            var precos = plan with
            {
                PassagemAereaPorTecnico = plan.UsaAereo
                    ? Escolher("Passagem aérea", cab.ValorPassagemPadrao, c.PesquisarPassagem, r?.PassagemIdaVolta, plan.PassagemAereaPorTecnico)
                    : 0,
                HospedagemDiariaDuplo = plan.HospedagemDiariaDuplo > 0
                    ? Escolher("Hospedagem", cab.ValorHospedagemPadrao, c.PesquisarHotel, r?.HotelDiariaDuplo, plan.HospedagemDiariaDuplo)
                    : 0,
                AlimentacaoDiariaTecnico = Escolher("Alimentação", cab.ValorRefeicaoPadrao * 2, c.PesquisarRefeicao, refeicaoPesq, plan.AlimentacaoDiariaTecnico),
                LocacaoCarroDiaria = plan.LocacaoCarroDiaria > 0
                    ? Escolher("Locação de carro", cab.ValorLocacaoCarroPadrao, c.PesquisarCarro, r?.LocacaoCarroDiaria, plan.LocacaoCarroDiaria)
                    : 0,
                PassagemOnibusPorTecnico = plan.Transporte == MeioTransporte.Onibus
                    ? Escolher("Passagem de ônibus", cab.ValorPassagemOnibusPadrao, c.PesquisarOnibus, r?.OnibusIdaVolta, plan.PassagemOnibusPorTecnico)
                    : 0,
            };
            obs.AddRange(ObsTransporte(p, precos));
            if (plan.HospedagemDiariaDuplo == 0) obs.Add("Sem hospedagem (equipe local, conforme planilha).");
            if (ok && !string.IsNullOrWhiteSpace(r!.Observacao)) obs.Add(r.Observacao!);
            fontes.Add(new("Locomoção e % outros", origemPlanilha));
            return Unidade(p, precos, gerais, fontes, obs);
        }).ToList();

        if (vizinhas.Count > 0)
            avisos.Add($"{vizinhas.Count} pesquisa(s) reaproveitada(s) de cidade vizinha (até {gerais.RaioProximidadeKm} km) do banco de pesquisas — sem custo de IA.");
        return (MontarCenario(ModoCalculo.Otimizado, unidades), vizinhas.Count + satelites);
    }

    /// <summary>Para cada consulta de cidade sem pesquisa própria guardada, a cidade pesquisada mais próxima dentro do raio.</summary>
    private async Task<Dictionary<string, (PesquisaPrecos r, decimal km)>> VizinhasAsync(List<ConsultaPrecos> consultas, int raioKm,
        Mapa mapa, CancellationToken ct)
    {
        var r = new Dictionary<string, (PesquisaPrecos, decimal)>();
        var recentes = await pesquisa.RecentesAsync(ct);
        if (recentes.Count == 0) return r;
        // vizinha a até 40 km está na mesma UF (ou na divisa): só localiza no mapa as pesquisas dessas UFs
        var ufs = consultas.Select(c => c.Uf.ToUpperInvariant()).ToHashSet();
        var pontos = new List<(PesquisaPrecos p, Coordenada c)>();
        foreach (var p in recentes.Where(x => ufs.Contains(x.Uf.ToUpperInvariant())).DistinctBy(x => DistanciaService.ChaveCidade(x.Cidade, x.Uf)))
            if (await mapa.ObterAsync(p.Cidade, p.Uf, ct) is { } c) pontos.Add((p, c));
        if (pontos.Count == 0) return r;

        foreach (var c in consultas.Where(c => c.PesquisarHotel || c.PesquisarRefeicao || c.PesquisarCarro))
        {
            var k = DistanciaService.ChaveCidade(c.Cidade, c.Uf);
            if (recentes.Any(x => DistanciaService.ChaveCidade(x.Cidade, x.Uf) == k)) continue; // a própria cidade já está no banco
            if (await mapa.ObterAsync(c.Cidade, c.Uf, ct) is not { } aqui) continue;
            var melhor = pontos
                .Where(x => (!c.PesquisarHotel || x.p.HotelDiariaDuplo is not null) && (!c.PesquisarCarro || x.p.LocacaoCarroDiaria is not null)
                            && (!c.PesquisarRefeicao || x.p.AlmocoMedio is not null || x.p.JantarMedio is not null))
                .Select(x => (x.p, km: Logistica.KmEstrada(aqui, x.c)))
                .Where(x => x.km <= raioKm).OrderBy(x => x.km).FirstOrDefault();
            if (melhor.p is not null) r[PesquisaPrecosService.Chave(c)] = (melhor.p, melhor.km);
        }
        return r;
    }

    /// <summary>Junta a pesquisa própria (passagens) com hotel/refeição/carro da cidade vizinha.</summary>
    private static PesquisaPrecos Combinar(PesquisaPrecos? proprio, PesquisaPrecos viz, decimal km, ConsultaPrecos reduzida)
    {
        string origem = $"Banco de pesquisas: {viz.Cidade}/{viz.Uf} ({km:0} km) {viz.Observacao}".Trim();
        var fontesViz = viz.Fontes
            .Where(f => !f.Item.Contains("passag", StringComparison.OrdinalIgnoreCase) && !f.Item.Contains("ônibus", StringComparison.OrdinalIgnoreCase))
            .Select(f => f with { Origem = $"{f.Origem} — {viz.Cidade}/{viz.Uf} ({km:0} km)" }).ToList();
        var baseR = proprio is { Sucesso: true } ? proprio : new PesquisaPrecos
        {
            Cidade = reduzida.Cidade, Uf = reduzida.Uf, Provedor = "Banco de pesquisas", Sucesso = true,
        };
        return baseR with
        {
            HotelDiariaDuplo = reduzida.PesquisarHotel ? baseR.HotelDiariaDuplo : viz.HotelDiariaDuplo,
            AlmocoMedio = reduzida.PesquisarRefeicao ? baseR.AlmocoMedio : viz.AlmocoMedio,
            JantarMedio = reduzida.PesquisarRefeicao ? baseR.JantarMedio : viz.JantarMedio,
            LocacaoCarroDiaria = reduzida.PesquisarCarro ? baseR.LocacaoCarroDiaria : viz.LocacaoCarroDiaria,
            Fontes = [.. baseR.Fontes, .. fontesViz],
            Observacao = string.Join(" ", new[] { proprio?.Observacao, origem }.Where(x => !string.IsNullOrWhiteSpace(x))),
            Sucesso = true,
        };
    }

    private static PrecosUnitarios Base(Prep p, bool antecedencia, ParametrosGerais g) =>
        PrecosUnitarios.DePlanilha(p.reg, antecedencia).ComTransporte(p.u.Transporte, p.km, g);

    private static List<string> ObsTransporte(Prep p, PrecosUnitarios precos)
    {
        var obs = new List<string> { "Transporte: " + MeiosTransporte.Descricao(precos) };
        if (precos.UsaAereo && precos.PassagemAereaPorTecnico == 0)
            obs.Add($"A planilha não tem valor de passagem aérea para {p.reg.Codigo} — informe no cálculo otimizado ou nos parâmetros.");
        if (MeiosTransporte.PrecisaDistancia(precos.Transporte) && precos.DistanciaKm == 0)
            obs.Add("Distância não informada — deslocamento terrestre ficou zerado.");
        return obs;
    }

    private static bool MesmoItem(string itemFonte, string item)
    {
        var f = Localidades.Normalizar(itemFonte);
        bool onibus = f.Contains("onibus") || f.Contains("rodovi") || f.Contains("buser") || f.Contains("clickbus");
        return Localidades.Normalizar(item) switch
        {
            "passagem de onibus" => onibus,
            "passagem aerea" => !onibus && (f.Contains("passag") || f.Contains("aere") || f.Contains("voo")),
            "hospedagem" => f.Contains("hotel") || f.Contains("hosped"),
            "alimentacao" => f.Contains("almoc") || f.Contains("jantar") || f.Contains("refei") || f.Contains("aliment"),
            "locacao de carro" => f.Contains("carro") || f.Contains("loca"),
            _ => false,
        };
    }

    private static UnidadeResultado Unidade(Prep p, PrecosUnitarios precos, ParametrosGerais gerais,
        List<FontePreco> fontes, List<string> obs)
    {
        if (p.baseProxima is not null && precos.HospedagemDiariaDuplo > 0)
        {
            precos = precos with { HospedagemDiariaDuplo = 0 };
            obs.Add($"Sem hospedagem: a {p.baseProxima} (até {gerais.RaioSemHospedagemKm} km de uma base, a equipe volta no mesmo dia).");
            fontes.RemoveAll(f => f.Item == "Hospedagem");
        }
        precos = ValoresDaUnidade(p.u, precos, fontes);
        if (p.obsRota is not null) obs.Add(p.obsRota);

        if (p.polo is { Satelite: true } sat)
        {
            obs.Insert(0, $"{sat.Nome}: feita em bate-volta a partir da hospedagem de \"{sat.SedeDescricao}\" ({sat.KmAteSede:0} km). " +
                          "Itens, dias e despesas estão lançados na sede.");
            var zero = new ResultadoUnidade { Transporte = precos.Transporte, QtdeLocais = Math.Max(1, p.u.QtdeLocais ?? 1) };
            return new UnidadeResultado
            {
                Indice = p.i, Entrada = p.u, Classificacao = p.tipo, CodigoRegional = p.reg.Codigo, ProdutividadeUsada = p.prod,
                Precos = precos, Resultado = zero, Fontes = [], Observacoes = obs, TransporteDescricao = "Bate-volta do polo",
                Memoria = [new("Polo", $"Atendida a partir de \"{sat.SedeDescricao}\" ({sat.KmAteSede:0} km)", "custos na sede")],
                Polo = sat.Nome, AtendidaPeloPolo = true,
            };
        }

        int itens = p.u.QtdeItens, tecnicos = p.u.QtdeTecnicos, locais = p.u.QtdeLocais ?? 1;
        decimal bateVolta = 0;
        var memoriaPolo = new List<LinhaMemoria>();
        if (p.polo is { Satelites: { } sats } sede)
        {
            (itens, tecnicos, locais) = SomaPolo(p, sats, gerais);
            int carros = (int)Math.Ceiling(tecnicos / (decimal)Math.Max(1, gerais.PassageirosPorCarro));
            memoriaPolo.Add(new("Polo", $"{sats.Count + 1} locais na hospedagem desta unidade — {itens:N0} itens, {tecnicos} técnico(s)",
                $"{sede.Nome}"));
            foreach (var (sp, km) in sats)
            {
                int dias = Math.Max(1, (int)Math.Ceiling(ItensNaProdutividade(sp, p.prod) / ((decimal)p.prod * tecnicos)));
                decimal custo = precos.LocacaoCarroDiaria > 0
                    ? dias * 2 * km * gerais.CustoKmCarro * carros
                    : dias * 2 * km * gerais.TarifaOnibusKm * tecnicos;
                bateVolta += custo;
                memoriaPolo.Add(new($"Bate-volta: {sp.u.Descricao}", precos.LocacaoCarroDiaria > 0
                    ? $"{dias} dia(s) × {km:0} km × 2 × {gerais.CustoKmCarro.ToString("C2", Pt)}/km × {carros} carro(s) — {sp.u.QtdeItens:N0} itens"
                    : $"{dias} dia(s) × {km:0} km × 2 × {gerais.TarifaOnibusKm.ToString("C2", Pt)}/km × {tecnicos} técnico(s) — {sp.u.QtdeItens:N0} itens",
                    custo.ToString("C2", Pt)));
            }
            obs.Insert(0, $"{sede.Nome} (sede): inclui {string.Join(", ", sats.Select(x => $"{x.p.u.Descricao} ({x.km:0} km)"))} — " +
                          $"{itens:N0} itens com {tecnicos} técnico(s), mesma hospedagem, bate-volta diário.");
        }

        var r = CalculadoraDespesas.Calcular(itens, tecnicos, p.prod, precos, gerais, locais, p.u.DiasViagem ?? 0, bateVolta);
        return new UnidadeResultado
        {
            Indice = p.i,
            Entrada = p.u,
            Classificacao = p.tipo,
            CodigoRegional = p.reg.Codigo,
            ProdutividadeUsada = p.prod,
            Precos = precos,
            Resultado = r,
            Fontes = fontes,
            Observacoes = obs,
            TransporteDescricao = MeiosTransporte.Descricao(precos),
            Memoria = [.. memoriaPolo, .. MemoriaCalculo.Gerar(itens, tecnicos, p.prod, precos, gerais, r)],
            Polo = p.polo?.Nome,
        };
    }

    /// <summary>Valores informados na própria unidade valem sobre planilha, pesquisa e regra das bases.</summary>
    private static PrecosUnitarios ValoresDaUnidade(UnidadeEntrada u, PrecosUnitarios precos, List<FontePreco> fontes)
    {
        decimal Usar(string item, decimal? valor, decimal atual)
        {
            if (valor is null) return atual;
            fontes.RemoveAll(f => f.Item == item);
            fontes.Add(new(item, "Informado na unidade", Valor: valor));
            return valor.Value;
        }
        return precos with
        {
            HospedagemDiariaDuplo = Usar("Hospedagem", u.HospedagemDiaria, precos.HospedagemDiariaDuplo),
            AlimentacaoDiariaTecnico = Usar("Alimentação", u.AlimentacaoDiaria, precos.AlimentacaoDiariaTecnico),
            LocacaoCarroDiaria = Usar("Locação de carro", u.LocacaoCarroDiaria, precos.LocacaoCarroDiaria),
            LocomocaoDiaria = Usar("Locomoção diária", u.LocomocaoDiaria, precos.LocomocaoDiaria),
            PassagemOnibusPorTecnico = Usar("Passagem de ônibus", u.PassagemOnibusIdaVolta, precos.PassagemOnibusPorTecnico),
        };
    }

    /// <summary>
    /// Mão de obra e preço de venda (modelo da planilha do Glauco):
    /// custo MO = dias de trabalho × técnicos × custo/dia; PV MO = custo × markup, markup = 1 ÷ (1 − impostos − ADM/COM − lucro);
    /// despesas repassadas = subtotal ÷ (1 − impostos); PV = PV MO + despesas repassadas.
    /// </summary>
    public static CenarioResultado AplicarVenda(CenarioResultado c, CabecalhoEstimativa cab, ParametrosGerais g)
    {
        decimal custoDia = cab.CustoMoDia ?? g.CustoMoDia;
        decimal imp = cab.ImpostosVenda ?? g.ImpostosVenda, adm = cab.AdmComVenda ?? g.AdmComVenda, lucro = cab.LucroVenda ?? g.LucroVenda;
        if (imp + adm + lucro >= 1) throw new ValidacaoException(["Impostos + ADM/COM + lucro precisam somar menos de 100%."]);
        decimal markup = 1 / (1 - imp - adm - lucro);
        decimal R(decimal v) => Math.Round(v, 2);

        var unidades = c.Unidades.Select(u =>
        {
            decimal td = u.Resultado.DiasTrabalho * (u.Resultado.Tecnicos > 0 ? u.Resultado.Tecnicos : u.Entrada.QtdeTecnicos);
            decimal mo = R(td * custoDia);
            decimal pvMo = R(mo * markup);
            decimal desp = R(u.Resultado.Subtotal / (1 - imp));
            decimal pv = pvMo + desp;
            int locais = Math.Max(1, u.Resultado.QtdeLocais > 0 ? u.Resultado.QtdeLocais : u.Entrada.QtdeLocais ?? 1);
            int itensUni = u.Resultado.Itens > 0 ? u.Resultado.Itens : u.Entrada.QtdeItens;
            return u with
            {
                Venda = new VendaUnidade
                {
                    TecnicoDias = td, CustoMaoDeObra = mo, PvMaoDeObra = pvMo, DespesasRepassadas = desp, PrecoVenda = pv,
                    PorLocal = u.AtendidaPeloPolo ? 0 : R(pv / locais), PorItem = !u.AtendidaPeloPolo && itensUni > 0 ? Math.Round(pv / itensUni, 4) : 0,
                },
            };
        }).ToList();

        decimal moT = unidades.Sum(u => u.Venda!.CustoMaoDeObra), pvMoT = unidades.Sum(u => u.Venda!.PvMaoDeObra);
        decimal despT = c.Totais.Subtotal, despRep = unidades.Sum(u => u.Venda!.DespesasRepassadas);
        decimal pvT = pvMoT + despRep;
        int locaisT = unidades.Sum(u => Math.Max(1, u.Entrada.QtdeLocais ?? 1)), itensT = unidades.Sum(u => u.Entrada.QtdeItens);
        return c with
        {
            Unidades = unidades,
            Venda = new VendaCenario
            {
                CustoMoDia = custoDia, ImpostosPct = imp, AdmComPct = adm, LucroPct = lucro, Markup = Math.Round(markup, 6),
                TecnicoDias = unidades.Sum(u => u.Venda!.TecnicoDias), CustoMaoDeObra = moT, PvMaoDeObra = pvMoT,
                ImpostosMaoDeObra = R(pvMoT * imp), AdmComMaoDeObra = R(pvMoT * adm), LucroMaoDeObra = R(pvMoT - moT - pvMoT * imp - pvMoT * adm),
                Despesas = despT, ImpostosDespesas = despRep - despT, DespesasRepassadas = despRep, PrecoVenda = pvT,
                Locais = locaisT, Itens = itensT, PorLocal = locaisT > 0 ? R(pvT / locaisT) : 0, PorItem = itensT > 0 ? Math.Round(pvT / itensT, 4) : 0,
            },
        };
    }

    private static CenarioResultado MontarCenario(ModoCalculo modo, List<UnidadeResultado> unidades)
    {
        var rs = unidades.Select(u => u.Resultado).ToList();
        return new CenarioResultado
        {
            Modo = modo,
            Unidades = unidades,
            Totais = new ResultadoUnidade
            {
                DiasTrabalho = rs.Sum(r => r.DiasTrabalho),
                FinaisDeSemana = rs.Sum(r => r.FinaisDeSemana),
                DiasDespesa = rs.Sum(r => r.DiasDespesa),
                DiasViagem = rs.Sum(r => r.DiasViagem),
                NoitesHospedagem = rs.Sum(r => r.NoitesHospedagem),
                Quartos = rs.Sum(r => r.Quartos),
                Hospedagem = rs.Sum(r => r.Hospedagem),
                Alimentacao = rs.Sum(r => r.Alimentacao),
                Carros = rs.Sum(r => r.Carros),
                LocacaoCarro = rs.Sum(r => r.LocacaoCarro),
                LocomocaoDiaria = rs.Sum(r => r.LocomocaoDiaria),
                LocomocaoUnico = rs.Sum(r => r.LocomocaoUnico),
                UsaAereo = rs.Any(r => r.UsaAereo),
                PassagemAerea = rs.Sum(r => r.PassagemAerea),
                DeslocamentoTerrestre = rs.Sum(r => r.DeslocamentoTerrestre),
                DeslocamentoPolo = rs.Sum(r => r.DeslocamentoPolo),
                Outros = rs.Sum(r => r.Outros),
                Subtotal = rs.Sum(r => r.Subtotal),
                Impostos = rs.Sum(r => r.Impostos),
                Total = rs.Sum(r => r.Total),
            },
        };
    }

    public static ComparativoResultado Comparar(CenarioResultado p, CenarioResultado o)
    {
        ItemComparativo Cat(string nome, Func<ResultadoUnidade, decimal> f) => new(nome, f(p.Totais), f(o.Totais));
        return new ComparativoResultado
        {
            PorCategoria =
            [
                Cat("Hospedagem", r => r.Hospedagem),
                Cat("Alimentação", r => r.Alimentacao),
                Cat("Locação de carro", r => r.LocacaoCarro),
                Cat("Locomoção", r => r.LocomocaoDiaria + r.LocomocaoUnico),
                Cat("Passagem aérea", r => r.PassagemAerea),
                Cat("Deslocamento terrestre", r => r.DeslocamentoTerrestre),
                Cat("Outros", r => r.Outros),
                Cat("Impostos", r => r.Impostos),
            ],
            PorUnidade = p.Unidades.Select(u => new ItemComparativo(u.Entrada.Descricao, u.Resultado.Total,
                o.Unidades.First(x => x.Indice == u.Indice).Resultado.Total)).ToList(),
            Total = new ItemComparativo("Total", p.Totais.Total, o.Totais.Total),
        };
    }

    // ---------------- Prazo ----------------

    public static AnalisePrazo AnalisarPrazo(List<(UnidadeEntrada u, int prod)> unidades, CabecalhoEstimativa cab, DateOnly inicio,
        ParametrosGerais? gerais = null)
    {
        int? prazo = cab.PrazoDias is > 0 ? cab.PrazoDias
            : cab.PrazoData is { } data ? CalculadoraDespesas.DiasUteis(inicio, data) : null;

        var dias = unidades.Select(x => CalculadoraDespesas.DiasComLocais(x.u.QtdeItens, x.u.QtdeTecnicos, x.prod, x.u.QtdeLocais ?? 1, gerais)).ToList();
        int necessarios = cab.Execucao == ModoExecucao.Sequencial ? dias.Sum() : dias.DefaultIfEmpty(0).Max();
        var alertas = new List<AlertaPrazo>();

        if (cab.Execucao == ModoExecucao.Mista && unidades.Count > 0)
        {
            var d = Distribuir(unidades, cab with { PrazoDias = prazo, PrazoData = null,
                TecnicosDisponiveis = cab.TecnicosDisponiveis ?? unidades.Max(x => x.u.QtdeTecnicos) }, inicio, gerais);
            necessarios = d.DiasPrevistos;
            if (prazo is { } pm && necessarios > pm)
                alertas.Add(new AlertaPrazo
                {
                    Unidade = "Todas (mista)", Tipo = TipoAlertaPrazo.Atraso, DiasNecessarios = necessarios,
                    Tecnicos = d.TecnicosUsados, TecnicosSugeridos = d.TecnicosNecessariosParaPrazo ?? 0,
                    Mensagem = $"Execução mista com {d.TecnicosUsados} técnico(s) leva {necessarios} dias úteis e o prazo é de {pm}. " +
                               $"Atraso de {necessarios - pm} dia(s). Para cumprir: {d.TecnicosNecessariosParaPrazo} técnico(s).",
                });
        }
        else if (cab.Execucao == ModoExecucao.Paralela)
        {
            for (int i = 0; i < unidades.Count; i++)
            {
                var (u, prod) = unidades[i];
                if (prazo is { } p)
                {
                    int minimo = CalculadoraDespesas.TecnicosMinimos(u.QtdeItens, prod, p);
                    if (dias[i] > p)
                        alertas.Add(new AlertaPrazo
                        {
                            Unidade = u.Descricao, Tipo = TipoAlertaPrazo.Atraso, DiasNecessarios = dias[i],
                            Tecnicos = u.QtdeTecnicos, TecnicosSugeridos = minimo,
                            Mensagem = $"{u.Descricao}: com {u.QtdeTecnicos} técnico(s) são necessários {dias[i]} dias úteis, " +
                                       $"mas o prazo é de {p}. Atraso de {dias[i] - p} dia(s). Para cumprir: {minimo} técnico(s).",
                        });
                    else if (u.QtdeTecnicos > minimo)
                        alertas.Add(new AlertaPrazo
                        {
                            Unidade = u.Descricao, Tipo = TipoAlertaPrazo.EquipeSuperdimensionada, DiasNecessarios = dias[i],
                            Tecnicos = u.QtdeTecnicos, TecnicosSugeridos = minimo,
                            Mensagem = $"{u.Descricao}: {u.QtdeTecnicos} técnicos concluem em {dias[i]} dia(s) úteis; " +
                                       $"{minimo} técnico(s) já cumprem o prazo de {p} dias.",
                        });
                }
                else
                {
                    int umDia = Math.Max(1, (int)Math.Ceiling(u.QtdeItens / (decimal)prod));
                    if (u.QtdeTecnicos > umDia)
                        alertas.Add(new AlertaPrazo
                        {
                            Unidade = u.Descricao, Tipo = TipoAlertaPrazo.EquipeSuperdimensionada, DiasNecessarios = dias[i],
                            Tecnicos = u.QtdeTecnicos, TecnicosSugeridos = umDia,
                            Mensagem = $"{u.Descricao}: {u.QtdeTecnicos} técnicos para {u.QtdeItens} itens — " +
                                       $"{umDia} técnico(s) já concluem em 1 dia.",
                        });
                }
            }
        }
        else if (prazo is { } p && unidades.Count > 0)
        {
            // Mesma equipe percorrendo as unidades: menor equipe uniforme que cabe no prazo
            int equipeAtual = unidades.Max(x => x.u.QtdeTecnicos);
            int? minimo = Enumerable.Range(1, 500).Cast<int?>().FirstOrDefault(k =>
                unidades.Sum(x => CalculadoraDespesas.DiasNecessarios(x.u.QtdeItens, k!.Value, x.prod)) <= p);
            if (necessarios > p)
                alertas.Add(new AlertaPrazo
                {
                    Unidade = "Todas (sequencial)", Tipo = TipoAlertaPrazo.Atraso, DiasNecessarios = necessarios,
                    Tecnicos = equipeAtual, TecnicosSugeridos = minimo ?? 0,
                    Mensagem = $"Execução sequencial leva {necessarios} dias úteis e o prazo é de {p}. Atraso de {necessarios - p} dia(s)." +
                               (minimo is null ? " Prazo inviável mesmo com equipe grande." : $" Equipe sugerida: {minimo} técnico(s) em todas as unidades."),
                });
            else if (minimo is not null && equipeAtual > minimo)
                alertas.Add(new AlertaPrazo
                {
                    Unidade = "Todas (sequencial)", Tipo = TipoAlertaPrazo.EquipeSuperdimensionada, DiasNecessarios = necessarios,
                    Tecnicos = equipeAtual, TecnicosSugeridos = minimo.Value,
                    Mensagem = $"Execução sequencial conclui em {necessarios} dias úteis; uma equipe de {minimo} técnico(s) já cumpre o prazo de {p} dias.",
                });
        }

        var status = alertas.Any(a => a.Tipo == TipoAlertaPrazo.Atraso) ? TipoAlertaPrazo.Atraso
            : alertas.Any(a => a.Tipo == TipoAlertaPrazo.EquipeSuperdimensionada) ? TipoAlertaPrazo.EquipeSuperdimensionada
            : prazo is null ? TipoAlertaPrazo.SemPrazo : TipoAlertaPrazo.Ok;

        return new AnalisePrazo
        {
            PrazoDiasUteis = prazo,
            DataInicio = inicio,
            DataTerminoPrevista = necessarios > 0 ? SomarDiasUteis(inicio, necessarios - 1) : inicio,
            DiasNecessarios = necessarios,
            Execucao = cab.Execucao,
            Status = status,
            Alertas = alertas,
        };
    }

    private static DateOnly ProximoDiaUtil(DateOnly d)
    {
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1);
        return d;
    }

    private static DateOnly SomarDiasUteis(DateOnly inicio, int dias)
    {
        var d = ProximoDiaUtil(inicio);
        while (dias > 0)
        {
            d = d.AddDays(1);
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) dias--;
        }
        return d;
    }
}
