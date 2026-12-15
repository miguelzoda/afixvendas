namespace CalculoDespesas.Domain;

// ===== Entrada =====

public record CabecalhoEstimativa
{
    public string? Titulo { get; init; }                 // ex.: nome do cliente/proposta
    public int? ProdutividadePadrao { get; init; }       // itens/dia por técnico
    /// <summary>Valor por refeição. Diária de alimentação = almoço + jantar = 2 × valor. Vazio = pesquisa online (modo otimizado).</summary>
    public decimal? ValorRefeicaoPadrao { get; init; }
    public int? PrazoDias { get; init; }                 // dias úteis
    public DateOnly? PrazoData { get; init; }
    public DateOnly? DataInicio { get; init; }
    public ModoExecucao Execucao { get; init; } = ModoExecucao.Paralela;

    // Valores-padrão opcionais do modo otimizado (substituem a pesquisa online quando preenchidos)
    public decimal? ValorPassagemPadrao { get; init; }       // ida+volta por técnico
    public decimal? ValorHospedagemPadrao { get; init; }     // diária quarto duplo
    public decimal? ValorLocacaoCarroPadrao { get; init; }   // diária
    public bool ForcarNovaPesquisa { get; init; }
    public decimal? ValorPassagemOnibusPadrao { get; init; }  // ida+volta por técnico

    /// <summary>Total de técnicos disponíveis para o projeto (distribuição sugerida por local).</summary>
    public int? TecnicosDisponiveis { get; init; }
    public ObjetivoDistribuicao ObjetivoDistribuicao { get; init; } = ObjetivoDistribuicao.UsarTodos;

    // ---- Logística ----
    /// <summary>Locais a até RaioProximidadeKm uns dos outros viram um polo: uma hospedagem, itens somados, bate-volta diário.</summary>
    public bool AgruparProximos { get; init; } = true;
    /// <summary>Sugere a ordem de visita (base → locais → base); no modo sequencial de carro, o deslocamento segue a rota.</summary>
    public bool OtimizarRota { get; init; } = true;

    // ---- Mão de obra e preço de venda (vazio = valores da tela de Parâmetros) ----
    public bool CalcularVenda { get; init; } = true;
    public decimal? CustoMoDia { get; init; }
    public decimal? ImpostosVenda { get; init; }
    public decimal? AdmComVenda { get; init; }
    public decimal? LucroVenda { get; init; }
}

public record UnidadeEntrada
{
    public string Descricao { get; init; } = "";
    public string Uf { get; init; } = "";
    public string Cidade { get; init; } = "";
    public string? Cep { get; init; }
    public int QtdeItens { get; init; }
    public int QtdeTecnicos { get; init; }
    public int? Produtividade { get; init; }
    /// <summary>Quantos locais (ex.: agências) a unidade tem na cidade — gera deslocamento entre eles. Vazio = 1.</summary>
    public int? QtdeLocais { get; init; }
    /// <summary>Opcional: força Capital/Interior. Vazio = automático pela cidade.</summary>
    public TipoLocalidade? Classificacao { get; init; }
    public MeioTransporte Transporte { get; init; } = MeioTransporte.Planilha;
    /// <summary>Distância rodoviária só de ida (km). Vazio = calculada automaticamente.</summary>
    public decimal? DistanciaKm { get; init; }

    // ---- Valores informados para esta unidade (substituem planilha e pesquisa) ----
    /// <summary>Dias de viagem fora dos dias de trabalho (ex.: ida no domingo = 1). Somam alimentação, carro e locomoção; hospedagem soma os dias − 1.</summary>
    public int? DiasViagem { get; init; }
    public decimal? HospedagemDiaria { get; init; }      // por quarto duplo
    public decimal? AlimentacaoDiaria { get; init; }     // por técnico
    public decimal? LocacaoCarroDiaria { get; init; }    // por carro
    public decimal? LocomocaoDiaria { get; init; }
    public decimal? PassagemOnibusIdaVolta { get; init; } // por técnico
}

public record EstimativaRequest
{
    public ModoCalculo Modo { get; init; } = ModoCalculo.Padrao;
    public CabecalhoEstimativa Cabecalho { get; init; } = new();
    public List<UnidadeEntrada> Unidades { get; init; } = [];
}

