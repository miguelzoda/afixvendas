using System.Security.Claims;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Exportacao;
using CalculoDespesas.Infrastructure.Importacao;
using CalculoDespesas.Infrastructure.Localidade;
using CalculoDespesas.Infrastructure.Viagem;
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
    AuditoriaService auditoria,
    ViagemRotaEnricher rotaEnricher) : ControllerBase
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

        var resp = CalculadoraViagemV2.Calcular(req, pv, comercial, regionais, distMap);
        return await rotaEnricher.EnriquecerAsync(resp, pv, ct);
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

    [HttpGet("importar-modelo")]
    public IActionResult BaixarModeloImportacao() =>
        File(ImportadorUnidades.Modelo(), MimeXlsx, "modelo-locais-afixvendas.xlsx");

    [HttpPost("importar-planilha")]
    public async Task<IActionResult> ImportarPlanilha(IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0)
            return BadRequest(new { erro = "Envie um arquivo .xlsx, .csv ou .txt." });

        List<string[]> linhas;
        await using var stream = arquivo.OpenReadStream();
        if (arquivo.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            linhas = ImportadorUnidades.LerXlsx(stream);
        }
        else
        {
            using var reader = new StreamReader(stream);
            var texto = await reader.ReadToEndAsync(ct);
            linhas = ImportadorUnidades.LerTexto(texto);
        }

        if (linhas.Count == 0)
            return BadRequest(new { erro = "A planilha está vazia." });

        var analise = ImportadorUnidades.Analisar(linhas);
        var temColunaTecnicos = analise.MapaSugerido.ContainsKey("tecnicos");
        var opcoes = new OpcoesImportacao
        {
            TemCabecalho = analise.CabecalhoDetectado,
            Mapa = analise.MapaSugerido,
            TecnicosPadrao = 1,
            BuscarCep = false,
        };

        var res = await ImportadorUnidades.InterpretarAsync(
            linhas,
            opcoes,
            uf =>
            {
                var nomes = BaseIbgeOffline.NomesPorUf(uf).ToList();
                if (uf.Equals("SP", StringComparison.OrdinalIgnoreCase))
                    nomes.AddRange(["Alphaville", "Tamboré", "Granja Viana", "ABC", "São Bernardo", "São Caetano", "Taboão", "Jabaquara", "Cidade de Deus", "Unifieo", "Jardim Conceição", "Vila Yara"]);
                return Task.FromResult(nomes);
            },
            145,
            null);

        var unidades = res.Unidades.Select(u =>
        {
            var ibge = BaseIbgeOffline.Buscar(u.Cidade, u.Uf);
            return new UnidadeViagemV2Input
            {
                Nome = u.Descricao,
                Cidade = ibge?.Nome ?? u.Cidade,
                Uf = ibge?.Uf ?? u.Uf,
                QtdeItens = u.QtdeItens,
                QtdeTecnicos = temColunaTecnicos && u.QtdeTecnicos > 0 ? u.QtdeTecnicos : null,
                ProdutividadeOverride = u.Produtividade,
                QtdeLocais = u.QtdeLocais ?? 1,
                DistanciaKmOverride = u.DistanciaKm,
            };
        }).ToList();

        return Ok(new
        {
            unidades,
            totalItens = unidades.Sum(u => u.QtdeItens),
            linhasLidas = res.LinhasLidas,
            ignoradasSemQuantidade = res.IgnoradasSemQuantidade,
            rejeitadas = res.Rejeitadas,
            correcoes = res.Correcoes,
        });
    }
}
