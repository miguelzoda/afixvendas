using CalculoDespesas.Domain.Crm;

namespace CalculoDespesas.Infrastructure.Crm;

public interface IAfixCrmClient
{
    Task<ResultadoTesteCrmDto> TestarConexaoAsync(CancellationToken ct);
    Task<List<CrmEmpresaDto>> BuscarEmpresasAsync(string? busca, CancellationToken ct);
    Task<List<CrmNegocioDto>> ListarNegociosAsync(string? companyId, CancellationToken ct);
    Task<CrmReferenciasPropostaDto> ObterReferenciasPropostaAsync(string? buscaCatalogo, CancellationToken ct);
    Task<CrmPublicarPropostaResponse> PublicarPropostaAsync(string dealId, CrmPublicarPropostaRequest req, CancellationToken ct);
}
