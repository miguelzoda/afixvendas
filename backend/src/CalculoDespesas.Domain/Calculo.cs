namespace CalculoDespesas.Domain;

public enum ModoCalculo { Padrao, Otimizado, Comparativo }
/// <summary>Paralela: equipe fixa por local. Sequencial: a equipe inteira percorre os locais. Mista: todos começam juntos e quem termina segue para outro local.</summary>
public enum ModoExecucao { Paralela, Sequencial, Mista }

/// <summary>Como a equipe chega à unidade. "Planilha" segue a coluna Usa Aéreo + locação da aba de configuração.</summary>
public enum MeioTransporte { Planilha, Aviao, AviaoCarro, CarroAlugado, Onibus }

public static class MeiosTransporte
{
    public static string Nome(MeioTransporte m) => m switch
    {
        MeioTransporte.Aviao => "Avião",
        MeioTransporte.AviaoCarro => "Avião + carro alugado",
        MeioTransporte.CarroAlugado => "Carro alugado",
        MeioTransporte.Onibus => "Ônibus",
        _ => "Automático (regra da planilha)",
    };

    /// <summary>Descrição do transporte efetivamente usado (resolve o modo automático).</summary>
    public static string Descricao(PrecosUnitarios p) => p.Transporte switch
    {
        MeioTransporte.Planilha => p.UsaAereo
            ? "automático — avião + carro alugado no destino (planilha: Usa Aéreo = S)"
            : "automático — sem avião, carro alugado no local (planilha: Usa Aéreo = N)",
        MeioTransporte.Aviao => "avião (sem carro alugado; locomoção local pela diária de locomoção)",
        MeioTransporte.AviaoCarro => "avião + carro alugado no destino",
        MeioTransporte.CarroAlugado => $"carro alugado saindo da base ({p.DistanciaKm:N0} km de ida)",
        MeioTransporte.Onibus => $"ônibus ({p.DistanciaKm:N0} km de ida), sem carro alugado",
        _ => Nome(p.Transporte),
    };

    public static bool PrecisaDistancia(MeioTransporte m) => m is MeioTransporte.CarroAlugado or MeioTransporte.Onibus;
}

/// <summary>Custos unitários usados no cálculo de uma unidade (vindos da planilha ou da pesquisa online).</summary>
public record PrecosUnitarios
{
    public decimal HospedagemDiariaDuplo { get; init; }
    public decimal AlimentacaoDiariaTecnico { get; init; }
    public decimal LocacaoCarroDiaria { get; init; }
    public decimal LocomocaoDiaria { get; init; }
    public decimal LocomocaoUnico { get; init; }
    public bool UsaAereo { get; init; }
    public decimal PassagemAereaPorTecnico { get; init; }
    public decimal PercentualOutros { get; init; }
    public bool TrabalhaFimDeSemana { get; init; }

    public MeioTransporte Transporte { get; init; } = MeioTransporte.Planilha;
    /// <summary>Distância rodoviária (só ida) da cidade-base até a unidade.</summary>
    public decimal DistanciaKm { get; init; }
    public decimal CustoKmCarro { get; init; }
    public decimal PassagemOnibusPorTecnico { get; init; }   // ida+volta

    /// <summary>Ajusta os custos da planilha ao meio de transporte escolhido.</summary>
    public PrecosUnitarios ComTransporte(MeioTransporte t, decimal distanciaKm, ParametrosGerais g) => t switch
    {
        MeioTransporte.Aviao => this with { Transporte = t, UsaAereo = true, LocacaoCarroDiaria = 0 },
        MeioTransporte.AviaoCarro => this with { Transporte = t, UsaAereo = true },
        MeioTransporte.CarroAlugado => this with
        {
            Transporte = t, UsaAereo = false, DistanciaKm = distanciaKm, CustoKmCarro = g.CustoKmCarro,
        },
        MeioTransporte.Onibus => this with
        {
            Transporte = t, UsaAereo = false, LocacaoCarroDiaria = 0, DistanciaKm = distanciaKm,
            PassagemOnibusPorTecnico = Math.Round(distanciaKm * 2 * g.TarifaOnibusKm, 2),
        },
        _ => this with { Transporte = MeioTransporte.Planilha },
    };

    public static PrecosUnitarios DePlanilha(ParametroRegional p, bool usarPassagemAntecedencia) => new()
    {
        HospedagemDiariaDuplo = p.HospedagemDiariaDuplo,
        AlimentacaoDiariaTecnico = p.AlimentacaoDiariaTecnico,
        LocacaoCarroDiaria = p.LocacaoCarroDiaria,
        LocomocaoDiaria = p.LocomocaoDiaria,
        LocomocaoUnico = p.LocomocaoUnico,
        UsaAereo = p.UsaAereo,
        PassagemAereaPorTecnico = usarPassagemAntecedencia && p.PassagemAereaAntecedencia > 0
            ? p.PassagemAereaAntecedencia
            : p.PassagemAerea,
        PercentualOutros = p.PercentualOutros,
        TrabalhaFimDeSemana = p.TrabalhaFimDeSemana,
    };
}

