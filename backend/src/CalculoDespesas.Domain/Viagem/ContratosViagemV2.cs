using CalculoDespesas.Domain.Servicos;

namespace CalculoDespesas.Domain.Viagem;

public enum ModalViagemV2
{
    Automatico,
    BateVoltaCarro,
    CarroBase,
    AviaoCarro,
    AviaoSemCarro,
    Onibus,
}

public enum EstrategiaFds
{
    AutomaticoMaisBarato,
    SempreFicar,
    SempreVoltar,
}

public class ValidacaoViagemV2Exception(List<string> erros) : Exception(string.Join(" ", erros))
{
    public List<string> Erros { get; } = erros;
}

public record UnidadeViagemV2Input
{
    public string Nome { get; init; } = "";
    public string Cidade { get; init; } = "";
    public string Uf { get; init; } = "";
    public int QtdeItens { get; init; }
    public int? QtdeTecnicos { get; init; }
    public int? ProdutividadeOverride { get; init; }
    public ModalViagemV2 ModalOverride { get; init; } = ModalViagemV2.Automatico;
    public decimal? DistanciaKmOverride { get; init; }
    public int QtdeLocais { get; init; } = 1;
    public decimal? HospedagemDiariaOverride { get; init; }
    public decimal? PassagemAereaOverride { get; init; }
    public decimal? LocacaoCarroDiariaOverride { get; init; }
}

public record CalculoViagemV2Request
{
    public string? Titulo { get; init; }
    public string? ClienteNome { get; init; }
    public string? ClienteCnpj { get; init; }
    public int ProdutividadePadrao { get; init; } = 145;
    public decimal CustoMoDiarioTecnico { get; init; } = 320m;
    public EmpresaFaturamento EmpresaFaturamento { get; init; } = EmpresaFaturamento.Patrimonio;
    public RegimeDespesasViagem RegimeFiscal { get; init; } = RegimeDespesasViagem.Reembolso;
    public bool AgruparPolos { get; init; } = true;
    public EstrategiaFds EstrategiaFds { get; init; } = EstrategiaFds.AutomaticoMaisBarato;
    public List<UnidadeViagemV2Input> Unidades { get; init; } = [];
}

public record ComparativoFdsDto(
    int FinaisDeSemana,
    decimal CustoFicar,
    decimal CustoVoltar,
    string OpcaoEscolhida,
    decimal EconomiaFds);

public record OpcaoEquipeViagemDto(
    int Tecnicos,
    int DiasUteis,
    decimal CustoMo,
    decimal CustoViagem,
    decimal CustoTotal,
    bool Selecionada);

public record UnidadeViagemV2Resultado(
    int Indice,
    string Nome,
    string Cidade,
    string Uf,
    string ClassificacaoRegional,
    int QtdeItens,
    int Tecnicos,
    int DiasUteis,
    int DiasDespesa,
    int NoitesHospedagem,
    int Quartos,
    int Carros,
    decimal DistanciaBaseKm,
    string AeroportoIata,
    string AeroportoNome,
    decimal KmAeroporto,
    ModalViagemV2 ModalEfetivo,
    string PapelPolo, // Independente | Sede | Satelite
    string? PoloSedeNome,
    decimal Hospedagem,
    decimal Alimentacao,
    decimal LocacaoCarro,
    decimal DeslocamentoTerrestre,
    decimal PassagemAerea,
    decimal LocomocaoDiaria,
    decimal Outros,
    decimal Subtotal,
    decimal Impostos,
    decimal Total,
    ComparativoFdsDto? ComparativoFds,
    int TecnicosRecomendados,
    List<OpcaoEquipeViagemDto> OpcoesEquipe);

public record ResumoCategoriasViagemDto(
    decimal Hospedagem,
    decimal Alimentacao,
    decimal Aereo,
    decimal VeiculoEDeslocamento,
    decimal Locomocao,
    decimal Outros,
    decimal Subtotal,
    decimal AliquotaImposto,
    decimal Impostos,
    decimal TotalGeral);

public record PontoMapaDto(
    string Nome,
    string Cidade,
    string Uf,
    double Lat,
    double Lon,
    string Modal,
    string PapelPolo,
    string AeroportoIata,
    decimal Total,
    double? AeroportoLat = null,
    double? AeroportoLon = null);

public record ConexaoPoloMapaDto(double SedeLat, double SedeLon, double SatLat, double SatLon, decimal Km);

public record RotaMapaDto(
    string OrigemNome,
    string DestinoNome,
    string Modal,
    string TipoTrajeto,
    bool RotaComprovada,
    decimal DistanciaKm,
    string? AeroportoIata,
    List<double[]> Pontos);

public record MapaViagemDto(
    string BaseNome,
    double BaseLat,
    double BaseLon,
    int RaioBateVoltaKm,
    List<PontoMapaDto> Pontos,
    List<ConexaoPoloMapaDto> ConexoesPolo,
    List<RotaMapaDto>? Rotas = null);

public record CalculoViagemV2Response(
    ResumoCategoriasViagemDto Resumo,
    List<UnidadeViagemV2Resultado> Unidades,
    MapaViagemDto Mapa);