// ===== Saída =====

/// <param name="Valor">Cotação encontrada nessa fonte (a média do item é calculada sobre elas).</param>
public record FontePreco(string Item, string Origem, string? Url = null, decimal? Valor = null);

public record UnidadeResultado
{
    public int Indice { get; init; }
    public UnidadeEntrada Entrada { get; init; } = new();
    public TipoLocalidade Classificacao { get; init; }
    public string CodigoRegional { get; init; } = "";
    public int ProdutividadeUsada { get; init; }
    public PrecosUnitarios Precos { get; init; } = new();
    public ResultadoUnidade Resultado { get; init; } = new();
    public List<FontePreco> Fontes { get; init; } = [];
    public List<string> Observacoes { get; init; } = [];
    public string TransporteDescricao { get; init; } = "";
    public List<LinhaMemoria> Memoria { get; init; } = [];
    public VendaUnidade? Venda { get; init; }
    /// <summary>Polo do qual a unidade faz parte (sede ou satélite), ex.: "Polo Cascavel (sede)".</summary>
    public string? Polo { get; init; }
    /// <summary>Satélite: atendida a partir da hospedagem da sede — custos lançados na sede.</summary>
    public bool AtendidaPeloPolo { get; init; }
}

public record CenarioResultado
{
    public ModoCalculo Modo { get; init; }
    public List<UnidadeResultado> Unidades { get; init; } = [];
    public ResultadoUnidade Totais { get; init; } = new();
    public VendaCenario? Venda { get; init; }
}

/// <summary>Mão de obra e preço de venda de uma unidade (colunas "Cst MO", "PV MO", "Tot. desp c/imp", "Tot. p/ cidade").</summary>
public record VendaUnidade
{
    /// <summary>Dias pagos de técnico na unidade: dias de trabalho × técnicos.</summary>
    public decimal TecnicoDias { get; init; }
    public decimal CustoMaoDeObra { get; init; }
    public decimal PvMaoDeObra { get; init; }
    /// <summary>Despesas de viagem com os impostos de venda: subtotal ÷ (1 − impostos).</summary>
    public decimal DespesasRepassadas { get; init; }
    public decimal PrecoVenda { get; init; }
    public decimal PorLocal { get; init; }
    public decimal PorItem { get; init; }
}

public record VendaCenario
{
    public decimal CustoMoDia { get; init; }
    public decimal ImpostosPct { get; init; }
    public decimal AdmComPct { get; init; }
    public decimal LucroPct { get; init; }
    /// <summary>1 ÷ (1 − impostos − ADM/COM − lucro).</summary>
    public decimal Markup { get; init; }
    public decimal TecnicoDias { get; init; }
    public decimal CustoMaoDeObra { get; init; }
    public decimal PvMaoDeObra { get; init; }
    public decimal ImpostosMaoDeObra { get; init; }
    public decimal AdmComMaoDeObra { get; init; }
    public decimal LucroMaoDeObra { get; init; }
    public decimal Despesas { get; init; }
    public decimal ImpostosDespesas { get; init; }
    public decimal DespesasRepassadas { get; init; }
    public decimal PrecoVenda { get; init; }
    public int Locais { get; init; }
    public int Itens { get; init; }
    public decimal PorLocal { get; init; }
    public decimal PorItem { get; init; }
}

public enum TipoAlertaPrazo { Ok, SemPrazo, Atraso, EquipeSuperdimensionada }

public record AlertaPrazo
{
    public string Unidade { get; init; } = "";
    public TipoAlertaPrazo Tipo { get; init; }
    public int DiasNecessarios { get; init; }
    public int Tecnicos { get; init; }
    public int TecnicosSugeridos { get; init; }
    public string Mensagem { get; init; } = "";
}

public record AnalisePrazo
{
    public int? PrazoDiasUteis { get; init; }
    public DateOnly? DataInicio { get; init; }
    public DateOnly? DataTerminoPrevista { get; init; }
    public int DiasNecessarios { get; init; }
    public ModoExecucao Execucao { get; init; }
    public TipoAlertaPrazo Status { get; init; }
    public List<AlertaPrazo> Alertas { get; init; } = [];
}

