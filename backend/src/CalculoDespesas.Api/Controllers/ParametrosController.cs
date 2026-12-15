using System.Security.Claims;
using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Pesquisa;
using CalculoDespesas.Infrastructure.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalculoDespesas.Api.Controllers;

public record ChaveRequest(string Chave);

[ApiController]
[Authorize(Roles = "Admin,Comercial")]
[Route("api/v1/parametros")]
public class ParametrosController(ParametrosService servico, PesquisaPrecosService pesquisa, ChaveAnthropic chave,
    AppDbContext db, IConfiguration config, AuditoriaService auditoria) : ControllerBase
{
    [HttpGet("gerais")]
    public Task<ParametrosGerais> Gerais(CancellationToken ct) => servico.GeraisAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPut("gerais")]
    public async Task<ParametrosGerais> AtualizarGerais(ParametrosGerais g, CancellationToken ct)
    {
        var ok = await servico.AtualizarGeraisAsync(g, ct);
        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "AtualizarParametrosGerais",
            "ParametrosGerais",
            null,
            ct);
        return ok;
    }

    [HttpGet("regionais")]
    public Task<List<ParametroRegional>> Regionais(CancellationToken ct) => servico.RegionaisAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPut("regionais/{id:int}")]
    public async Task<ActionResult<ParametroRegional>> AtualizarRegional(int id, ParametroRegional r, CancellationToken ct)
    {
        var ok = await servico.AtualizarRegionalAsync(id, r, ct);
        if (ok is null) return NotFound();
        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "AtualizarParametroRegional",
            "ParametroRegional",
            new { id, ok.Codigo },
            ct);
        return ok;
    }

    /// <summary>
    /// Importa a tabela de vendas (.xlsx) e atualiza os parâmetros da aba "Config. Est. despesas".
    /// Use aplicar=false para pré-visualizar as alterações.
    /// </summary>
    [Authorize(Roles = "Admin")]
    [HttpPost("importar")]
    [RequestSizeLimit(50_000_000)]
    public async Task<ActionResult<ResultadoImportacao>> Importar(IFormFile arquivo, [FromQuery] bool aplicar, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { erro = "Envie o arquivo .xlsx." });
        if (!arquivo.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) &&
            !arquivo.FileName.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { erro = "Formato não suportado — envie .xlsx ou .xlsm." });

        await using var ms = new MemoryStream();
        await arquivo.CopyToAsync(ms, ct);
        ms.Position = 0;
        var res = await servico.ImportarAsync(ms, arquivo.FileName, aplicar, ct);
        if (aplicar)
        {
            await auditoria.RegistrarAsync(
                User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
                User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
                "ImportarPlanilhaParametros",
                "ParametroRegional",
                new { arquivo = arquivo.FileName },
                ct);
        }
        return res;
    }

    [HttpGet("importacoes")]
    public Task<List<ImportacaoPlanilha>> Importacoes(CancellationToken ct) => servico.HistoricoImportacoesAsync(ct);

    /// <summary>Status do sistema (ex.: se a pesquisa online está configurada).</summary>
    [HttpGet("status")]
    public object Status() => new { pesquisaOnline = pesquisa.OnlineDisponivel };

    /// <summary>Situação da chave da pesquisa online (nunca devolve a chave, só o final).</summary>
    [Authorize(Roles = "Admin")]
    [HttpGet("pesquisa-online")]
    public StatusChave StatusPesquisa() => chave.Status();

    /// <summary>Cadastra a chave da API: valida antes de gravar.</summary>
    [Authorize(Roles = "Admin")]
    [HttpPut("pesquisa-online")]
    public async Task<ActionResult<StatusChave>> SalvarChave(ChaveRequest req, CancellationToken ct)
    {
        var modelo = config["Anthropic:Modelo"] is { Length: > 0 } m ? m : "claude-opus-5-5";
        var erro = await chave.SalvarAsync(db, req.Chave ?? "", modelo, ct);
        return erro is null ? chave.Status() : BadRequest(new { erro, detalhes = new List<string>() });
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("pesquisa-online")]
    public async Task<StatusChave> RemoverChave(CancellationToken ct)
    {
        await chave.RemoverAsync(db, ct);
        return chave.Status();
    }
}
