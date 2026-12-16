using System.Globalization;
using CalculoDespesas.Domain.Ia;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CalculoDespesas.Infrastructure.Ia;

/// <summary>
/// Configuração da API Gemini (chave, modelo e teto mensal em USD) persistida em Configuracoes.
/// Prioridade da chave: tela/banco -> Gemini:ApiKey -> variável GEMINI_API_KEY.
/// </summary>
public class GeminiConfigService(IConfiguration config)
{
    public const string ChaveApiKey = "GeminiApiKey";
    public const string ChaveModelo = "GeminiModelo";
    public const string ChaveTetoMensal = "GeminiTetoMensalUsd";
    public const decimal TetoPadraoUsd = 20.00m;

    private readonly Lock _sync = new();
    private string? _daTela;
    private DateTime? _atualizadaEm;
    private string? _modelo;
    private decimal? _tetoMensalUsd;

    private string? DoServidor => config["Gemini:ApiKey"] is { Length: > 0 } k ? k.Trim()
        : Environment.GetEnvironmentVariable("GEMINI_API_KEY") is { Length: > 0 } e ? e.Trim() : null;

    public string? Valor
    {
        get { lock (_sync) return _daTela ?? DoServidor; }
    }

    public string Modelo
    {
        get
        {
            lock (_sync)
            {
                if (_modelo is not null) return _modelo;
                var cfg = config["Gemini:Model"] ?? config["Gemini:Modelo"];
                return CatalogoGemini.Buscar(cfg)?.Id ?? CatalogoGemini.Todos[0].Id;
            }
        }
    }

    public decimal TetoMensalUsd
    {
        get
        {
            lock (_sync)
            {
                if (_tetoMensalUsd.HasValue) return _tetoMensalUsd.Value;
                if (decimal.TryParse(config["Gemini:TetoMensalUsd"], NumberStyles.Number, CultureInfo.InvariantCulture, out var t) && t >= 0m)
                    return t;
                return TetoPadraoUsd;
            }
        }
    }

    public StatusGeminiDto Status(decimal gastoMesUsd)
    {
        lock (_sync)
        {
            var valor = _daTela ?? DoServidor;
            var teto = TetoMensalUsd;
            return new StatusGeminiDto(
                valor is not null,
                _daTela is not null ? "tela" : DoServidor is not null ? "servidor" : null,
                valor is { Length: > 4 } v ? v[^4..] : null,
                _daTela is not null ? _atualizadaEm : null,
                Modelo,
                teto,
                Math.Round(gastoMesUsd, 4, MidpointRounding.AwayFromZero),
                teto > 0m && gastoMesUsd >= teto);
        }
    }

    public async Task CarregarAsync(AppDbContext db, CancellationToken ct = default)
    {
        var chaves = new[] { ChaveApiKey, ChaveModelo, ChaveTetoMensal };
        var itens = await db.Configuracoes.AsNoTracking()
            .Where(c => chaves.Contains(c.Chave))
            .ToListAsync(ct);

        lock (_sync)
        {
            var k = itens.FirstOrDefault(x => x.Chave == ChaveApiKey);
            _daTela = string.IsNullOrWhiteSpace(k?.Valor) ? null : k!.Valor.Trim();
            _atualizadaEm = k?.AtualizadoEm;

            var m = itens.FirstOrDefault(x => x.Chave == ChaveModelo);
            _modelo = CatalogoGemini.Buscar(m?.Valor)?.Id;

            var t = itens.FirstOrDefault(x => x.Chave == ChaveTetoMensal);
            _tetoMensalUsd = decimal.TryParse(t?.Valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var tv) && tv >= 0m
                ? tv
                : null;
        }
    }

    public async Task SalvarConfigAsync(AppDbContext db, ConfigurarGeminiRequest req, CancellationToken ct)
    {
        var erros = new List<string>();

        string? novaChave = null;
        if (!string.IsNullOrWhiteSpace(req.Chave))
        {
            novaChave = req.Chave.Trim();
            if (novaChave.Length < 20 || novaChave.Any(char.IsWhiteSpace))
                erros.Add("A chave Gemini deve ter pelo menos 20 caracteres e não conter espaços.");
        }

        string? novoModelo = null;
        if (!string.IsNullOrWhiteSpace(req.Modelo))
        {
            var info = CatalogoGemini.Buscar(req.Modelo);
            if (info is null)
                erros.Add("Modelo Gemini não reconhecido.");
            else
                novoModelo = info.Id;
        }

        if (req.TetoMensalUsd.HasValue && (req.TetoMensalUsd.Value < 0m || req.TetoMensalUsd.Value > 1000m))
            erros.Add("Teto mensal deve estar entre US$ 0,00 e US$ 1.000,00.");

        if (erros.Count > 0)
            throw new ValidacaoIaException(erros);

        if (novaChave is not null)
        {
            await GravarAsync(db, ChaveApiKey, novaChave, ct);
            lock (_sync)
            {
                _daTela = novaChave;
                _atualizadaEm = DateTime.UtcNow;
            }
        }

        if (novoModelo is not null)
        {
            await GravarAsync(db, ChaveModelo, novoModelo, ct);
            lock (_sync) { _modelo = novoModelo; }
        }

        if (req.TetoMensalUsd.HasValue)
        {
            var teto = Math.Round(req.TetoMensalUsd.Value, 2, MidpointRounding.AwayFromZero);
            await GravarAsync(db, ChaveTetoMensal, teto.ToString("0.00", CultureInfo.InvariantCulture), ct);
            lock (_sync) { _tetoMensalUsd = teto; }
        }
    }

    public async Task RemoverChaveAsync(AppDbContext db, CancellationToken ct)
    {
        await db.Configuracoes.Where(x => x.Chave == ChaveApiKey).ExecuteDeleteAsync(ct);
        lock (_sync)
        {
            _daTela = null;
            _atualizadaEm = null;
        }
    }

    private static async Task GravarAsync(AppDbContext db, string chave, string valor, CancellationToken ct)
    {
        var c = await db.Configuracoes.FirstOrDefaultAsync(x => x.Chave == chave, ct);
        if (c is null)
        {
            c = new Configuracao { Chave = chave };
            db.Configuracoes.Add(c);
        }
        c.Valor = valor;
        c.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