public record ItemComparativo(string Item, decimal Padrao, decimal Otimizado)
{
    public decimal Diferenca => Otimizado - Padrao;
    public decimal? Percentual => Padrao == 0 ? null : Math.Round((Otimizado - Padrao) / Padrao * 100, 1);
}

public record ComparativoResultado
{
    public List<ItemComparativo> PorCategoria { get; init; } = [];
    public List<ItemComparativo> PorUnidade { get; init; } = [];
    public ItemComparativo Total { get; init; } = new("Total", 0, 0);
}

public record EstimativaResponse
{
    public Guid? Id { get; init; }
    public ModoCalculo Modo { get; init; }
    public CabecalhoEstimativa Cabecalho { get; init; } = new();
    public AnalisePrazo Prazo { get; init; } = new();
    public CenarioResultado? Padrao { get; init; }
    public CenarioResultado? Otimizado { get; init; }
    public ComparativoResultado? Comparativo { get; init; }
    /// <summary>Distribuição sugerida dos técnicos (quando há total de técnicos ou prazo).</summary>
    public DistribuicaoTecnicos? Distribuicao { get; init; }
    public LogisticaResultado? Logistica { get; init; }
    public List<string> Avisos { get; init; } = [];
    public DateTime CalculadoEm { get; init; } = DateTime.UtcNow;
}

// ===== Pesquisa de preços =====

public record PesquisaPrecos
{
    public string Cidade { get; init; } = "";
    public string Uf { get; init; } = "";
    public decimal? PassagemIdaVolta { get; init; }
    public decimal? OnibusIdaVolta { get; init; }
    public decimal? HotelDiariaDuplo { get; init; }
    public decimal? AlmocoMedio { get; init; }
    public decimal? JantarMedio { get; init; }
    public decimal? LocacaoCarroDiaria { get; init; }
    /// <summary>A pesquisa não terminou dentro do limite de tempo do cálculo.</summary>
    public bool TempoEsgotado { get; init; }
    public List<FontePreco> Fontes { get; init; } = [];
    public string? Observacao { get; init; }
    public string Provedor { get; init; } = "";
    public bool Sucesso { get; init; }
    public string? Modelo { get; init; }
    public long TokensEntrada { get; init; }
    public long TokensSaida { get; init; }
    public long BuscasWeb { get; init; }
    public DateTime PesquisadoEm { get; init; } = DateTime.UtcNow;
}

// ===== Logística (polos e rota) =====

public record MembroPolo(int Indice, string Descricao, string Cidade, string Uf, int Itens, decimal Km);

public record PoloResultado
{
    public string Nome { get; init; } = "";
    public MembroPolo Sede { get; init; } = new(0, "", "", "", 0, 0);
    public List<MembroPolo> Satelites { get; init; } = [];
    public int Itens { get; init; }
    public int Tecnicos { get; init; }
    public int DiasTrabalho { get; init; }
}

public record ParadaRota(int Ordem, int Indice, string Descricao, string Cidade, string Uf, decimal KmTrecho);

public record RotaResultado
{
    public string Origem { get; init; } = "";
    public List<ParadaRota> Paradas { get; init; } = [];
    public decimal KmVolta { get; init; }
    public decimal TotalKm { get; init; }
    /// <summary>Soma das idas e voltas base ↔ cada local (sem rota).</summary>
    public decimal KmSemRota { get; init; }
    /// <summary>A rota foi usada no custo de deslocamento (execução sequencial de carro).</summary>
    public bool AplicadaNoCusto { get; init; }
}

public record LogisticaResultado
{
    public int RaioKm { get; init; }
    public List<PoloResultado> Polos { get; init; } = [];
    public RotaResultado? Rota { get; init; }
    /// <summary>Pesquisas de preço evitadas: reaproveitadas de cidade vizinha ou dispensadas nos satélites.</summary>
    public int PesquisasReaproveitadas { get; init; }
    public int CidadesSemCoordenada { get; init; }
    public List<string> Observacoes { get; init; } = [];
}
