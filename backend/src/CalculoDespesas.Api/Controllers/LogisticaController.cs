using System.Security.Claims;
using CalculoDespesas.Domain.Operacoes;
using CalculoDespesas.Infrastructure.Operacoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalculoDespesas.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Compras,Comercial")]
[Route("api/v1/logistica")]
public class LogisticaController(LogisticaService logistica) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<DashboardLogisticaDto> ObterDashboard(
        [FromQuery] int horizonteDias = 30,
        [FromQuery] string? uf = null,
        [FromQuery] StatusAlocacaoLogistica? status = null,
        CancellationToken ct = default) =>
        logistica.ObterDashboardAsync(horizonteDias, uf, status, ct);

    [HttpGet("equipe")]
    public Task<List<TecnicoCapacidadeDto>> ListarEquipe(CancellationToken ct) =>
        logistica.ListarEquipeAsync(ct);

    [HttpPost("equipe")]
    public async Task<ActionResult<TecnicoCapacidadeDto>> CriarTecnico(
        [FromBody] SalvarTecnicoLogisticaRequest req,
        CancellationToken ct)
    {
        try
        {
            var res = await logistica.SalvarTecnicoAsync(null, req, EmailUsuario(), PerfilUsuario(), ct);
            return Ok(res);
        }
        catch (ValidacaoLogisticaException ex)
        {
            return BadRequest(new { erro = ex.Message, detalhes = ex.Erros });
        }
    }

    [HttpPut("equipe/{id:guid}")]
    public async Task<ActionResult<TecnicoCapacidadeDto>> AtualizarTecnico(
        Guid id,
        [FromBody] SalvarTecnicoLogisticaRequest req,
        CancellationToken ct)
    {
        try
        {
            var res = await logistica.SalvarTecnicoAsync(id, req, EmailUsuario(), PerfilUsuario(), ct);
            return res is null ? NotFound() : Ok(res);
        }
        catch (ValidacaoLogisticaException ex)
        {
            return BadRequest(new { erro = ex.Message, detalhes = ex.Erros });
        }
    }

    [HttpDelete("equipe/{id:guid}")]
    public async Task<IActionResult> ExcluirTecnico(Guid id, CancellationToken ct) =>
        await logistica.ExcluirTecnicoAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("alocacoes")]
    public Task<List<AlocacaoLogisticaDto>> ListarAlocacoes(
        [FromQuery] StatusAlocacaoLogistica? status = null,
        [FromQuery] string? busca = null,
        CancellationToken ct = default) =>
        logistica.ListarAlocacoesAsync(status, busca, ct);

    [HttpPost("alocacoes")]
    public async Task<ActionResult<AlocacaoLogisticaDto>> CriarAlocacao(
        [FromBody] SalvarAlocacaoLogisticaRequest req,
        CancellationToken ct)
    {
        try
        {
            var res = await logistica.SalvarAlocacaoAsync(null, req, EmailUsuario(), PerfilUsuario(), ct);
            return Ok(res);
        }
        catch (ValidacaoLogisticaException ex)
        {
            return BadRequest(new { erro = ex.Message, detalhes = ex.Erros });
        }
    }

    [HttpPut("alocacoes/{id:guid}")]
    public async Task<ActionResult<AlocacaoLogisticaDto>> AtualizarAlocacao(
        Guid id,
        [FromBody] SalvarAlocacaoLogisticaRequest req,
        CancellationToken ct)
    {
        try
        {
            var res = await logistica.SalvarAlocacaoAsync(id, req, EmailUsuario(), PerfilUsuario(), ct);
            return res is null ? NotFound() : Ok(res);
        }
        catch (ValidacaoLogisticaException ex)
        {
            return BadRequest(new { erro = ex.Message, detalhes = ex.Erros });
        }
    }

    [HttpPatch("alocacoes/{id:guid}/mover")]
    public async Task<ActionResult<AlocacaoLogisticaDto>> MoverAlocacao(
        Guid id,
        [FromBody] MoverAlocacaoLogisticaRequest req,
        CancellationToken ct)
    {
        try
        {
            var res = await logistica.MoverAlocacaoAsync(id, req, EmailUsuario(), PerfilUsuario(), ct);
            return res is null ? NotFound() : Ok(res);
        }
        catch (ValidacaoLogisticaException ex)
        {
            return BadRequest(new { erro = ex.Message, detalhes = ex.Erros });
        }
    }

    [HttpDelete("alocacoes/{id:guid}")]
    public async Task<IActionResult> ExcluirAlocacao(Guid id, CancellationToken ct) =>
        await logistica.ExcluirAlocacaoAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("requisicoes")]
    public Task<List<RequisicaoCompraLogisticaDto>> ListarRequisicoes(
        [FromQuery] StatusRequisicaoLogistica? status = null,
        [FromQuery] Guid? alocacaoId = null,
        CancellationToken ct = default) =>
        logistica.ListarRequisicoesAsync(status, alocacaoId, ct);

    [HttpPost("requisicoes")]
    public async Task<ActionResult<RequisicaoCompraLogisticaDto>> CriarRequisicao(
        [FromBody] CriarRequisicaoLogisticaRequest req,
        CancellationToken ct)
    {
        try
        {
            var res = await logistica.CriarRequisicaoAsync(req, EmailUsuario(), ct);
            return Ok(res);
        }
        catch (ValidacaoLogisticaException ex)
        {
            return BadRequest(new { erro = ex.Message, detalhes = ex.Erros });
        }
    }

    [HttpPost("requisicoes/{id:guid}/enviar-compras")]
    public async Task<ActionResult<RequisicaoCompraLogisticaDto>> EnviarParaCompras(Guid id, CancellationToken ct)
    {
        try
        {
            var res = await logistica.EnviarRequisicaoParaComprasAsync(id, EmailUsuario(), PerfilUsuario(), ct);
            return res is null ? NotFound() : Ok(res);
        }
        catch (ValidacaoLogisticaException ex)
        {
            return BadRequest(new { erro = ex.Message, detalhes = ex.Erros });
        }
    }

    [HttpPatch("requisicoes/{id:guid}/status")]
    public async Task<ActionResult<RequisicaoCompraLogisticaDto>> AtualizarStatusRequisicao(
        Guid id,
        [FromBody] AtualizarStatusRequisicaoLogisticaRequest req,
        CancellationToken ct)
    {
        var res = await logistica.AtualizarStatusRequisicaoAsync(id, req.Status, req.LancamentoCompraId, ct);
        return res is null ? NotFound() : Ok(res);
    }

    [HttpDelete("requisicoes/{id:guid}")]
    public async Task<IActionResult> ExcluirRequisicao(Guid id, CancellationToken ct) =>
        await logistica.ExcluirRequisicaoAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("vendas-disponiveis")]
    public Task<List<VendaDisponivelLogisticaDto>> ListarVendasDisponiveis(CancellationToken ct) =>
        logistica.ListarVendasDisponiveisAsync(ct);

    [HttpPost("importar-venda")]
    public async Task<ActionResult<ResultadoImportacaoVendaLogisticaDto>> ImportarVenda(
        [FromBody] ImportarVendaLogisticaRequest req,
        CancellationToken ct)
    {
        try
        {
            var res = await logistica.ImportarVendaAsync(req, EmailUsuario(), PerfilUsuario(), ct);
            return Ok(res);
        }
        catch (ValidacaoLogisticaException ex)
        {
            return BadRequest(new { erro = ex.Message, detalhes = ex.Erros });
        }
    }

    private string EmailUsuario() => User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
    private string PerfilUsuario() => User.FindFirstValue(ClaimTypes.Role) ?? "Comercial";
}
