using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using CalculoDespesas.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CalculoDespesas.Infrastructure.Pesquisa;

public record ConsultaPrecos(
    string Cidade, string Uf, string CidadeOrigem, string UfOrigem,
    DateOnly DataIda, int Noites,
    bool PesquisarPassagem, bool PesquisarHotel, bool PesquisarRefeicao, bool PesquisarCarro, bool PesquisarOnibus = false);

public interface IProvedorPesquisaPrecos
{
    string Nome { get; }
    bool Disponivel { get; }
    Task<PesquisaPrecos> PesquisarAsync(ConsultaPrecos c, CancellationToken ct);
}

/// <summary>
/// Pesquisa preços médios na web (Decolar, Kayak, Google Flights, Trivago, Booking,
/// Localiza/Movida, pesquisas de preço de refeição) usando Claude com a ferramenta de web search.
/// Requer a chave da API (tela de Parâmetros, Anthropic:ApiKey ou ANTHROPIC_API_KEY) — ver <see cref="ChaveAnthropic"/>.
/// </summary>
public class ClaudePesquisaPrecos(IConfiguration config, ChaveAnthropic chave, ILogger<ClaudePesquisaPrecos> log) : IProvedorPesquisaPrecos
{

    public string Nome => "Pesquisa online (Claude + web search)";
    public bool Disponivel => chave.Valor is not null;

