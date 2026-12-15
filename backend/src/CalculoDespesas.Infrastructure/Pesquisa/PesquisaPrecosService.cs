using System.Text.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CalculoDespesas.Infrastructure.Pesquisa;

/// <summary>
/// Orquestra a pesquisa de preços: banco de pesquisas (20 dias por cidade, qualquer mês), provedor online e tratamento de falhas.
/// Para plugar outra fonte (ex.: SerpApi/Google Flights, Amadeus), basta registrar outro IProvedorPesquisaPrecos.
/// </summary>
public class PesquisaPrecosService(AppDbContext db, IEnumerable<IProvedorPesquisaPrecos> provedores,
    ILogger<PesquisaPrecosService> log)
{
    /// <summary>Pesquisas ficam guardadas e são reaproveitadas por este tempo; as mais antigas são apagadas.</summary>
    public const int DiasBanco = 20;
    private static readonly TimeSpan ValidadeCache = TimeSpan.FromDays(DiasBanco);
    /// <summary>Depois deste tempo nenhuma pesquisa nova começa (as já iniciadas terminam); as que não começaram usam a planilha.</summary>
    public static readonly TimeSpan LimiteTotal = TimeSpan.FromMinutes(3);
    /// <summary>Tempo máximo de uma pesquisa (uma cidade/região).</summary>
    private static readonly TimeSpan LimitePorPesquisa = TimeSpan.FromSeconds(150);
    private const int Simultaneas = 8;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public bool OnlineDisponivel => provedores.Any(p => p.Disponivel);

    public async Task<Dictionary<string, PesquisaPrecos>> PesquisarVariasAsync(
        IEnumerable<ConsultaPrecos> consultas, bool forcarNova, CancellationToken ct)
    {
        var resultado = new Dictionary<string, PesquisaPrecos>();
        var pendentes = new List<(string chave, ConsultaPrecos c)>();
        await LimparAntigasAsync(ct);

        foreach (var c in consultas.DistinctBy(Chave))
        {
            var chave = Chave(c);
            if (!forcarNova)
            {
                var limite = DateTime.UtcNow - ValidadeCache;
                // mesma cidade/origem (qualquer mês, até 20 dias) com os itens pedidos (ou mais) já pesquisados → não paga de novo
                var prefixo = string.Join('|', chave.Split('|')[..4]) + "|";
                var candidatos = await db.PesquisasCache.AsNoTracking()
                    .Where(p => p.Chave.StartsWith(prefixo) && p.CriadoEm >= limite)
                    .OrderByDescending(p => p.CriadoEm).ToListAsync(ct);
                var cache = candidatos.FirstOrDefault(p => Cobre(p.Chave, chave));
                if (cache is not null)
                {
                    resultado[chave] = JsonSerializer.Deserialize<PesquisaPrecos>(cache.Json, Json)! with
                    {
                        Observacao = $"(cache de {cache.CriadoEm.ToLocalTime():dd/MM/yyyy HH:mm}) " +
                                     JsonSerializer.Deserialize<PesquisaPrecos>(cache.Json, Json)!.Observacao,
                    };
                    continue;
                }
            }
            pendentes.Add((chave, c));
        }

        var provedor = provedores.FirstOrDefault(p => p.Disponivel);
        if (provedor is null)
        {
            foreach (var (chave, c) in pendentes)
                resultado[chave] = new PesquisaPrecos
                {
                    Cidade = c.Cidade, Uf = c.Uf, Sucesso = false, Provedor = "nenhum",
                    Observacao = "Pesquisa online não configurada (defina ANTHROPIC_API_KEY no servidor). Usados os valores da planilha.",
                };
            return resultado;
        }

        using var limitador = new SemaphoreSlim(Simultaneas);
        using var prazoTotal = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazoTotal.CancelAfter(LimiteTotal);
        var tarefas = pendentes.Select(async p =>
        {
            try { await limitador.WaitAsync(prazoTotal.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return (p.chave, r: TempoEsgotado(p.c, provedor.Nome), usou: false);
            }
            try
            {
                using var prazoItem = CancellationTokenSource.CreateLinkedTokenSource(ct); // a que já começou termina (já está sendo paga)
                prazoItem.CancelAfter(LimitePorPesquisa);
                return (p.chave, r: await provedor.PesquisarAsync(p.c, prazoItem.Token), usou: true);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return (p.chave, r: TempoEsgotado(p.c, provedor.Nome), usou: true);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Falha na pesquisa de preços de {Cidade}/{Uf}", p.c.Cidade, p.c.Uf);
                return (p.chave, r: new PesquisaPrecos
                {
                    Cidade = p.c.Cidade, Uf = p.c.Uf, Sucesso = false, Provedor = provedor.Nome,
                    Observacao = MensagemFalha(ex),
                    Modelo = provedor.Nome,
                }, usou: true);
            }
            finally { limitador.Release(); }
        }).ToList();

        var concluidas = await Task.WhenAll(tarefas);
        ct.ThrowIfCancellationRequested(); // o usuário cancelou: não grava nada
        foreach (var (chave, r, usou) in concluidas)
        {
            resultado[chave] = r;
            if (!usou) continue;
            db.UsosIa.Add(new UsoIa
            {
                Tipo = "Pesquisa",
                Descricao = $"Preços em {r.Cidade}/{r.Uf}",
                Modelo = r.Modelo ?? "",
                TokensEntrada = r.TokensEntrada,
                TokensSaida = r.TokensSaida,
                BuscasWeb = r.BuscasWeb,
                CustoUsd = PrecosIa.CustoUsd(r.Modelo, r.TokensEntrada, r.TokensSaida, r.BuscasWeb),
                Sucesso = r.Sucesso,
                Erro = r.Sucesso ? null : r.Observacao,
            });
            if (r.Sucesso)
                db.PesquisasCache.Add(new PesquisaCache { Chave = chave, Json = JsonSerializer.Serialize(r, Json) });
        }
        await db.SaveChangesAsync(ct);
        return resultado;
    }

    private static PesquisaPrecos TempoEsgotado(ConsultaPrecos c, string provedor) => new()
    {
        Cidade = c.Cidade, Uf = c.Uf, Sucesso = false, Provedor = provedor, TempoEsgotado = true,
        Observacao = $"pesquisa não concluída em {LimiteTotal.TotalMinutes:0} min — usados os valores da planilha (calcule de novo para completar; o que já foi pesquisado fica guardado)",
    };

    private static string MensagemFalha(Exception ex)
    {
        var m = ex.Message;
        var motivo =
            m.Contains("credit balance is too low") ? "a conta da Anthropic está sem créditos (adicione em console.anthropic.com → Plans & Billing)" :
            m.Contains("authentication_error") ? "a chave da pesquisa online é inválida ou foi revogada (troque em Parâmetros)" :
            m.Contains("rate_limit") ? "limite de uso da Anthropic atingido — tente novamente em alguns minutos" :
            m.Contains("overloaded") ? "serviço da Anthropic sobrecarregado — tente novamente em alguns minutos" :
            ex is TaskCanceledException ? "a pesquisa demorou demais e foi interrompida" :
            "erro inesperado (" + m.Split('\n')[0] + ")";
        return $"Pesquisa online indisponível: {motivo}. Usados os valores da planilha.";
    }

    /// <summary>A pesquisa guardada cobre todos os itens (P/H/R/C/O) que a nova pede.</summary>
    private static bool Cobre(string guardada, string pedida)
    {
        var g = guardada.Split('|');
        var p = pedida.Split('|');
        if (g.Length != p.Length) return false;
        for (int i = 0; i < p.Length - 5; i++) if (i != IndiceMes && g[i] != p[i]) return false;
        for (int i = p.Length - 5; i < p.Length; i++) if (p[i] != "-" && g[i] == "-") return false;
        return true;
    }

    private const int IndiceMes = 4;

    /// <summary>Apaga as pesquisas de preço com mais de <see cref="DiasBanco"/> dias.</summary>
    public async Task<int> LimparAntigasAsync(CancellationToken ct)
    {
        var limite = DateTime.UtcNow - ValidadeCache;
        return await db.PesquisasCache
            // geolocalização, distâncias e CEPs ficam na mesma tabela, mas não mudam e não custam tokens: são mantidos
            .Where(p => p.CriadoEm < limite && !p.Chave.StartsWith("geo|") && !p.Chave.StartsWith("dist|") && !p.Chave.StartsWith("cepmun|"))
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>Pesquisas de cidade (não de região) ainda válidas, para reaproveitar em cidades vizinhas.</summary>
    public async Task<List<PesquisaPrecos>> RecentesAsync(CancellationToken ct)
    {
        var limite = DateTime.UtcNow - ValidadeCache;
        var prefixo = VersaoMetodo + "|";
        var linhas = await db.PesquisasCache.AsNoTracking()
            .Where(p => p.Chave.StartsWith(prefixo) && p.CriadoEm >= limite)
            .OrderByDescending(p => p.CriadoEm).ToListAsync(ct);
        return linhas
            .Select(l => JsonSerializer.Deserialize<PesquisaPrecos>(l.Json, Json)! with
            {
                Observacao = $"(pesquisa de {l.CriadoEm.ToLocalTime():dd/MM/yyyy})",
            })
            .Where(r => r.Sucesso && !r.Cidade.StartsWith("interior de", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>Muda quando o método de pesquisa muda — resultados antigos deixam de ser reaproveitados.</summary>
    private const string VersaoMetodo = "v2-portais";

    public static string Chave(ConsultaPrecos c) =>
        string.Join('|', VersaoMetodo, Localidades.Normalizar(c.Cidade), c.Uf.ToUpperInvariant(), Localidades.Normalizar(c.CidadeOrigem),
            c.DataIda.ToString("yyyy-MM"), c.PesquisarPassagem ? "P" : "-", c.PesquisarHotel ? "H" : "-",
            c.PesquisarRefeicao ? "R" : "-", c.PesquisarCarro ? "C" : "-", c.PesquisarOnibus ? "O" : "-");
}
