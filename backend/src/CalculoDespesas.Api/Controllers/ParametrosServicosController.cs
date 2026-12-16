using System.Security.Claims;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Comercial")]
[Route("api/v1/parametros/servicos")]
public class ParametrosServicosController(AppDbContext db, AuditoriaService auditoria) : ControllerBase
{
    private string UsuarioAtual => User.FindFirstValue(ClaimTypes.Email) ?? "sistema";
    private string PerfilAtual => User.FindFirstValue(ClaimTypes.Role) ?? "Admin";

    [HttpGet("comercial")]
    public Task<ParametrosComerciaisServicos> ObterComercial(CancellationToken ct) =>
        db.ParametrosComerciaisServicos.AsNoTracking().FirstAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPut("comercial")]
    public async Task<ParametrosComerciaisServicos> AtualizarComercial([FromBody] ParametrosComerciaisServicos dto, CancellationToken ct)
    {
        var atual = await db.ParametrosComerciaisServicos.FirstAsync(ct);
        dto.Id = 1;
        dto.AtualizadoEm = DateTime.UtcNow;
        db.Entry(atual).CurrentValues.SetValues(dto);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(UsuarioAtual, PerfilAtual, "AtualizarParametrosComerciaisServicos", "ParametrosComerciaisServicos", null, ct);
        return atual;
    }

    [HttpGet("cargos")]
    public Task<List<CargoMdo>> ListarCargos(CancellationToken ct) =>
        db.CargosMdo.AsNoTracking().OrderBy(c => c.Id).ToListAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPut("cargos/{id:int}")]
    public async Task<ActionResult<CargoMdo>> AtualizarCargo(int id, [FromBody] CargoMdo dto, CancellationToken ct)
    {
        var cargo = await db.CargosMdo.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (cargo is null) return NotFound();

        cargo.Nome = dto.Nome;
        cargo.Grupo = dto.Grupo;
        cargo.SalarioMensal = dto.SalarioMensal;
        cargo.HorasMes = dto.HorasMes;
        cargo.PercentualEncargos = dto.PercentualEncargos;
        cargo.CustoHoraBaseOverride = dto.CustoHoraBaseOverride;
        cargo.Ativo = dto.Ativo;

        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(UsuarioAtual, PerfilAtual, "AtualizarCargoMdo", "CargoMdo", new { cargo.Codigo, cargo.SalarioMensal }, ct);
        return Ok(cargo);
    }

    [HttpGet("matriz")]
    public Task<List<MatrizSetorPorte>> ListarMatriz([FromQuery] int? setorId, CancellationToken ct)
    {
        var q = db.MatrizesSetorPorte.AsNoTracking();
        if (setorId.HasValue) q = q.Where(m => m.SetorId == setorId.Value);
        return q.OrderBy(m => m.SetorId).ThenBy(m => m.OrdemFaixa).ToListAsync(ct);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("matriz/{id:int}")]
    public async Task<ActionResult<MatrizSetorPorte>> AtualizarMatriz(int id, [FromBody] MatrizSetorPorte dto, CancellationToken ct)
    {
        var m = await db.MatrizesSetorPorte.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (m is null) return NotFound();

        m.ProdFisico = dto.ProdFisico;
        m.ProdContabil = dto.ProdContabil;
        m.ProdAvaliacao = dto.ProdAvaliacao;
        m.ProdReconstituicao = dto.ProdReconstituicao;
        m.HorasSaneamento = dto.HorasSaneamento;
        m.PrazoDias = dto.PrazoDias;

        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(UsuarioAtual, PerfilAtual, "AtualizarMatrizSetorPorte", "MatrizSetorPorte", new { m.SetorId, m.FaixaDescricao }, ct);
        return Ok(m);
    }

    [HttpGet("placas")]
    public Task<List<ItemCatalogoPlaca>> ListarPlacas(CancellationToken ct) =>
        db.CatalogoPlacas.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPost("placas")]
    public async Task<ActionResult<ItemCatalogoPlaca>> CriarPlaca([FromBody] ItemCatalogoPlaca dto, CancellationToken ct)
    {
        dto.Id = 0;
        db.CatalogoPlacas.Add(dto);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(UsuarioAtual, PerfilAtual, "CriarPlaca", "ItemCatalogoPlaca", new { dto.Codigo, dto.Nome }, ct);
        return Ok(dto);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("placas/{id:int}")]
    public async Task<ActionResult<ItemCatalogoPlaca>> AtualizarPlaca(int id, [FromBody] ItemCatalogoPlaca dto, CancellationToken ct)
    {
        var item = await db.CatalogoPlacas.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();

        item.Nome = dto.Nome;
        item.Fornecedor = dto.Fornecedor;
        item.Unidade = dto.Unidade;
        item.QtdMinima = dto.QtdMinima;
        item.PrecoMinimo = dto.PrecoMinimo;
        item.PrecoSugerido = dto.PrecoSugerido;
        item.Ativo = dto.Ativo;

        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(UsuarioAtual, PerfilAtual, "AtualizarPlaca", "ItemCatalogoPlaca", new { item.Codigo, item.PrecoSugerido }, ct);
        return Ok(item);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("placas/{id:int}")]
    public async Task<IActionResult> ExcluirPlaca(int id, CancellationToken ct)
    {
        var item = await db.CatalogoPlacas.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();
        db.CatalogoPlacas.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("civil")]
    public Task<List<ItemCatalogoCivil>> ListarCivil(CancellationToken ct) =>
        db.CatalogoCivil.AsNoTracking().OrderBy(c => c.Id).ToListAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPost("civil")]
    public async Task<ActionResult<ItemCatalogoCivil>> CriarCivil([FromBody] ItemCatalogoCivil dto, CancellationToken ct)
    {
        dto.Id = 0;
        db.CatalogoCivil.Add(dto);
        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(UsuarioAtual, PerfilAtual, "CriarItemCivil", "ItemCatalogoCivil", new { dto.Codigo, dto.Nome }, ct);
        return Ok(dto);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("civil/{id:int}")]
    public async Task<ActionResult<ItemCatalogoCivil>> AtualizarCivil(int id, [FromBody] ItemCatalogoCivil dto, CancellationToken ct)
    {
        var item = await db.CatalogoCivil.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();

        item.Nome = dto.Nome;
        item.Categoria = dto.Categoria;
        item.ValorCompleta = dto.ValorCompleta;
        item.ValorSomenteVu = dto.ValorSomenteVu;
        item.ValorSeguros = dto.ValorSeguros;
        item.AcrescimoDistanciaPct = dto.AcrescimoDistanciaPct;
        item.Ativo = dto.Ativo;

        await db.SaveChangesAsync(ct);
        await auditoria.RegistrarAsync(UsuarioAtual, PerfilAtual, "AtualizarItemCivil", "ItemCatalogoCivil", new { item.Codigo, item.ValorCompleta }, ct);
        return Ok(item);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("civil/{id:int}")]
    public async Task<IActionResult> ExcluirCivil(int id, CancellationToken ct)
    {
        var item = await db.CatalogoCivil.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();
        db.CatalogoCivil.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
