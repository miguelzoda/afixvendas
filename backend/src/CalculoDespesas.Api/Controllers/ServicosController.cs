using System.Security.Claims;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Localidade;
using CalculoDespesas.Infrastructure.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Comercial")]
[Route("api/v1/servicos")]
public class ServicosController(
    ServicosOrcamentoService servico,
    CnpjService cnpjService,
    AppDbContext db) : ControllerBase
{
    [HttpGet("cnpj/{numero}")]
    public async Task<ActionResult<EmpresaCnpj>> ConsultarCnpj(string numero, CancellationToken ct)
    {
        var empresa = await cnpjService.ConsultarAsync(numero, ct);
        return empresa is null ? NotFound(new { erro = "CNPJ inválido ou não encontrado na Receita Federal." }) : Ok(empresa);
    }

    [HttpGet("referencias")]
    public Task<SnapshotParametrosServicos> Referencias(CancellationToken ct) =>
        servico.ObterReferenciasAsync(ct);

    [HttpPost("calcular")]
    public Task<CalculoServicosResponse> Calcular([FromBody] CalculoServicosRequest req, CancellationToken ct) =>
        servico.CalcularAsync(req, ct);

    [HttpGet("orcamentos")]
    public Task<List<OrcamentoServicoResumoDto>> Listar(
        [FromQuery] string? busca = null,
        [FromQuery] int? ano = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default) =>
        servico.ListarAsync(busca, ano, status, ct);

    [HttpGet("orcamentos/{id:guid}")]
    public async Task<ActionResult<OrcamentoServicoDetalheDto>> Obter(Guid id, CancellationToken ct) =>
        await servico.ObterDetalheAsync(id, ct) is { } ok ? Ok(ok) : NotFound();

    [HttpPost("orcamentos")]
    public async Task<ActionResult<OrcamentoServicoDetalheDto>> Salvar(
        [FromBody] CalculoServicosRequest req,
        [FromQuery] Guid? id,
        CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
        var res = await servico.SalvarAsync(req, id, email, ct);
        return Ok(res);
    }

    [HttpPost("orcamentos/{id:guid}/duplicar")]
    public async Task<ActionResult<OrcamentoServicoDetalheDto>> Duplicar(Guid id, CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
        var res = await servico.DuplicarRevisaoAsync(id, email, ct);
        return res is null ? NotFound() : Ok(res);
    }

    [HttpPost("orcamentos/{id:guid}/solicitar-aprovacao")]
    public async Task<ActionResult<OrcamentoServicoResumoDto>> SolicitarAprovacao(Guid id, CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
        var perfil = User.FindFirstValue(ClaimTypes.Role) ?? "Comercial";
        var res = await servico.SolicitarAprovacaoAsync(id, email, perfil, ct);
        return res is null ? NotFound() : Ok(res);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("orcamentos/{id:guid}/aprovar")]
    public async Task<ActionResult<OrcamentoServicoResumoDto>> Aprovar(Guid id, CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        var res = await servico.AprovarAsync(id, email, ct);
        return res is null ? NotFound() : Ok(res);
    }

    [HttpDelete("orcamentos/{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        var item = await db.OrcamentosServicos.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (item is null) return NotFound();

        bool isAdmin = User.IsInRole("Admin");
        if (!isAdmin && item.Status is StatusOrcamentoServico.Aprovado or StatusOrcamentoServico.EnviadoCompras)
            return Forbid();

        db.OrcamentosServicos.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
