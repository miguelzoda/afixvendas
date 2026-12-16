namespace CalculoDespesas.Domain.Crm;

public class ValidacaoCrmException(List<string> erros) : Exception(string.Join(" ", erros))
{
    public List<string> Erros { get; } = erros;
}

public record StatusCrmConfigDto(
    bool Configurada,
    string BaseUrl,
    string Ambiente,
    string? FinalToken,
    DateTime? AtualizadaEm);

public record StatusCrmPublicoDto(
    bool Configurada,
    string Ambiente);

public record ConfigurarCrmRequest(
    string? BaseUrl,
    string? Token,
    string? Ambiente);

public record ResultadoTesteCrmDto(
    bool Ok,
    string Ambiente,
    string Mensagem,
    long LatenciaMs);

public record CrmEmpresaDto(
    string Id,
    string Nome,
    string? Cnpj,
    string? Cidade,
    string? Uf);

public record CrmNegocioDto(
    string Id,
    string Titulo,
    string? Status,
    string? EmpresaId,
    string? EmpresaNome,
    decimal? Valor,
    string? Etapa);

public record CrmOpcaoSimplesDto(
    string Id,
    string Nome,
    decimal? PrecoPadrao = null,
    string? Unidade = null);

public record CrmReferenciasPropostaDto(
    List<CrmOpcaoSimplesDto> Modelos,
    List<CrmOpcaoSimplesDto> FormasPagamento,
    List<CrmOpcaoSimplesDto> Catalogo);

public record CrmItemPropostaInput(
    string CatalogItemId,
    decimal Quantity,
    decimal DiscountPercent,
    decimal UnitPrice,
    int? DurationMonths = null);

public record CrmPublicarPropostaRequest(
    string? ModelId,
    string? PaymentFormId,
    int ValidityDays,
    string? Notes,
    bool GerarLinkPublico,
    bool RegistrarNotaResumo,
    Guid? OrcamentoServicoId,
    List<CrmItemPropostaInput> Items);

public record CrmPublicarPropostaResponse(
    string ProposalId,
    string? LinkPublico,
    string Ambiente,
    string Mensagem);
