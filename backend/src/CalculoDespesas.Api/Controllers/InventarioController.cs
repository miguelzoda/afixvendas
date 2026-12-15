using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain.Inventario;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Exportacao;
using CalculoDespesas.Infrastructure.Localidade;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Api.Controllers;

public record InventarioResumo(Guid Id, string Titulo, string Cliente, int Skus, int Dias, int Inventariantes,
    decimal PrecoCliente, bool PendenteAnalise, DateTime CriadoEm);

/// <summary>Rotina de cálculo de inventário de estoque (dimensionamento de equipe, prazo, custo e valor ao cliente).</summary>
[ApiController]
[Authorize(Roles = "Admin,Comercial")]
[Route("api/v1/inventario")]
public class InventarioController(AppDbContext db, CnpjService cnpj) : ControllerBase
{
    private const string MimeXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Calcula sem salvar. "resolver" indica o que recalcular: Inventariantes (mantém os dias) ou Dias (mantém a equipe).</summary>
    [HttpPost("estoque/calcular")]
    public InventarioEstoqueResponse Calcular(InventarioEstoqueRequest req) => CalculadoraInventario.Calcular(req);

    [HttpPost("estoque")]
    public async Task<InventarioEstoqueResponse> Salvar(InventarioEstoqueRequest req, [FromQuery] Guid? id, CancellationToken ct)
    {
        var r = CalculadoraInventario.Calcular(req);
        var e = id is { } existente ? await db.Inventarios.FindAsync([existente], ct) : null;
        if (e is null) db.Inventarios.Add(e = new InventarioSalvo());
        e.Titulo = req.Titulo is { Length: > 0 } t ? t : $"Inventário {req.Cliente.Nome}".Trim();
        e.Cliente = req.Cliente.Nome ?? "";
        e.Skus = req.Skus;
        e.Dias = r.Dias;
        e.Inventariantes = r.Inventariantes;
        e.PrecoCliente = r.PrecoCliente;
        e.PendenteAnalise = r.PendenteAnaliseGlauco;
        e.RequestJson = JsonSerializer.Serialize(r.Entrada, Json);
        e.ResponseJson = JsonSerializer.Serialize(r, Json);
        e.CriadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        Response.Headers["X-Inventario-Id"] = e.Id.ToString();
        return r;
    }

    [HttpGet("estoque")]
    public Task<List<InventarioResumo>> Listar(CancellationToken ct) =>
        db.Inventarios.AsNoTracking().OrderByDescending(x => x.CriadoEm).Take(200)
            .Select(x => new InventarioResumo(x.Id, x.Titulo, x.Cliente, x.Skus, x.Dias, x.Inventariantes, x.PrecoCliente, x.PendenteAnalise, x.CriadoEm))
            .ToListAsync(ct);

    [HttpGet("estoque/{id:guid}")]
    public async Task<ActionResult<InventarioEstoqueRequest>> Entrada(Guid id, CancellationToken ct)
    {
        var e = await db.Inventarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return e is null ? NotFound() : JsonSerializer.Deserialize<InventarioEstoqueRequest>(e.RequestJson, Json)!;
    }

    [HttpDelete("estoque/{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct) =>
        await db.Inventarios.Where(x => x.Id == id).ExecuteDeleteAsync(ct) == 0 ? NotFound() : NoContent();

    /// <summary>Relatório em Excel do resultado enviado.</summary>
    [HttpPost("estoque/exportar/excel")]
    public IActionResult Excel(InventarioEstoqueResponse r) =>
        File(ExportadorInventarioExcel.Gerar(r), MimeXlsx, ExportadorInventarioExcel.NomeArquivo(r, "xlsx"));

    /// <summary>Dados públicos da empresa pelo CNPJ (razão social, cidade, contato).</summary>
    [HttpGet("cnpj/{numero}")]
    public async Task<ActionResult<EmpresaCnpj>> Cnpj(string numero, CancellationToken ct)
    {
        if (!CalculadoraInventario.CnpjValido(numero)) return BadRequest(new { erro = "CNPJ inválido.", detalhes = new List<string>() });
        return await cnpj.ConsultarAsync(numero, ct) is { } emp ? emp : NotFound(new { erro = "CNPJ não encontrado na Receita.", detalhes = new List<string>() });
    }
}
