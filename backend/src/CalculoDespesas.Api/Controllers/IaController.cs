using System.Security.Claims;
using CalculoDespesas.Domain.Ia;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Ia;
using CalculoDespesas.Infrastructure.Pesquisa;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Api.Controllers;

public record ModeloRequest(string Modelo);
public record ResumoUsoIa(int Chamadas, int Sucessos, int Falhas, long TokensEntrada, long TokensSaida, long BuscasWeb, decimal CustoUsd);
public record PainelIa(StatusChave Chave, IReadOnlyList<ModeloIa> Modelos, ResumoUsoIa Total, ResumoUsoIa Mes,
    List<UsoIa> Ultimas, string? UltimoErro, DateTime? UltimoErroEm);

public record PainelGeminiDto(
    StatusGeminiDto Status,
    IReadOnlyList<ModeloGeminiInfo> Modelos,
    ResumoUsoIa Total,
    ResumoUsoIa Mes,
    List<UsoIa> Ultimas,
    string? UltimoErro,
    DateTime? UltimoErroEm);

/// <summary>Configuração de IA (Gemini / legado) e endpoints operacionais de cotação e extração.</summary>
[ApiController]
[Authorize]
[Route("api/v1/ia")]
public class IaController(
    ChaveAnthropic chave,
    GeminiConfigService geminiConfig,
    GeminiIaService geminiIa,
    AuditoriaService auditoria,
    AppDbContext db) : ControllerBase
{
    // ---- Endpoints Gemini (Fase 3) ----

    [Authorize(Roles = "Admin")]
    [HttpGet("gemini")]
    public async Task<PainelGeminiDto> PainelGemini(CancellationToken ct)
    {
        var usos = await db.UsosIa.AsNoTracking().OrderByDescending(u => u.Id).Take(5000).ToListAsync(ct);
        var inicioMes = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var mes = Resumir(usos.Where(u => u.Data >= inicioMes));
        var erro = usos.FirstOrDefault(u => !u.Sucesso);
        return new PainelGeminiDto(
            geminiConfig.Status(mes.CustoUsd),
            CatalogoGemini.Todos,
            Resumir(usos),
            mes,
            usos.Take(30).ToList(),
            erro?.Erro,
            erro?.Data);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("gemini/config")]
    public async Task<StatusGeminiDto> ConfigurarGemini([FromBody] ConfigurarGeminiRequest req, CancellationToken ct)
    {
        await geminiConfig.SalvarConfigAsync(db, req, ct);
        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "ConfigurarIaGemini",
            "Configuracao",
            new { alterouChave = !string.IsNullOrWhiteSpace(req.Chave), modelo = geminiConfig.Modelo, tetoMensalUsd = geminiConfig.TetoMensalUsd },
            ct);

        var gastoMes = await geminiIa.CalcularGastoMesUsdAsync(ct);
        return geminiConfig.Status(gastoMes);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("gemini/chave")]
    public async Task<StatusGeminiDto> RemoverChaveGemini(CancellationToken ct)
    {
        await geminiConfig.RemoverChaveAsync(db, ct);
        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "RemoverChaveIaGemini",
            "Configuracao",
            null,
            ct);

        var gastoMes = await geminiIa.CalcularGastoMesUsdAsync(ct);
        return geminiConfig.Status(gastoMes);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("gemini/testar")]
    public Task<ResultadoTesteGeminiDto> TestarGemini(CancellationToken ct) =>
        geminiIa.TestarConexaoAsync(ct);

    [Authorize(Roles = "Admin,Comercial")]
    [HttpPost("cotar-viagem")]
    public Task<CotarViagemIaResponse> CotarViagem([FromBody] CotarViagemIaRequest req, CancellationToken ct) =>
        geminiIa.CotarViagemOnlineAsync(req, ct);

    [Authorize(Roles = "Admin,Comercial")]
    [HttpPost("extrair-escopo")]
    public Task<EscopoExtraidoIaResponse> ExtrairEscopo([FromBody] ExtrairEscopoIaRequest req, CancellationToken ct) =>
        geminiIa.ExtrairEscopoTextoAsync(req, ct);

    // ---- Endpoints legados (mantidos para compatibilidade com Estoque / CPMS) ----

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<PainelIa> Painel(CancellationToken ct)
    {
        var usos = await db.UsosIa.AsNoTracking().OrderByDescending(u => u.Id).Take(5000).ToListAsync(ct);
        var inicioMes = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var erro = usos.FirstOrDefault(u => !u.Sucesso);
        return new(chave.Status(), PrecosIa.Modelos, Resumir(usos), Resumir(usos.Where(u => u.Data >= inicioMes)),
            usos.Take(30).ToList(), erro?.Erro, erro?.Data);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("chave")]
    public async Task<ActionResult<StatusChave>> SalvarChave(ChaveRequest req, CancellationToken ct)
    {
        var erro = await chave.SalvarAsync(db, req.Chave ?? "", chave.Modelo, ct);
        return erro is null ? chave.Status() : BadRequest(new { erro, detalhes = new List<string>() });
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("chave")]
    public async Task<StatusChave> RemoverChave(CancellationToken ct)
    {
        await chave.RemoverAsync(db, ct);
        return chave.Status();
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("modelo")]
    public async Task<ActionResult<StatusChave>> Modelo(ModeloRequest req, CancellationToken ct)
    {
        var erro = await chave.DefinirModeloAsync(db, req.Modelo, ct);
        return erro is null ? chave.Status() : BadRequest(new { erro, detalhes = new List<string>() });
    }

    /// <summary>Chamada mínima para confirmar chave e créditos (custa uma fração de centavo).</summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("testar")]
    public Task<ResultadoTesteIa> Testar(CancellationToken ct) => chave.TestarAsync(db, ct);

    private static ResumoUsoIa Resumir(IEnumerable<UsoIa> l)
    {
        var x = l.ToList();
        return new(x.Count, x.Count(u => u.Sucesso), x.Count(u => !u.Sucesso), x.Sum(u => u.TokensEntrada),
            x.Sum(u => u.TokensSaida), x.Sum(u => u.BuscasWeb), x.Sum(u => u.CustoUsd));
    }
}
