using CalculoDespesas.Domain.Crm;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CalculoDespesas.Infrastructure.Crm;

/// <summary>
/// Configuração da API oficial AfixCRM. Por segurança, o ambiente padrão é sempre "teste"
/// até que o administrador altere explicitamente para "producao".
/// </summary>
public class AfixCrmConfigService(IConfiguration config)
{
    public const string ChaveBaseUrl = "AfixCrmBaseUrl";
    public const string ChaveApiKey = "AfixCrmApiKey";
    public const string ChaveAmbiente = "AfixCrmAmbiente";
    public const string BaseUrlPadrao = "https://sistemas.afixcode.com.br/afixcrm-api";

    private readonly Lock _sync = new();
    private string? _baseUrl;
    private string? _tokenTela;
    private DateTime? _atualizadaEm;
    private string? _ambiente;

    private string? TokenServidor => config["AfixCrm:ApiKey"] is { Length: > 0 } k ? k.Trim()
        : Environment.GetEnvironmentVariable("AFIXCRM_API_KEY") is { Length: > 0 } e ? e.Trim() : null;

    public string BaseUrl
    {
        get
        {
            lock (_sync)
            {
                var raw = _baseUrl ?? config["AfixCrm:BaseUrl"] ?? BaseUrlPadrao;
                return raw.Trim().TrimEnd('/');
            }
        }
    }

    public string Ambiente
    {
        get
        {
            lock (_sync)
            {
                var amb = (_ambiente ?? config["AfixCrm:Ambiente"] ?? "teste").Trim().ToLowerInvariant();
                return amb == "producao" ? "producao" : "teste";
            }
        }
    }

    public string? Token
    {
        get { lock (_sync) return _tokenTela ?? TokenServidor; }
    }

    public StatusCrmConfigDto StatusAdmin()
    {
        lock (_sync)
        {
            var tok = _tokenTela ?? TokenServidor;
            return new StatusCrmConfigDto(
                !string.IsNullOrWhiteSpace(tok),
                BaseUrl,
                Ambiente,
                tok is { Length: > 4 } v ? v[^4..] : null,
                _tokenTela is not null ? _atualizadaEm : null);
        }
    }

    public StatusCrmPublicoDto StatusPublico() => new(!string.IsNullOrWhiteSpace(Token), Ambiente);

    public async Task CarregarAsync(AppDbContext db, CancellationToken ct = default)
    {
        var chaves = new[] { ChaveBaseUrl, ChaveApiKey, ChaveAmbiente };
        var itens = await db.Configuracoes.AsNoTracking()
            .Where(c => chaves.Contains(c.Chave))
            .ToListAsync(ct);

        lock (_sync)
        {
            var url = itens.FirstOrDefault(x => x.Chave == ChaveBaseUrl);
            _baseUrl = string.IsNullOrWhiteSpace(url?.Valor) ? null : url!.Valor.Trim().TrimEnd('/');

            var tok = itens.FirstOrDefault(x => x.Chave == ChaveApiKey);
            _tokenTela = string.IsNullOrWhiteSpace(tok?.Valor) ? null : tok!.Valor.Trim();
            _atualizadaEm = tok?.AtualizadoEm;

            var amb = itens.FirstOrDefault(x => x.Chave == ChaveAmbiente);
            _ambiente = string.IsNullOrWhiteSpace(amb?.Valor) ? null : amb!.Valor.Trim().ToLowerInvariant();
        }
    }

    public async Task<StatusCrmConfigDto> SalvarAsync(AppDbContext db, ConfigurarCrmRequest req, CancellationToken ct)
    {
        var erros = new List<string>();

        if (!string.IsNullOrWhiteSpace(req.BaseUrl) &&
            !Uri.TryCreate(req.BaseUrl.Trim(), UriKind.Absolute, out _))
            erros.Add("Base URL do AfixCRM inválida.");

        if (!string.IsNullOrWhiteSpace(req.Token) && req.Token.Trim().Length < 8)
            erros.Add("O token da API do AfixCRM deve ter pelo menos 8 caracteres.");

        string? novoAmb = null;
        if (!string.IsNullOrWhiteSpace(req.Ambiente))
        {
            var a = req.Ambiente.Trim().ToLowerInvariant();
            if (a != "teste" && a != "producao")
                erros.Add("Ambiente deve ser 'teste' ou 'producao'.");
            else
                novoAmb = a;
        }

        if (erros.Count > 0)
            throw new ValidacaoCrmException(erros);

        if (!string.IsNullOrWhiteSpace(req.BaseUrl))
        {
            var limpa = req.BaseUrl.Trim().TrimEnd('/');
            await GravarAsync(db, ChaveBaseUrl, limpa, ct);
            lock (_sync) { _baseUrl = limpa; }
        }

        if (!string.IsNullOrWhiteSpace(req.Token))
        {
            var tok = req.Token.Trim();
            await GravarAsync(db, ChaveApiKey, tok, ct);
            lock (_sync)
            {
                _tokenTela = tok;
                _atualizadaEm = DateTime.UtcNow;
            }
        }

        if (novoAmb is not null)
        {
            await GravarAsync(db, ChaveAmbiente, novoAmb, ct);
            lock (_sync) { _ambiente = novoAmb; }
        }

        return StatusAdmin();
    }

    public async Task RemoverTokenAsync(AppDbContext db, CancellationToken ct)
    {
        await db.Configuracoes.Where(x => x.Chave == ChaveApiKey).ExecuteDeleteAsync(ct);
        lock (_sync)
        {
            _tokenTela = null;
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
