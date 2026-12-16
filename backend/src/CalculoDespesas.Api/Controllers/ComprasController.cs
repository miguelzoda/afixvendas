using System.Security.Claims;
using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Infrastructure.Compras;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalculoDespesas.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/compras")]
public class ComprasController(
    ComprasService compras,
    IIntegracaoDespesasTecnicos integracaoApp) : ControllerBase
{
    [Authorize(Roles = "Admin,Compras")]
    [HttpGet("projetos")]
    public Task<List<ProjetoCompraResumoDto>> ListarProjetos(
        [FromQuery] string? busca,
        [FromQuery] StatusProjetoCompra? status,
        CancellationToken ct) =>
        compras.ListarProjetosAsync(busca, status, ct);

    [Authorize(Roles = "Admin,Compras")]
    [HttpGet("projetos/{id:guid}")]
    public async Task<ActionResult<ProjetoCompraDetalheDto>> ObterProjeto(Guid id, CancellationToken ct) =>
        await compras.ObterDetalheAsync(id, ct) is { } ok ? Ok(ok) : NotFound();

    [Authorize(Roles = "Admin,Comercial,Compras")]
    [HttpPost("projetos")]
    public async Task<ActionResult<ProjetoCompraDetalheDto>> CriarProjeto(
        [FromBody] CriarProjetoCompraRequest req,
        CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
        var perfil = User.FindFirstValue(ClaimTypes.Role) ?? "Comercial";
        var criado = await compras.CriarProjetoAsync(req, email, perfil, ct);
        return Ok(criado);
    }

    [Authorize(Roles = "Admin,Compras")]
    [HttpPatch("projetos/{id:guid}")]
    public async Task<ActionResult<ProjetoCompraDetalheDto>> AtualizarProjeto(
        Guid id,
        [FromBody] AtualizarProjetoCompraRequest req,
        CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
        var perfil = User.FindFirstValue(ClaimTypes.Role) ?? "Compras";
        var atualizado = await compras.AtualizarProjetoAsync(id, req, email, perfil, User.IsInRole("Admin"), ct);
        return atualizado is null ? NotFound() : Ok(atualizado);
    }

    [Authorize(Roles = "Admin,Compras")]
    [HttpPost("projetos/{id:guid}/lancamentos")]
    public async Task<ActionResult<ProjetoCompraDetalheDto>> LancarDespesa(
        Guid id,
        [FromBody] CriarLancamentoCompraRequest req,
        CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
        var detalhe = await compras.LancarDespesaAsync(id, req, email, ct);
        return detalhe is null ? NotFound() : Ok(detalhe);
    }

    [Authorize(Roles = "Admin,Compras")]
    [HttpDelete("projetos/{id:guid}/lancamentos/{lancamentoId:guid}")]
    public async Task<ActionResult<ProjetoCompraDetalheDto>> ExcluirLancamento(
        Guid id,
        Guid lancamentoId,
        CancellationToken ct)
    {
        var detalhe = await compras.ExcluirLancamentoAsync(id, lancamentoId, User.IsInRole("Admin"), ct);
        return detalhe is null ? NotFound() : Ok(detalhe);
    }

    [Authorize(Roles = "Admin,Compras")]
    [HttpPost("projetos/{id:guid}/sincronizar-app")]
    public async Task<ActionResult<ResultadoSyncAppTecnicosDto>> SincronizarApp(Guid id, CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
        var perfil = User.FindFirstValue(ClaimTypes.Role) ?? "Compras";
        var res = await compras.SincronizarAppTecnicosAsync(id, email, perfil, ct);
        return res is null ? NotFound() : Ok(res);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("app-despesas/status")]
    public StatusAppDespesasDto StatusAppDespesas() =>
        new(integracaoApp.Configurada, integracaoApp.Configurada ? "ConnectionStrings:AfixDespesasReadOnly" : "Não configurada");

    [Authorize(Roles = "Admin")]
    [HttpPost("app-despesas/testar")]
    public async Task<ActionResult<object>> TestarAppDespesas(CancellationToken ct)
    {
        var (ok, mensagem) = await integracaoApp.TestarConexaoAsync(ct);
        return Ok(new { ok, mensagem });
    }

    [Authorize(Roles = "Admin,Compras")]
    [HttpGet("dashboard")]
    public Task<DashboardComprasDto> ObterDashboard(
        [FromQuery] StatusProjetoCompra? status,
        [FromQuery] string? cliente,
        [FromQuery] int? meses,
        CancellationToken ct) =>
        compras.ObterDashboardAsync(status, cliente, meses, ct);

    [Authorize(Roles = "Admin,Compras")]
    [HttpGet("projetos/{id:guid}/historico-cliente")]
    public async Task<ActionResult<HistoricoClienteComprasDto>> ObterHistoricoCliente(Guid id, CancellationToken ct) =>
        await compras.ObterHistoricoClienteAsync(id, ct) is { } ok ? Ok(ok) : NotFound();
}
