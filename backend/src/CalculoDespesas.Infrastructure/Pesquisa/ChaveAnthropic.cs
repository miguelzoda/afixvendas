using System.Diagnostics;
using Anthropic;
using Anthropic.Models.Messages;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CalculoDespesas.Infrastructure.Pesquisa;

public record StatusChave(bool Configurada, string? Origem, string? Final, DateTime? AtualizadaEm, string Modelo = "");

public record ResultadoTesteIa(bool Ok, bool SemCreditos, string Mensagem, long LatenciaMs, decimal CustoUsd);

/// <summary>
/// Chave e modelo da API Anthropic usados na pesquisa online. Prioridade da chave: a cadastrada na tela
/// (banco local) → Anthropic:ApiKey (appsettings/user-secrets) → variável ANTHROPIC_API_KEY.
/// A chave nunca é devolvida pela API — só os 4 últimos caracteres.
/// </summary>
public class ChaveAnthropic(IConfiguration config)
{
    public const string NomeConfiguracao = "AnthropicApiKey";
    public const string NomeModelo = "AnthropicModelo";
    private string? _daTela;
    private DateTime? _atualizadaEm;
    private string? _modelo;

    private string? DoServidor => config["Anthropic:ApiKey"] is { Length: > 0 } k ? k
        : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") is { Length: > 0 } e ? e : null;

    public string? Valor => _daTela ?? DoServidor;

    /// <summary>Modelo escolhido na tela; senão Anthropic:Modelo; senão Claude Opus 5.5.</summary>
    public string Modelo => _modelo ?? (config["Anthropic:Modelo"] is { Length: > 0 } m ? m : PrecosIa.Modelos[0].Id);

    public StatusChave Status() => new(
        Valor is not null,
        _daTela is not null ? "tela" : DoServidor is not null ? "servidor" : null,
        Valor is { Length: > 4 } v ? v[^4..] : null,
        _daTela is not null ? _atualizadaEm : null,
        Modelo);

    public async Task CarregarAsync(AppDbContext db)
    {
        var c = await db.Configuracoes.AsNoTracking().FirstOrDefaultAsync(x => x.Chave == NomeConfiguracao);
        _daTela = string.IsNullOrWhiteSpace(c?.Valor) ? null : c!.Valor;
        _atualizadaEm = c?.AtualizadoEm;
        var m = await db.Configuracoes.AsNoTracking().FirstOrDefaultAsync(x => x.Chave == NomeModelo);
        _modelo = PrecosIa.Buscar(m?.Valor) is not null ? m!.Valor : null;
    }

    /// <summary>Valida a chave com uma chamada leve (consulta do modelo, sem consumo de tokens) e grava.</summary>
    public async Task<string?> SalvarAsync(AppDbContext db, string chave, string modelo, CancellationToken ct)
    {
        chave = chave.Trim();
        if (!chave.StartsWith("sk-ant-")) return "A chave deve começar com \"sk-ant-\".";
        try
        {
            var client = new AnthropicClient { ApiKey = chave };
            await client.Models.Retrieve(Modelo, cancellationToken: ct);
        }
        catch (Exception ex)
        {
            return ex.Message.Contains("authentication_error") || ex.Message.Contains("Unauthorized")
                ? "Chave inválida ou revogada — confira se copiou a chave inteira."
                : ex.Message.Contains("permission_error") || ex.Message.Contains("Forbidden")
                    ? "A chave não tem permissão para usar o modelo de pesquisa."
                    : "Não foi possível validar a chave agora: " + ex.Message;
        }

        await Gravar(db, NomeConfiguracao, chave, ct);
        _daTela = chave;
        _atualizadaEm = DateTime.UtcNow;
        return null;
    }

    public async Task RemoverAsync(AppDbContext db, CancellationToken ct)
    {
        await db.Configuracoes.Where(x => x.Chave == NomeConfiguracao).ExecuteDeleteAsync(ct);
        _daTela = null;
        _atualizadaEm = null;
    }

    public async Task<string?> DefinirModeloAsync(AppDbContext db, string modelo, CancellationToken ct)
    {
        if (PrecosIa.Buscar(modelo) is null) return "Modelo não disponível.";
        await Gravar(db, NomeModelo, modelo, ct);
        _modelo = modelo;
        return null;
    }

    /// <summary>
    /// Chamada mínima (poucos tokens, sem busca na web) para confirmar que a chave funciona e que a conta tem créditos.
    /// Custo típico: uma fração de centavo de dólar.
    /// </summary>
    public async Task<ResultadoTesteIa> TestarAsync(AppDbContext db, CancellationToken ct)
    {
        if (Valor is null) return new(false, false, "Nenhuma chave cadastrada.", 0, 0);
        var sw = Stopwatch.StartNew();
        var uso = new UsoIa { Tipo = "Teste", Descricao = "Teste de chave e créditos", Modelo = Modelo };
        try
        {
            var client = new AnthropicClient { ApiKey = Valor };
            var resp = await client.Messages.Create(new MessageCreateParams
            {
                Model = Modelo,
                MaxTokens = 64,
                OutputConfig = new OutputConfig { Effort = Effort.Low },
                Messages = [new() { Role = Role.User, Content = "Responda apenas: OK" }],
            }, ct);
            uso.TokensEntrada = resp.Usage.InputTokens;
            uso.TokensSaida = resp.Usage.OutputTokens;
            uso.CustoUsd = PrecosIa.CustoUsd(Modelo, uso.TokensEntrada, uso.TokensSaida, 0);
            uso.Sucesso = true;
            return new(true, false, $"Chave e créditos OK — {PrecosIa.Buscar(Modelo)?.Nome ?? Modelo} respondeu.", sw.ElapsedMilliseconds, uso.CustoUsd);
        }
        catch (Exception ex)
        {
            var m = ex.Message;
            bool semCreditos = m.Contains("credit balance is too low");
            var msg = semCreditos ? "A conta da Anthropic está sem créditos. Adicione créditos em console.anthropic.com → Plans & Billing."
                : m.Contains("authentication_error") ? "Chave inválida ou revogada."
                : m.Contains("rate_limit") ? "Limite de uso atingido — aguarde alguns minutos."
                : m.Contains("overloaded") ? "Serviço da Anthropic sobrecarregado — tente de novo em instantes."
                : "Falha no teste: " + m.Split('\n')[0];
            uso.Sucesso = false;
            uso.Erro = msg;
            return new(false, semCreditos, msg, sw.ElapsedMilliseconds, 0);
        }
        finally
        {
            db.UsosIa.Add(uso);
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    private static async Task Gravar(AppDbContext db, string chave, string valor, CancellationToken ct)
    {
        var c = await db.Configuracoes.FirstOrDefaultAsync(x => x.Chave == chave, ct);
        if (c is null) db.Configuracoes.Add(c = new Configuracao { Chave = chave });
        c.Valor = valor;
        c.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
