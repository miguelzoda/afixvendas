namespace CalculoDespesas.Domain.Servicos;

public enum EmpresaFaturamento { Patrimonio, SolAdm }
public enum PresetMargem { Desespero, Minimo, Padrao, Desejavel, Alta, Excelente, Top, Personalizada }
public enum TipoServicoComercial { Padrao, Premium, LowCost }
public enum PrazoPagamentoComercial { Ate30, Ate60, Ate90, Mais120 }
public enum RegimeDespesasViagem { Reembolso, InclusasNaNf }
public enum EscopoAvaliacaoCivil { Completa, SomenteVu, Seguros }

public class ValidacaoServicosException(List<string> erros) : Exception(string.Join(" ", erros))
{
    public List<string> Erros { get; } = erros;
}

public record PlacaSelecionadaInput
{
    public string Codigo { get; init; } = "";
    public int Quantidade { get; init; }
    public decimal? ValorUnitarioOverride { get; init; }
    public string? CustomNome { get; init; }
    public string? CustomUnidade { get; init; }
    public decimal? CustomCustoUnitario { get; init; }
}

public record CivilSelecionadaInput
{
    public string Codigo { get; init; } = "";
    public int Quantidade { get; init; } = 1;
    public EscopoAvaliacaoCivil Escopo { get; init; } = EscopoAvaliacaoCivil.Completa;
    public bool Distancia300a500Km { get; init; }
    public decimal? ValorUnitarioOverride { get; init; }
}

public record ItemAdicionalInput
{
    public string Descricao { get; init; } = "";
    public string Unidade { get; init; } = "Serv";
    public decimal Quantidade { get; init; } = 1m;
    public decimal ValorUnitario { get; init; }
}

public record CalculoServicosRequest
{
    public string? Titulo { get; init; }
    public string? Cnpj { get; init; }
    public string? RazaoSocial { get; init; }
    public string? CnaeCodigo { get; init; }
    public string? CnaeDescricao { get; init; }
    public int SetorId { get; init; } = 3;

    // Escopo de frentes
    public int QtdInventario { get; init; }
    public int QtdContabil { get; init; }
    public bool IncluirSaneamento { get; init; } = true;
    public bool IncluirCpcs { get; init; }
    public int QtdAvaliacao { get; init; }
    public int DiasVisitaTecnicaEngenheiro { get; init; }

    // Complexidade operacional (ajusta produtividade/horas, nunca o denominador financeiro)
    public bool TrocaPlacasAntigas { get; init; }
    public bool BaseContabilDesorganizada { get; init; }
    public bool AmbienteRestritoIndustrial { get; init; }
    public decimal PercentualJaEmplaquetado { get; init; }
    public int? ProdutividadeInvOverride { get; init; }
    public int? ProdutividadeCtbOverride { get; init; }
    public int? ProdutividadeAvalOverride { get; init; }
    public int? TecnicosCampoDesejados { get; init; }

    // 4 Seletores Comerciais + Regime de Viagem + Desconto
    public EmpresaFaturamento EmpresaFaturamento { get; init; } = EmpresaFaturamento.Patrimonio;
    public PresetMargem MargemPreset { get; init; } = PresetMargem.Padrao;
    public decimal? MargemPersonalizada { get; init; }
    public int Trimestre { get; init; } = 2;
    public TipoServicoComercial TipoServico { get; init; } = TipoServicoComercial.Padrao;
    public PrazoPagamentoComercial PrazoPagamento { get; init; } = PrazoPagamentoComercial.Ate30;
    public RegimeDespesasViagem RegimeDespesasViagem { get; init; } = RegimeDespesasViagem.Reembolso;
    public decimal DescontoPercentual { get; init; }
    public int? AnoReferencia { get; init; }
    public CalculoDespesas.Domain.Viagem.CalculoViagemV2Request? Viagem { get; init; }

    // Overrides manuais por cargo: chave = "{Etapa}:{CargoCodigo}" (ex.: "Campo:SUP_INV")
    public Dictionary<string, decimal>? HorasPorCargoOverride { get; init; }

    // Blocos opcionais na proposta
    public List<PlacaSelecionadaInput> Placas { get; init; } = [];
    public List<CivilSelecionadaInput> AvaliacoesCivis { get; init; } = [];
    public List<ItemAdicionalInput> ItensAdicionais { get; init; } = [];
}

public record AlocacaoCargoDto(
    string Etapa,
    string CargoCodigo,
    string CargoNome,
    decimal Horas,
    decimal CustoHora,
    decimal CustoTotal,
    bool EditadoManual);

public record EtapaEquipeDto(
    string Etapa,
    string Titulo,
    decimal TotalHoras,
    decimal CustoTotal,
    List<AlocacaoCargoDto> Cargos);

public record ResumoCampoParaViagemDto(
    int TecnicosCampo,
    int DiasUteisCampo,
    decimal ProdutividadeInvEfetiva,
    decimal ProdutividadeCtbEfetiva,
    decimal ProdutividadeAvalEfetiva,
    decimal CustoMoDiarioMedioCampo);

public record ItemPropostaDto(
    string Grupo, // Servico | Placas | Civil | Adicional
    decimal Quantidade,
    string Unidade,
    string Item,
    decimal ValorUnitario,
    decimal DescontoPercentual,
    decimal Total,
    bool AbaixoMinimoCatalogo = false);

public record SemaforoPisoDto(
    string Codigo,
    string Rotulo,
    decimal ValorAtual,
    decimal PisoMinimo,
    bool Aprovado);

public record ResumoComercialDto(
    int PorteReferencia,
    string FaixaDescricao,
    string SetorNome,
    decimal FatorPorte,
    decimal MargemBase,
    decimal MargemEfetiva,
    decimal AdmComPercentual,
    decimal ImpostoPercentual,
    decimal AdicionalTrimestre,
    decimal AdicionalTipoServico,
    decimal AdicionalPrazo,
    decimal FatorV1,
    decimal Divisor,
    decimal CustoMoTotal,
    decimal ValorAdmCom,
    decimal ValorImpostos,
    decimal ValorMargemLiquida,
    decimal PvServicosExato,
    decimal SubtotalServicosArredondado,
    decimal DiferencaArredondamento,
    decimal SubtotalExtras,
    decimal TotalProposta);

public record CalculoServicosResponse(
    ResumoComercialDto ResumoComercial,
    List<EtapaEquipeDto> EtapasEquipe,
    ResumoCampoParaViagemDto ResumoCampoParaViagem,
    List<ItemPropostaDto> ItensProposta,
    List<SemaforoPisoDto> SemaforoPisos,
    List<string> Alertas,
    bool RequerAprovacaoGlauco);