/// <summary>Resultado de uma unidade — mesmas colunas da aba "Estimativa de despesas".</summary>
public record ResultadoUnidade
{
    public int DiasTrabalho { get; init; }            // E
    /// <summary>Itens usados no cálculo (no polo, os de todos os locais).</summary>
    public int Itens { get; init; }
    /// <summary>Técnicos usados no cálculo (no polo, a soma das equipes dos locais).</summary>
    public int Tecnicos { get; init; }
    public int FinaisDeSemana { get; init; }          // G
    public int DiasDespesa { get; init; }             // H
    /// <summary>Dias de viagem fora dos dias de trabalho (já somados em <see cref="DiasDespesa"/>).</summary>
    public int DiasViagem { get; init; }
    /// <summary>Diárias de hotel: dias p/ despesas − 1 quando há viagem (a última viagem é a volta).</summary>
    public int NoitesHospedagem { get; init; }
    public int Quartos { get; init; }                 // I
    public decimal Hospedagem { get; init; }          // J
    public decimal Alimentacao { get; init; }         // K
    public int Carros { get; init; }                  // L
    public decimal LocacaoCarro { get; init; }        // M
    public decimal LocomocaoDiaria { get; init; }     // N
    public decimal LocomocaoUnico { get; init; }      // O
    public bool UsaAereo { get; init; }               // P
    public decimal PassagemAerea { get; init; }       // Q
    public MeioTransporte Transporte { get; init; }
    public decimal DistanciaKm { get; init; }
    /// <summary>Ônibus: passagens; carro alugado: combustível/pedágio da ida e volta.</summary>
    public decimal DeslocamentoTerrestre { get; init; }
    public int QtdeLocais { get; init; } = 1;
    /// <summary>Trocas de local feitas pelos técnicos: locais − técnicos (cada técnico começa num local).</summary>
    public int TrocasLocais { get; init; }
    public decimal HorasDeslocamento { get; init; }
    /// <summary>Custo das trocas de local sem carro alugado (app/ônibus).</summary>
    public decimal DeslocamentoLocais { get; init; }
    /// <summary>Bate-volta diário da hospedagem do polo até os locais próximos.</summary>
    public decimal DeslocamentoPolo { get; init; }
    public decimal Outros { get; init; }              // R
    public decimal Subtotal { get; init; }            // S
    public decimal Impostos { get; init; }            // T
    public decimal Total { get; init; }               // U
}

