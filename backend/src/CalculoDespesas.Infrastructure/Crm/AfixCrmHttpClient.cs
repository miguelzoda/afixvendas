using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using CalculoDespesas.Domain.Crm;
using Microsoft.Extensions.Logging;

namespace CalculoDespesas.Infrastructure.Crm;

/// <summary>
/// Cliente HTTP oficial para a API REST do AfixCRM.
/// Envia X-Api-Key e X-Ambiente: teste (quando em testes), trata HTTP 429 com backoff
/// e nunca executa DELETE ou aprovação de proposta.
/// </summary>
public class AfixCrmHttpClient(
    HttpClient http,
    AfixCrmConfigService config,
    ILogger<AfixCrmHttpClient> log) : IAfixCrmClient
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<ResultadoTesteCrmDto> TestarConexaoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config.Token))
            return new ResultadoTesteCrmDto(false, config.Ambiente, "Token do AfixCRM não configurado.", 0);

        var sw = Stopwatch.StartNew();
        try
        {
            using var doc = await SendJsonAsync(HttpMethod.Get, "/api/crm/proposal-models", null, ct);
            var modelos = ExtrairOpcoes(doc.RootElement, apenasAtivos: true);
            return new ResultadoTesteCrmDto(
                true,
                config.Ambiente,
                $"Conexão OK ({config.Ambiente.ToUpperInvariant()}) — {modelos.Count} modelo(s) de proposta ativo(s) lido(s).",
                sw.ElapsedMilliseconds);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new ResultadoTesteCrmDto(false, config.Ambiente, ex.Message, sw.ElapsedMilliseconds);
        }
    }

    public async Task<List<CrmEmpresaDto>> BuscarEmpresasAsync(string? busca, CancellationToken ct)
    {
        var qs = $"/api/crm/companies?page=1&pageSize=20" +
                 (string.IsNullOrWhiteSpace(busca) ? "" : $"&search={Uri.EscapeDataString(busca.Trim())}");
        using var doc = await SendJsonAsync(HttpMethod.Get, qs, null, ct);
        var lista = new List<CrmEmpresaDto>();

        foreach (var el in EnumerarLista(doc.RootElement))
        {
            var id = LerStr(el, "id", "companyId");
            var nome = LerStr(el, "nome", "razaoSocial", "name", "nomeFantasia", "tradeName");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(nome)) continue;
            lista.Add(new CrmEmpresaDto(
                id,
                nome,
                LerStr(el, "cnpj", "document"),
                LerStr(el, "enderecoCidade", "city", "cidade"),
                LerStr(el, "state", "uf", "enderecoUf")));
        }
        return lista;
    }

    public async Task<List<CrmNegocioDto>> ListarNegociosAsync(string? companyId, CancellationToken ct)
    {
        var qs = "/api/crm/deals?status=Aberto&page=1&pageSize=30" +
                 (string.IsNullOrWhiteSpace(companyId) ? "" : $"&companyId={Uri.EscapeDataString(companyId.Trim())}");
        using var doc = await SendJsonAsync(HttpMethod.Get, qs, null, ct);
        var lista = new List<CrmNegocioDto>();

        foreach (var el in EnumerarLista(doc.RootElement))
        {
            var id = LerStr(el, "id", "dealId");
            var titulo = LerStr(el, "title", "titulo", "name", "nome");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(titulo)) continue;
            lista.Add(new CrmNegocioDto(
                id,
                titulo,
                LerStr(el, "statusNome", "status"),
                LerStr(el, "companyId"),
                LerStr(el, "nomeEmpresa", "companyName", "empresaNome"),
                LerDecimal(el, "value", "valor", "amount"),
                LerStr(el, "nomeEtapa", "stageName", "etapa")));
        }
        return lista;
    }

    public async Task<CrmReferenciasPropostaDto> ObterReferenciasPropostaAsync(string? buscaCatalogo, CancellationToken ct)
    {
        var catPath = "/api/crm/proposal-catalog" +
                      (string.IsNullOrWhiteSpace(buscaCatalogo) ? "" : $"?search={Uri.EscapeDataString(buscaCatalogo.Trim())}");

        using var docModelos = await SendJsonAsync(HttpMethod.Get, "/api/crm/proposal-models", null, ct);
        using var docPag = await SendJsonAsync(HttpMethod.Get, "/api/crm/proposal-payment-forms", null, ct);
        using var docCat = await SendJsonAsync(HttpMethod.Get, catPath, null, ct);

        return new CrmReferenciasPropostaDto(
            ExtrairOpcoes(docModelos.RootElement, apenasAtivos: true),
            ExtrairFormasPagamento(docPag.RootElement),
            ExtrairOpcoes(docCat.RootElement));
    }

    public async Task<CrmPublicarPropostaResponse> PublicarPropostaAsync(
        string dealId,
        CrmPublicarPropostaRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dealId))
            throw new ValidacaoCrmException(["Informe o negócio (Deal ID) do AfixCRM."]);
        if (req.Items is null || req.Items.Count == 0)
            throw new ValidacaoCrmException(["Informe ao menos um item de catálogo para publicar a proposta."]);

        var payload = new
        {
            modelId = string.IsNullOrWhiteSpace(req.ModelId) ? null : req.ModelId.Trim(),
            items = req.Items.Select(i => new
            {
                catalogItemId = i.CatalogItemId,
                quantity = (double)i.Quantity,
                discountPercent = (double)i.DiscountPercent,
                durationMonths = i.DurationMonths,
                unitPrice = (double)i.UnitPrice,
            }).ToList(),
            paymentFormId = string.IsNullOrWhiteSpace(req.PaymentFormId) ? null : req.PaymentFormId.Trim(),
            validityDays = req.ValidityDays > 0 ? req.ValidityDays : 15,
            notes = req.Notes,
        };

        using var doc = await SendJsonAsync(
            HttpMethod.Post,
            $"/api/crm/deals/{Uri.EscapeDataString(dealId.Trim())}/proposals",
            payload,
            ct);

        var proposalId = LerStr(doc.RootElement, "id", "proposalId")
                         ?? (doc.RootElement.TryGetProperty("data", out var d) ? LerStr(d, "id", "proposalId") : null)
                         ?? "";
        var sigla = LerStr(doc.RootElement, "sigla", "numero")
                    ?? (doc.RootElement.TryGetProperty("data", out var dSigla) ? LerStr(dSigla, "sigla", "numero") : null);

        if (string.IsNullOrWhiteSpace(proposalId))
            throw new ValidacaoCrmException(["Proposta enviada, mas o AfixCRM não retornou o identificador da proposta."]);

        string? linkPublico = null;
        if (req.GerarLinkPublico)
        {
            try
            {
                using var linkDoc = await SendJsonAsync(
                    HttpMethod.Post,
                    $"/api/crm/deals/{Uri.EscapeDataString(dealId.Trim())}/proposals/{Uri.EscapeDataString(proposalId)}/link",
                    null,
                    ct);
                linkPublico = LerStr(linkDoc.RootElement, "url", "link", "publicUrl")
                              ?? (linkDoc.RootElement.TryGetProperty("data", out var ld) ? LerStr(ld, "url", "link", "publicUrl") : null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Falha ao gerar link público da proposta {ProposalId} no AfixCRM.", proposalId);
            }
        }

        if (req.RegistrarNotaResumo && !string.IsNullOrWhiteSpace(req.Notes))
        {
            try
            {
                await SendJsonAsync(
                    HttpMethod.Post,
                    $"/api/crm/deals/{Uri.EscapeDataString(dealId.Trim())}/data/notes/items",
                    new { item = new { title = "Proposta AfixVendas", body = req.Notes } },
                    ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Falha ao registrar nota da proposta {ProposalId} no negócio {DealId} do AfixCRM.", proposalId, dealId);
            }
        }

        var rotuloNum = string.IsNullOrWhiteSpace(sigla) ? "" : $" #{sigla}";
        return new CrmPublicarPropostaResponse(
            proposalId,
            linkPublico,
            config.Ambiente,
            $"Proposta{rotuloNum} criada no AfixCRM ({config.Ambiente.ToUpperInvariant()}).");
    }

    private async Task<JsonDocument> SendJsonAsync(HttpMethod method, string relativeUrl, object? body, CancellationToken ct)
    {
        var token = config.Token;
        if (string.IsNullOrWhiteSpace(token))
            throw new ValidacaoCrmException(["Token do AfixCRM não configurado. Cadastre em Parâmetros → Integrações."]);

        var url = config.BaseUrl + relativeUrl;
        var amb = config.Ambiente;

        for (int tentativa = 0; tentativa < 3; tentativa++)
        {
            using var req = new HttpRequestMessage(method, url);
            req.Headers.Add("X-Api-Key", token);
            req.Headers.Add("X-Ambiente", amb == "producao" ? "producao" : "teste");
            req.Headers.TryAddWithoutValidation("User-Agent", "AfixVendas/1.0");

            if (body is not null)
                req.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");

            using var resp = await http.SendAsync(req, ct);
            var text = await resp.Content.ReadAsStringAsync(ct);

            if (resp.StatusCode == HttpStatusCode.TooManyRequests && tentativa < 2)
            {
                var delay = resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2);
                if (delay > TimeSpan.FromSeconds(5)) delay = TimeSpan.FromSeconds(5);
                await Task.Delay(delay, ct);
                continue;
            }

            if (!resp.IsSuccessStatusCode)
            {
                var resumo = text.Length > 260 ? text[..260] : text;
                throw new ValidacaoCrmException([$"AfixCRM retornou HTTP {(int)resp.StatusCode}: {resumo}"]);
            }

            if (string.IsNullOrWhiteSpace(text))
                return JsonDocument.Parse("{}");

            return JsonDocument.Parse(text);
        }

        throw new ValidacaoCrmException(["Limite de requisições do AfixCRM atingido (429). Tente novamente em alguns segundos."]);
    }

    private static IEnumerable<JsonElement> EnumerarLista(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
            return root.EnumerateArray();

        foreach (var prop in new[] { "items", "data", "results", "records" })
        {
            if (root.TryGetProperty(prop, out var arr) && arr.ValueKind == JsonValueKind.Array)
                return arr.EnumerateArray();
        }
        return [];
    }

    private static List<CrmOpcaoSimplesDto> ExtrairOpcoes(JsonElement root, bool apenasAtivos = false)
    {
        var lista = new List<CrmOpcaoSimplesDto>();
        foreach (var el in EnumerarLista(root))
        {
            if (apenasAtivos && el.TryGetProperty("ativo", out var at) && at.ValueKind == JsonValueKind.False)
                continue;
            var id = LerStr(el, "id", "codigo", "code");
            var nome = LerStr(el, "name", "nome", "title", "titulo", "description", "descricao");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(nome)) continue;
            lista.Add(new CrmOpcaoSimplesDto(
                id,
                nome,
                LerDecimal(el, "unitPrice", "price", "preco", "valor"),
                LerStr(el, "unit", "unidade")));
        }
        return lista;
    }

    private static List<CrmOpcaoSimplesDto> ExtrairFormasPagamento(JsonElement root)
    {
        var ordenadas = new List<(int Ordem, CrmOpcaoSimplesDto Dto)>();
        foreach (var el in EnumerarLista(root))
        {
            var id = LerStr(el, "id", "codigo", "code");
            var nome = LerStr(el, "name", "nome", "title", "titulo");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(nome)) continue;
            var cobranca = LerStr(el, "cobranca");
            var nomeExibicao = string.IsNullOrWhiteSpace(cobranca) ? nome : $"{nome} ({cobranca})";
            int ordem = string.Equals(cobranca, "P&S", StringComparison.OrdinalIgnoreCase) ? 0
                : string.Equals(cobranca, "MRR", StringComparison.OrdinalIgnoreCase) ? 2 : 1;
            ordenadas.Add((ordem, new CrmOpcaoSimplesDto(id, nomeExibicao, null, cobranca)));
        }
        return ordenadas.OrderBy(x => x.Ordem).Select(x => x.Dto).ToList();
    }

    private static string? LerStr(JsonElement el, params string[] nomes)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        foreach (var n in nomes)
        {
            if (el.TryGetProperty(n, out var v))
            {
                if (v.ValueKind == JsonValueKind.String)
                {
                    var s = v.GetString();
                    if (!string.IsNullOrWhiteSpace(s)) return s.Trim();
                }
                else if (v.ValueKind == JsonValueKind.Number)
                {
                    return v.GetRawText();
                }
            }
        }
        return null;
    }

    private static decimal? LerDecimal(JsonElement el, params string[] nomes)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        foreach (var n in nomes)
        {
            if (el.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var dec))
                return dec;
        }
        return null;
    }
}
