using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Importacao;
using CalculoDespesas.Infrastructure.Localidade;
using CalculoDespesas.Infrastructure.Servicos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalculoDespesas.Api.Controllers;

public record TextoUnidadesRequest(string Texto);

public record InterpretarUnidadesRequest
{
    public List<string[]> Linhas { get; init; } = [];
    public Dictionary<string, int>? Mapa { get; init; }
    public bool TemCabecalho { get; init; } = true;
    public int? TecnicosPadrao { get; init; } = 1;
    public TipoLocalidade SemCidade { get; init; } = TipoLocalidade.Capital;
    public bool BuscarCep { get; init; } = true;
}

/// <summary>
/// Importação de unidades para o cálculo de despesas: texto colado do Excel, CSV ou .xlsx.
/// Em duas etapas: <c>analisar</c> (lê as colunas e sugere o De-para) e <c>interpretar</c> (aplica o De-para escolhido).
/// </summary>
[ApiController]
[Authorize(Roles = "Admin,Comercial")]
[Route("api/v1/unidades")]
public class UnidadesController(LocalidadeService localidades, CepMunicipioService ceps, ParametrosService parametros) : ControllerBase
{
    [HttpPost("importar/analisar/texto")]
    public AnaliseImportacao AnalisarTexto(TextoUnidadesRequest req) => ImportadorUnidades.Analisar(ImportadorUnidades.LerTexto(req.Texto ?? ""));

    [HttpPost("importar/analisar/arquivo")]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<AnaliseImportacao>> AnalisarArquivo(IFormFile arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { erro = "Envie a planilha.", detalhes = new List<string>() });
        return ImportadorUnidades.Analisar(await LerArquivo(arquivo, ct));
    }

    [HttpPost("importar/interpretar")]
    public async Task<ResultadoImportacaoUnidades> Interpretar(InterpretarUnidadesRequest req, CancellationToken ct) =>
        await Interpretar(req.Linhas, new OpcoesImportacao
        {
            Mapa = req.Mapa,
            TemCabecalho = req.TemCabecalho,
            TecnicosPadrao = req.TecnicosPadrao,
            SemCidade = req.SemCidade,
            BuscarCep = req.BuscarCep,
        }, ct);

    // ---- atalhos de uma etapa (De-para automático) ----

    [HttpPost("importar/texto")]
    public async Task<ResultadoImportacaoUnidades> ImportarTexto(TextoUnidadesRequest req, CancellationToken ct)
    {
        var a = ImportadorUnidades.Analisar(ImportadorUnidades.LerTexto(req.Texto ?? ""));
        return await Interpretar(a.Linhas, new OpcoesImportacao { Mapa = a.MapaSugerido, TemCabecalho = a.CabecalhoDetectado }, ct);
    }

    [HttpPost("importar/arquivo")]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<ResultadoImportacaoUnidades>> ImportarArquivo(IFormFile arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { erro = "Envie a planilha.", detalhes = new List<string>() });
        var a = ImportadorUnidades.Analisar(await LerArquivo(arquivo, ct));
        return await Interpretar(a.Linhas, new OpcoesImportacao { Mapa = a.MapaSugerido, TemCabecalho = a.CabecalhoDetectado }, ct);
    }

    [HttpGet("modelo")]
    public IActionResult Modelo() =>
        File(ImportadorUnidades.Modelo(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Modelo de unidades - Calculo de despesas.xlsx");

    private async Task<ResultadoImportacaoUnidades> Interpretar(List<string[]> linhas, OpcoesImportacao opcoes, CancellationToken ct)
    {
        var g = await parametros.GeraisAsync(ct);
        return await ImportadorUnidades.InterpretarAsync(linhas, opcoes, uf => localidades.MunicipiosAsync(uf, ct), g.ProdutividadePadrao,
            cidades => ceps.BuscarVariosAsync(cidades, TimeSpan.FromSeconds(60), ct));
    }

    private static async Task<List<string[]>> LerArquivo(IFormFile arquivo, CancellationToken ct)
    {
        var ext = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
        await using var ms = new MemoryStream();
        await arquivo.CopyToAsync(ms, ct);
        ms.Position = 0;
        try
        {
            return ext switch
            {
                ".xlsx" or ".xlsm" => ImportadorUnidades.LerXlsx(ms),
                ".csv" or ".txt" => ImportadorUnidades.LerTexto(LerTextoArquivo(ms)),
                _ => throw new InvalidOperationException("Formato não suportado — envie .xlsx, .csv ou .txt (o .xls antigo precisa ser salvo como .xlsx)."),
            };
        }
        catch (InvalidOperationException) { throw; }
        catch (Exception ex) { throw new InvalidOperationException("Não foi possível ler a planilha: " + ex.Message); }
    }

    /// <summary>CSV salvo pelo Excel costuma vir em Windows-1252; tenta UTF-8 primeiro.</summary>
    private static string LerTextoArquivo(MemoryStream ms)
    {
        var bytes = ms.ToArray();
        var utf8 = new System.Text.UTF8Encoding(false, true);
        try { return utf8.GetString(bytes).TrimStart('﻿'); }
        catch (System.Text.DecoderFallbackException)
        {
            return System.Text.Encoding.Latin1.GetString(bytes);
        }
    }
}