public static class CalculadoraDespesas
{
    /// <summary>
    /// Reproduz as fórmulas da linha da aba "Estimativa de despesas".
    /// </summary>
    public static ResultadoUnidade Calcular(int qtdeItens, int qtdeTecnicos, int produtividade,
        PrecosUnitarios precos, ParametrosGerais gerais, int qtdeLocais = 1, int diasViagem = 0, decimal deslocamentoPolo = 0)
    {
        if (qtdeTecnicos <= 0) throw new ArgumentException("Quantidade de técnicos deve ser maior que zero.");
        if (produtividade <= 0) throw new ArgumentException("Produtividade deve ser maior que zero.");

        // Vários locais na unidade (ex.: agências): cada troca de local consome tempo e, sem carro, um deslocamento pago
        int locais = Math.Max(1, qtdeLocais);
        int trocas = Trocas(locais, qtdeTecnicos);
        decimal horas = trocas * gerais.TempoTrocaLocalHoras;
        // E = ROUNDUP((itens / produtividade + horas de deslocamento / jornada) / técnicos)
        int dias = DiasComLocais(qtdeItens, qtdeTecnicos, produtividade, locais, gerais);
        // G = IF(ST_FDS="N", 0, ROUNDDOWN(E/5))
        bool contaFds = gerais.FdsComoPlanilhaOriginal || precos.TrabalhaFimDeSemana;
        int fds = contaFds ? dias / 5 : 0;
        // H = E + G*2
        // + dias de viagem fora do trabalho (ex.: ida no domingo); a volta não pernoita
        int viagem = Math.Max(0, diasViagem);
        int diasDespesa = dias + fds * 2 + viagem;
        int noites = viagem > 0 ? diasDespesa - 1 : diasDespesa;
        // I = ROUNDUP(técnicos/2) — quartos duplos
        int quartos = (int)Math.Ceiling(qtdeTecnicos / 2m);
        // L = ROUNDUP(técnicos / passageiros por carro)
        int carros = (int)Math.Ceiling(qtdeTecnicos / (decimal)Math.Max(1, gerais.PassageirosPorCarro));

        decimal hosp = precos.HospedagemDiariaDuplo * noites * quartos;
        decimal alim = precos.AlimentacaoDiariaTecnico * diasDespesa * qtdeTecnicos;
        decimal loc = precos.LocacaoCarroDiaria * diasDespesa * carros;
        decimal locoDia = precos.LocomocaoDiaria * diasDespesa;
        decimal locoUni = precos.LocomocaoUnico;
        decimal aereo = precos.UsaAereo ? precos.PassagemAereaPorTecnico * qtdeTecnicos : 0;
        decimal terrestre = precos.Transporte switch
        {
            MeioTransporte.CarroAlugado => Math.Round(precos.DistanciaKm * 2 * precos.CustoKmCarro * carros, 2),
            MeioTransporte.Onibus => precos.PassagemOnibusPorTecnico * qtdeTecnicos,
            _ => 0,
        };
        decimal deslocLocais = precos.LocacaoCarroDiaria > 0 ? 0 : trocas * gerais.CustoTrocaLocal;
        decimal polo = Math.Round(deslocamentoPolo, 2);
        decimal baseOutros = hosp + alim + loc + locoDia + locoUni + aereo + terrestre + deslocLocais + polo;
        decimal outros = Math.Round(baseOutros * precos.PercentualOutros, 2);
        decimal sub = baseOutros + outros;
        // T = IF(soma impostos="N", 0, S/(1-alíquota) - S)
        decimal imp = gerais.SomaImpostos && gerais.AliquotaImpostos < 1
            ? Math.Round(sub / (1 - gerais.AliquotaImpostos) - sub, 2)
            : 0;

        return new ResultadoUnidade
        {
            DiasTrabalho = dias,
            Itens = qtdeItens,
            Tecnicos = qtdeTecnicos,
            FinaisDeSemana = fds,
            DiasDespesa = diasDespesa,
            DiasViagem = viagem,
            NoitesHospedagem = noites,
            Quartos = quartos,
            Hospedagem = hosp,
            Alimentacao = alim,
            Carros = carros,
            LocacaoCarro = loc,
            LocomocaoDiaria = locoDia,
            LocomocaoUnico = locoUni,
            UsaAereo = precos.UsaAereo,
            PassagemAerea = aereo,
            Transporte = precos.Transporte,
            DistanciaKm = precos.DistanciaKm,
            DeslocamentoTerrestre = terrestre,
            QtdeLocais = locais,
            TrocasLocais = trocas,
            HorasDeslocamento = horas,
            DeslocamentoLocais = deslocLocais,
            DeslocamentoPolo = polo,
            Outros = outros,
            Subtotal = sub,
            Impostos = imp,
            Total = sub + imp,
        };
    }

    public static int Trocas(int locais, int tecnicos) => Math.Max(0, Math.Max(1, locais) - Math.Max(1, tecnicos));

    /// <summary>Dias úteis com o tempo perdido nas trocas de local (locais − técnicos trocas × horas ÷ jornada).</summary>
    public static int DiasComLocais(int itens, int tecnicos, int produtividade, int locais, ParametrosGerais? g)
    {
        if (itens <= 0) return 0;
        decimal jornada = g is { JornadaHoras: > 0 } ? g.JornadaHoras : 8;
        decimal horas = Trocas(locais, tecnicos) * (g?.TempoTrocaLocalHoras ?? 0);
        return (int)Math.Ceiling((itens / (decimal)produtividade + horas / jornada) / Math.Max(1, tecnicos));
    }

    /// <summary>Itens equivalentes ao trabalho + deslocamento (para distribuir técnicos sem saber a equipe).</summary>
    public static int ItensEquivalentes(int itens, int produtividade, int locais, ParametrosGerais? g)
    {
        decimal jornada = g is { JornadaHoras: > 0 } ? g.JornadaHoras : 8;
        decimal horas = Math.Max(0, Math.Max(1, locais) - 1) * (g?.TempoTrocaLocalHoras ?? 0);
        return itens + (int)Math.Ceiling(horas / jornada * produtividade);
    }

    public static int DiasNecessarios(int itens, int tecnicos, int produtividade) =>
        itens <= 0 ? 0 : (int)Math.Ceiling(itens / (decimal)tecnicos / produtividade);

    /// <summary>Menor nº de técnicos que conclui os itens dentro do prazo (dias úteis).</summary>
    public static int TecnicosMinimos(int itens, int produtividade, int prazoDias) =>
        prazoDias <= 0 ? int.MaxValue : Math.Max(1, (int)Math.Ceiling(itens / (decimal)produtividade / prazoDias));

    /// <summary>Dias úteis (seg–sex) entre as datas, inclusive.</summary>
    public static int DiasUteis(DateOnly inicio, DateOnly fim)
    {
        if (fim < inicio) return 0;
        int n = 0;
        for (var d = inicio; d <= fim; d = d.AddDays(1))
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) n++;
        return n;
    }
}
