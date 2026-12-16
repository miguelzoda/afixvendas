using System.Security.Claims;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Exportacao;
using CalculoDespesas.Infrastructure.Localidade;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Comercial")]
[Route("api/v1/viagem")]
public class ViagemV2Controller(
    AppDbContext db,
    DistanciaService distancias,
    AuditoriaService auditoria) : ControllerBase
{
    private const string MimeXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("parametros")]
    public Task<ParametrosViagemV2> ObterParametros(CancellationToken ct) =>
        db.ParametrosViagemV2.AsNoTracking().FirstAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPut("parametros")]
    public async Task<ParametrosViagemV2> AtualizarParametros([FromBody] ParametrosViagemV2 dto, CancellationToken ct)
    {
        var atual = await db.ParametrosViagemV2.FirstAsync(ct);
        dto.Id = 1;
        dto.AtualizadoEm = DateTime.UtcNow;
        db.Entry(atual).CurrentValues.SetValues(dto);
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "AtualizarParametrosViagemV2",
            "ParametrosViagemV2",
            null,
            ct);

        return atual;
    }

    [HttpPost("calcular")]
    public async Task<CalculoViagemV2Response> Calcular([FromBody] CalculoViagemV2Request req, CancellationToken ct)
    {
        var pv = await db.ParametrosViagemV2.AsNoTracking().FirstAsync(ct);
        var comercial = await db.ParametrosComerciaisServicos.AsNoTracking().FirstAsync(ct);
        var regionais = await db.ParametrosRegionais.AsNoTracking().ToListAsync(ct);

        var distMap = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var u in req.Unidades)
        {
            if (u.DistanciaKmOverride.HasValue || string.IsNullOrWhiteSpace(u.Cidade) || string.IsNullOrWhiteSpace(u.Uf))
                continue;
            var chave = DistanciaService.ChaveCidade(u.Cidade, u.Uf);
            if (distMap.ContainsKey(chave)) continue;
            var km = await distancias.RodoviariaKmAsync(pv.BaseCidade, pv.BaseUf, u.Cidade, u.Uf, ct);
            if (km.HasValue) distMap[chave] = km.Value;
        }

        return CalculadoraViagemV2.Calcular(req, pv, comercial, regionais, distMap);
    }

    [HttpPost("exportar/excel")]
    public async Task<IActionResult> ExportarExcel([FromBody] CalculoViagemV2Request req, CancellationToken ct)
    {
        var resp = await Calcular(req, ct);
        var bytes = ExportadorViagemClienteExcel.Gerar(req, resp);
        var nome = string.IsNullOrWhiteSpace(req.ClienteNome) ? "estimativa-viagem" : req.ClienteNome.Trim();
        var limpo = string.Concat(nome.Split(Path.GetInvalidFileNameChars()));
        return File(bytes, MimeXlsx, $"{limpo}-viagem.xlsx");
    }
}
