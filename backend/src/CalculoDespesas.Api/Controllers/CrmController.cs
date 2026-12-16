using System.Security.Claims;
using CalculoDespesas.Domain.Crm;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Crm;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalculoDespesas.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/crm")]
public class CrmController(
    AfixCrmConfigService crmConfig,
    IAfixCrmClient crmClient,
    AuditoriaService auditoria,
    AppDbContext db) : ControllerBase
{
    [Authorize(Roles = "Admin")]
    [HttpGet("config")]
    public StatusCrmConfigDto ObterConfig() => crmConfig.StatusAdmin();

    [Authorize(Roles = "Admin")]
    [HttpPut("config")]
    public async Task<StatusCrmConfigDto> SalvarConfig([FromBody] ConfigurarCrmRequest req, CancellationToken ct)
    {
        var status = await crmConfig.SalvarAsync(db, req, ct);
        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "ConfigurarAfixCrm",
            "Configuracao",
            new { baseUrl = status.BaseUrl, ambiente = status.Ambiente, alterouToken = !string.IsNullOrWhiteSpace(req.Token) },
            ct);
        return status;
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("token")]
    public async Task<StatusCrmConfigDto> RemoverToken(CancellationToken ct)
    {
        await crmConfig.RemoverTokenAsync(db, ct);
        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "RemoverTokenAfixCrm",
            "Configuracao",
            null,
            ct);
        return crmConfig.StatusAdmin();
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("testar")]
    public Task<ResultadoTesteCrmDto> TestarConexao(CancellationToken ct) =>
        crmClient.TestarConexaoAsync(ct);

    [Authorize(Roles = "Admin,Comercial")]
    [HttpGet("status")]
    public StatusCrmPublicoDto StatusPublico() => crmConfig.StatusPublico();

    [Authorize(Roles = "Admin,Comercial")]
    [HttpGet("empresas")]
    public Task<List<CrmEmpresaDto>> BuscarEmpresas([FromQuery] string? busca, CancellationToken ct) =>
        crmClient.BuscarEmpresasAsync(busca, ct);

    [Authorize(Roles = "Admin,Comercial")]
    [HttpGet("negocios")]
    public Task<List<CrmNegocioDto>> ListarNegocios([FromQuery] string? companyId, CancellationToken ct) =>
        crmClient.ListarNegociosAsync(companyId, ct);

    [Authorize(Roles = "Admin,Comercial")]
    [HttpGet("referencias")]
    public Task<CrmReferenciasPropostaDto> ObterReferencias([FromQuery] string? buscaCatalogo, CancellationToken ct) =>
        crmClient.ObterReferenciasPropostaAsync(buscaCatalogo, ct);

    [Authorize(Roles = "Admin,Comercial")]
    [HttpPost("negocios/{dealId}/propostas")]
    public async Task<CrmPublicarPropostaResponse> PublicarProposta(
        string dealId,
        [FromBody] CrmPublicarPropostaRequest req,
        CancellationToken ct)
    {
        var resp = await crmClient.PublicarPropostaAsync(dealId, req, ct);
        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Comercial",
            "PublicarPropostaAfixCrm",
            "AfixCRM",
            new { dealId, resp.ProposalId, resp.Ambiente, req.OrcamentoServicoId, itens = req.Items.Count },
            ct);
        return resp;
    }
}
