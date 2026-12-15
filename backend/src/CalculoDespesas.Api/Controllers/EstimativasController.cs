using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Exportacao;
using CalculoDespesas.Infrastructure.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Api.Controllers;

public record EstimativaResumo(Guid Id, string Titulo, ModoCalculo Modo, int QtdeUnidades,
    decimal? TotalPadrao, decimal? TotalOtimizado, DateTime CriadoEm);

[ApiController]
[Authorize(Roles = "Admin,Comercial")]
[Route("api/v1/estimativas")]
public class EstimativasController(EstimativaService servico, AppDbContext db) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Calcula sem salvar (padrão, otimizado ou comparativo).</summary>
    [HttpPost("distribuir")]
    public Task<DistribuicaoTecnicos> Distribuir(EstimativaRequest req, CancellationToken ct) => servico.DistribuirAsync(req, ct);

    [HttpPost("calcular")]
    public Task<EstimativaResponse> Calcular(EstimativaRequest req, CancellationToken ct) =>
        servico.CalcularAsync(req, ct);

    /// <summary>Calcula e salva no histórico. A pesquisa online reaproveita o cache do cálculo anterior.</summary>
    [HttpPost]
    public async Task<EstimativaResponse> Salvar(EstimativaRequest req, CancellationToken ct)
    {
        var resp = await servico.CalcularAsync(req, ct);
        var e = new EstimativaSalva
        {
            Titulo = string.IsNullOrWhiteSpace(req.Cabecalho.Titulo)
                ? string.Join(", ", req.Unidades.Select(u => u.Descricao).Take(3))
                : req.Cabecalho.Titulo!,
            Modo = req.Modo,
            QtdeUnidades = req.Unidades.Count,
            TotalPadrao = resp.Padrao?.Totais.Total,
            TotalOtimizado = resp.Otimizado?.Totais.Total,
            RequestJson = JsonSerializer.Serialize(req, Json),
        };
        resp = resp with { Id = e.Id };
        e.ResponseJson = JsonSerializer.Serialize(resp, Json);
        db.Estimativas.Add(e);
        await db.SaveChangesAsync(ct);
        return resp;
    }

    [HttpGet]
    public Task<List<EstimativaResumo>> Listar([FromQuery] string? busca, CancellationToken ct) =>
        db.Estimativas.AsNoTracking()
            .Where(e => busca == null || e.Titulo.Contains(busca))
            .OrderByDescending(e => e.CriadoEm).Take(200)
            .Select(e => new EstimativaResumo(e.Id, e.Titulo, e.Modo, e.QtdeUnidades, e.TotalPadrao, e.TotalOtimizado, e.CriadoEm))
            .ToListAsync(ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EstimativaResponse>> Obter(Guid id, CancellationToken ct)
    {
        var e = await db.Estimativas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return e is null ? NotFound() : JsonSerializer.Deserialize<EstimativaResponse>(e.ResponseJson, Json)!;
    }

    /// <summary>Dados de entrada originais (para reabrir/recalcular no web ou no app).</summary>
    [HttpGet("{id:guid}/entrada")]
    public async Task<ActionResult<EstimativaRequest>> Entrada(Guid id, CancellationToken ct)
    {
        var e = await db.Estimativas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return e is null ? NotFound() : JsonSerializer.Deserialize<EstimativaRequest>(e.RequestJson, Json)!;
    }

    private const string MimeXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>Gera o Excel de um resultado (salvo ou não) — envie o resultado retornado por /calcular.</summary>
    [HttpPost("exportar/excel")]
    public IActionResult ExportarExcel(EstimativaResponse resultado) =>
        File(ExportadorExcel.Gerar(resultado), MimeXlsx, ExportadorExcel.NomeArquivo(resultado, "xlsx"));

    /// <summary>Excel de uma estimativa salva.</summary>
    [HttpGet("{id:guid}/excel")]
    public async Task<IActionResult> ExcelSalva(Guid id, CancellationToken ct)
    {
        var e = await db.Estimativas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null) return NotFound();
        var r = JsonSerializer.Deserialize<EstimativaResponse>(e.ResponseJson, Json)!;
        return File(ExportadorExcel.Gerar(r), MimeXlsx, ExportadorExcel.NomeArquivo(r, "xlsx"));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        var n = await db.Estimativas.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
        return n == 0 ? NotFound() : NoContent();
    }
}
