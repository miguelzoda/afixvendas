using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Pesquisa;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Api.Controllers;

public record ModeloRequest(string Modelo);
public record ResumoUsoIa(int Chamadas, int Sucessos, int Falhas, long TokensEntrada, long TokensSaida, long BuscasWeb, decimal CustoUsd);
public record PainelIa(StatusChave Chave, IReadOnlyList<ModeloIa> Modelos, ResumoUsoIa Total, ResumoUsoIa Mes,
    List<UsoIa> Ultimas, string? UltimoErro, DateTime? UltimoErroEm);

/// <summary>Chave da IA usada na pesquisa de preços, modelo e consumo de créditos.</summary>
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/ia")]
public class IaController(ChaveAnthropic chave, AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<PainelIa> Painel(CancellationToken ct)
    {
        var usos = await db.UsosIa.AsNoTracking().OrderByDescending(u => u.Id).Take(5000).ToListAsync(ct);
        var inicioMes = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        ResumoUsoIa Resumo(IEnumerable<UsoIa> l)
        {
            var x = l.ToList();
            return new(x.Count, x.Count(u => u.Sucesso), x.Count(u => !u.Sucesso), x.Sum(u => u.TokensEntrada),
                x.Sum(u => u.TokensSaida), x.Sum(u => u.BuscasWeb), x.Sum(u => u.CustoUsd));
        }
        var erro = usos.FirstOrDefault(u => !u.Sucesso);
        return new(chave.Status(), PrecosIa.Modelos, Resumo(usos), Resumo(usos.Where(u => u.Data >= inicioMes)),
            usos.Take(30).ToList(), erro?.Erro, erro?.Data);
    }

    [HttpPut("chave")]
    public async Task<ActionResult<StatusChave>> SalvarChave(ChaveRequest req, CancellationToken ct)
    {
        var erro = await chave.SalvarAsync(db, req.Chave ?? "", chave.Modelo, ct);
        return erro is null ? chave.Status() : BadRequest(new { erro, detalhes = new List<string>() });
    }

    [HttpDelete("chave")]
    public async Task<StatusChave> RemoverChave(CancellationToken ct)
    {
        await chave.RemoverAsync(db, ct);
        return chave.Status();
    }

    [HttpPut("modelo")]
    public async Task<ActionResult<StatusChave>> Modelo(ModeloRequest req, CancellationToken ct)
    {
        var erro = await chave.DefinirModeloAsync(db, req.Modelo, ct);
        return erro is null ? chave.Status() : BadRequest(new { erro, detalhes = new List<string>() });
    }

    /// <summary>Chamada mínima para confirmar chave e créditos (custa uma fração de centavo).</summary>
    [HttpPost("testar")]
    public Task<ResultadoTesteIa> Testar(CancellationToken ct) => chave.TestarAsync(db, ct);
}
