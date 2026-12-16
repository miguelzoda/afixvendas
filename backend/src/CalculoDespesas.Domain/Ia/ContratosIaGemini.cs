namespace CalculoDespesas.Domain.Ia;

public class ValidacaoIaException(List<string> erros) : Exception(string.Join(" ", erros))
{
    public List<string> Erros { get; } = erros;
}

public record ModeloGeminiInfo(
    string Id,
    string Nome,
    string Descricao,
    decimal UsdEntradaMTok,
    decimal UsdSaidaMTok,
    decimal UsdGroundingPorRequisicao);

public static class CatalogoGemini
{
    public static readonly IReadOnlyList<ModeloGeminiInfo> Todos =
    [
        new(
            "gemini-2.5-flash",
            "Gemini 2.5 Flash",
            "Padrão econômico e rápido para extração de escopo e cotações com busca web.",
            0.30m,
            2.50m,
            0.035m),
        new(
            "gemini-2.5-pro",
            "Gemini 2.5 Pro",
            "Maior precisão para textos longos, editais ou planilhas complexas.",
            1.25m,
            10.00m,
            0.035m),
    ];

    public static ModeloGeminiInfo? Buscar(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Todos.FirstOrDefault(m => string.Equals(m.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public static decimal CalcularCustoUsd(string? modeloId, long tokensEntrada, long tokensSaida, int buscasWeb)
    {
        var m = Buscar(modeloId) ?? Todos[0];
        decimal custoTokens =
            (Math.Max(0, tokensEntrada) / 1_000_000m) * m.UsdEntradaMTok +
            (Math.Max(0, tokensSaida) / 1_000_000m) * m.UsdSaidaMTok;
        decimal custoGrounding = buscasWeb > 0 ? m.UsdGroundingPorRequisicao : 0m;
        return Math.Round(custoTokens + custoGrounding, 6, MidpointRounding.AwayFromZero);
    }
}

public record FonteWebIaDto(string Titulo, string Url);

public record ConsultaCidadeViagemIa(
    string Cidade,
    string Uf,
    bool IncluirAereo = true,
    bool IncluirHotel = true,
    bool IncluirCarro = true);

public record CotarViagemIaRequest(
    List<ConsultaCidadeViagemIa> Cidades,
    string OrigemCidade = "São Paulo",
    string OrigemUf = "SP",
    bool ForcarNova = false);

public record CotacaoCidadeIaResultado(
    string Cidade,
    string Uf,
    string OrigemDados,
    string? CidadeVizinhaOrigem,
    DateTime? DataCotacao,
    decimal? HospedagemDiariaDuplo,
    decimal? PassagemAerea,
    decimal? LocacaoCarroDiaria,
    List<FonteWebIaDto> Fontes,
    List<string> Alertas,
    bool Sucesso);

public record CotarViagemIaResponse(
    List<CotacaoCidadeIaResultado> Cidades,
    decimal CustoEstimadoUsd,
    decimal GastoMesUsd,
    decimal TetoMensalUsd);

public record ExtrairEscopoIaRequest(string TextoBruto);

public record UnidadeExtraidaIaDto(
    string Nome,
    string CidadeOriginal,
    string UfOriginal,
    string? CidadeIbge,
    string? UfIbge,
    int? CodigoIbge,
    bool CidadeValidadaIbge,
    string? AeroportoIata,
    decimal? KmAeroporto,
    int QtdeItens);

public record EscopoExtraidoIaResponse(
    string? TituloSugerido,
    string? Cnpj,
    string? RazaoSocial,
    string? CnaeCodigo,
    string? CnaeDescricao,
    int? SetorId,
    string? SetorNome,
    int? QtdInventario,
    int? QtdContabil,
    bool? IncluirSaneamento,
    int? QtdAvaliacao,
    bool? TrocaPlacasAntigas,
    bool? BaseContabilDesorganizada,
    bool? AmbienteRestritoIndustrial,
    List<UnidadeExtraidaIaDto> Unidades,
    List<string> Alertas,
    string? ResumoIa,
    decimal CustoEstimadoUsd);

public record StatusGeminiDto(
    bool Configurada,
    string? Origem,
    string? Final,
    DateTime? AtualizadaEm,
    string Modelo,
    decimal TetoMensalUsd,
    decimal GastoMesUsd,
    bool TetoAtingido);

public record ConfigurarGeminiRequest(
    string? Chave,
    string? Modelo,
    decimal? TetoMensalUsd);

public record ResultadoTesteGeminiDto(
    bool Ok,
    string Mensagem,
    long LatenciaMs,
    decimal CustoUsd,
    string Modelo);