    public async Task<PesquisaPrecos> PesquisarAsync(ConsultaPrecos c, CancellationToken ct)
    {
        var client = new AnthropicClient { ApiKey = chave.Valor! };
        var volta = c.DataIda.AddDays(Math.Max(1, c.Noites));
        var pt = CultureInfo.GetCultureInfo("pt-BR");

        var itens = new List<string>();
        if (c.PesquisarPassagem)
            itens.Add($"- passagem_ida_volta: preço médio de passagem aérea ida e volta, classe econômica, por pessoa, " +
                      $"saindo de {c.CidadeOrigem}/{c.UfOrigem} para o aeroporto mais próximo de {c.Cidade}/{c.Uf}, " +
                      $"ida em {c.DataIda.ToString("dd/MM/yyyy", pt)} e volta em {volta.ToString("dd/MM/yyyy", pt)} " +
                      "(consulte Decolar, Kayak, Google Flights, sites das companhias LATAM/GOL/Azul, 123milhas, MaxMilhas).");
        if (c.PesquisarOnibus)
            itens.Add($"- onibus_ida_volta: preço médio de passagem de ônibus rodoviário ida e volta, por pessoa (convencional/executivo), " +
                      $"saindo de {c.CidadeOrigem}/{c.UfOrigem} para {c.Cidade}/{c.Uf}, ida em {c.DataIda.ToString("dd/MM/yyyy", pt)} " +
                      "(consulte ClickBus, Buser, Quero Passagem, Guichê Virtual e sites das viações).");
        if (c.PesquisarHotel)
            itens.Add($"- hotel_diaria_duplo: diária média de quarto DUPLO (2 pessoas) em hotel econômico/executivo (2-3 estrelas) em {c.Cidade}/{c.Uf} " +
                      "(consulte Trivago, Booking, Decolar, Hoteis.com, Kayak).");
        if (c.PesquisarRefeicao)
            itens.Add($"- almoco_medio e jantar_medio: preço médio de UMA refeição (prato executivo/self-service com bebida) em {c.Cidade}/{c.Uf} " +
                      "(use pesquisas de preço médio de refeição — ex.: ABBT/Abrasel, VR, Ticket, Alelo, Sodexo/Pluxee — e cardápios locais).");
        if (c.PesquisarCarro)
            itens.Add($"- locacao_carro_diaria: diária média de locação de carro econômico com seguro básico em {c.Cidade}/{c.Uf} " +
                      "(consulte Localiza, Movida, Unidas, Kayak, Rentcars).");

        var prompt = $"""
            Você está apoiando o orçamento de despesas de viagem de uma equipe técnica de inventário.
            Pesquise na web valores ATUAIS em reais (BRL) para {c.Cidade}/{c.Uf}, Brasil:

            {string.Join("\n", itens)}

            Regras:
            - Use apenas portais de preço confiáveis (companhias aéreas, agências e comparadores de viagem, redes de hotéis,
              locadoras de carro e pesquisas de preço de refeição). As buscas já estão limitadas a esses sites.
            - Para passagem, hospedagem e locação: colete de 2 a 4 cotações reais, de portais diferentes quando possível,
              e informe a MÉDIA ARITMÉTICA delas (não o menor valor promocional nem o maior).
            - Em "fontes", liste CADA cotação usada: item, portal, URL e o valor em R$ ("valor"). A média informada deve bater com elas.
            - Se não encontrar dado da cidade, use a cidade-polo mais próxima e diga isso na observação.
            - Itens não solicitados devem vir como null.
            - Responda somente com o JSON no formato pedido.
            """;

        var schema = new Dictionary<string, JsonElement>
        {
            ["type"] = J("object"),
            ["additionalProperties"] = J(false),
            ["required"] = J(new[] { "passagem_ida_volta", "onibus_ida_volta", "hotel_diaria_duplo", "almoco_medio", "jantar_medio", "locacao_carro_diaria", "fontes", "observacao" }),
            ["properties"] = J(new Dictionary<string, object>
            {
                ["passagem_ida_volta"] = new { type = new[] { "number", "null" } },
                ["onibus_ida_volta"] = new { type = new[] { "number", "null" } },
                ["hotel_diaria_duplo"] = new { type = new[] { "number", "null" } },
                ["almoco_medio"] = new { type = new[] { "number", "null" } },
                ["jantar_medio"] = new { type = new[] { "number", "null" } },
                ["locacao_carro_diaria"] = new { type = new[] { "number", "null" } },
                ["observacao"] = new { type = "string" },
                ["fontes"] = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        required = new[] { "item", "origem", "url", "valor" },
                        properties = new
                        {
                            item = new { type = "string" },
                            origem = new { type = "string" },
                            url = new { type = "string" },
                            valor = new { type = new[] { "number", "null" } },
                        },
                    },
                },
            }),
        };

        // Haiku: busca básica (a de filtragem dinâmica é só Opus/Sonnet) e sem fallback no servidor
        bool haiku = chave.Modelo.StartsWith("claude-haiku", StringComparison.Ordinal);
        var local = new BetaUserLocation { Country = "BR", Region = c.Uf, City = c.Cidade.StartsWith("interior", StringComparison.OrdinalIgnoreCase) ? null : c.Cidade };
        // ~2 buscas por item (média de portais diferentes), com teto: cada busca custa US$ 0,01 e traz milhares de tokens
        long buscas = Math.Clamp(itens.Count * 2, 3, 8);
        var parametros = new MessageCreateParams
        {
            Model = chave.Modelo,
            MaxTokens = 8000,
            OutputConfig = new BetaOutputConfig
            {
                Effort = Effort.Medium,
                Format = new BetaJsonOutputFormat { Schema = schema },
            },
            Tools = haiku
                ? [new BetaWebSearchTool20250305 { MaxUses = buscas, UserLocation = local, AllowedDomains = PortaisConfiaveis }]
                : [new BetaWebSearchTool20260209 { MaxUses = buscas, UserLocation = local, AllowedDomains = PortaisConfiaveis }],
            Messages = [new() { Role = Role.User, Content = prompt }],
        };
        if (!haiku) parametros = parametros with { Betas = ["server-side-fallback-2026-07-01"], Fallbacks = new Default() };

        var resp = await client.Beta.Messages.Create(parametros, ct);
        var uso = (Modelo: chave.Modelo, Entrada: resp.Usage.InputTokens + (resp.Usage.CacheCreationInputTokens ?? 0) + (resp.Usage.CacheReadInputTokens ?? 0),
            Saida: resp.Usage.OutputTokens, Buscas: resp.Usage.ServerToolUse?.WebSearchRequests ?? 0);
        PesquisaPrecos ComUso(PesquisaPrecos p) => p with { Modelo = uso.Modelo, TokensEntrada = uso.Entrada, TokensSaida = uso.Saida, BuscasWeb = uso.Buscas };

        if (resp.StopReason == "refusal")
            return ComUso(Falha(c, "A pesquisa foi recusada pelo modelo."));
        if (resp.StopReason == "pause_turn")
            return ComUso(Falha(c, "A pesquisa excedeu o limite de buscas; tente novamente."));

        var texto = string.Concat(resp.Content
            .Select(b => b.TryPickText(out var t) ? t.Text : "")).Trim();
        var json = Regex.Match(texto, @"\{[\s\S]*\}").Value;
        if (json.Length == 0)
        {
            log.LogWarning("Resposta da pesquisa sem JSON: {Texto}", texto);
            return ComUso(Falha(c, "Resposta da pesquisa em formato inesperado."));
        }

        var r = JsonSerializer.Deserialize<RespostaJson>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        decimal? Media(decimal? informado, params string[] chaves)
        {
            var vals = (r.fontes ?? []).Where(f => f.valor is > 0 && chaves.Any(k => Localidades.Normalizar(f.item).Contains(k))
                                                  && (chaves[0] != "passag" || !Localidades.Normalizar(f.item).Contains("onibus")))
                .Select(f => f.valor!.Value).ToList();
            return vals.Count >= 2 ? Math.Round(vals.Average(), 2) : informado;
        }
        r = r with
        {
            passagem_ida_volta = Media(r.passagem_ida_volta, "passag", "aere", "voo"),
            hotel_diaria_duplo = Media(r.hotel_diaria_duplo, "hotel", "hosped"),
            locacao_carro_diaria = Media(r.locacao_carro_diaria, "carro", "locac"),
        };
        return ComUso(new PesquisaPrecos
        {
            Cidade = c.Cidade,
            Uf = c.Uf,
            PassagemIdaVolta = Positivo(r.passagem_ida_volta),
            OnibusIdaVolta = Positivo(r.onibus_ida_volta),
            HotelDiariaDuplo = Positivo(r.hotel_diaria_duplo),
            AlmocoMedio = Positivo(r.almoco_medio),
            JantarMedio = Positivo(r.jantar_medio),
            LocacaoCarroDiaria = Positivo(r.locacao_carro_diaria),
            Fontes = (r.fontes ?? []).Select(f => new FontePreco(f.item, f.origem, f.url, Positivo(f.valor))).ToList(),
            Observacao = r.observacao,
            Provedor = Nome,
            Sucesso = true,
        });
    }

    private PesquisaPrecos Falha(ConsultaPrecos c, string motivo) =>
        new() { Cidade = c.Cidade, Uf = c.Uf, Provedor = Nome, Sucesso = false, Observacao = motivo };

    private static decimal? Positivo(decimal? v) => v is > 0 ? Math.Round(v.Value, 2) : null;
    private static JsonElement J(object o) => JsonSerializer.SerializeToElement(o);

    private record FonteJson(string item, string origem, string? url, decimal? valor);

    /// <summary>Portais onde a pesquisa pode buscar: companhias aéreas, agências/comparadores, hotéis, locadoras e pesquisas de refeição.</summary>
    public static readonly string[] PortaisConfiaveis =
    [
        // voos
        "latamairlines.com", "voegol.com.br", "voeazul.com.br", "decolar.com", "kayak.com.br", "skyscanner.com.br",
        "123milhas.com", "maxmilhas.com.br", "viajanet.com.br", "submarinoviagens.com.br",
        // hospedagem
        "booking.com", "trivago.com.br", "hoteis.com", "expedia.com.br", "tripadvisor.com.br", "accor.com", "ibis.com", "atlanticahotels.com.br",
        // locação de carro
        "localiza.com", "movida.com.br", "unidas.com.br", "rentcars.com", "foco.com.br",
        // ônibus
        "clickbus.com.br", "buser.com.br", "queropassagem.com.br", "guichevirtual.com.br",
        // refeição (pesquisas de preço médio)
        "abrasel.com.br", "pluxee.com.br", "vr.com.br", "ticket.com.br", "alelo.com.br",
    ];
    private record RespostaJson(decimal? passagem_ida_volta, decimal? onibus_ida_volta, decimal? hotel_diaria_duplo, decimal? almoco_medio,
        decimal? jantar_medio, decimal? locacao_carro_diaria, List<FonteJson>? fontes, string? observacao);
}
