using System.Net;
using System.Text;
using System.Text.Json;
using CalculoDespesas.Domain.Ia;

namespace CalculoDespesas.Infrastructure.Ia;

/// <summary>
/// Cliente REST oficial do Google Gemini (v1beta generateContent) com suporte a Google Search Grounding.
/// </summary>
public class GeminiHttpClient(HttpClient http) : IGeminiClient
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<GeminiPromptResponse> GerarConteudoAsync(string apiKey, GeminiPromptRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Chave da API Gemini não configurada.");

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(req.Model)}:generateContent";

        var generationConfig = new Dictionary<string, object>
        {
            ["temperature"] = req.Temperature,
            ["maxOutputTokens"] = req.MaxOutputTokens,
        };

        // A API v1beta do Gemini rejeita responseMimeType=application/json junto com google_search grounding.
        if (req.ExigirJson && !req.UsarGoogleSearch)
            generationConfig["responseMimeType"] = "application/json";

        var payload = new Dictionary<string, object>
        {
            ["systemInstruction"] = new
            {
                parts = new[] { new { text = req.SystemInstruction } },
            },
            ["contents"] = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = req.UserPrompt } },
                },
            },
            ["generationConfig"] = generationConfig,
        };

        if (req.UsarGoogleSearch)
        {
            payload["tools"] = new object[]
            {
                new Dictionary<string, object> { ["google_search"] = new { } },
            };
        }

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOpts), Encoding.UTF8, "application/json"),
        };
        httpReq.Headers.Add("x-goog-api-key", apiKey.Trim());

        using var resp = await http.SendAsync(httpReq, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(TraduzirErroHttp(resp.StatusCode, body));

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        var textoBuilder = new StringBuilder();
        var fontes = new List<FonteWebIaDto>();
        int buscasWeb = 0;

        if (root.TryGetProperty("candidates", out var candidates) &&
            candidates.ValueKind == JsonValueKind.Array &&
            candidates.GetArrayLength() > 0)
        {
            var c0 = candidates[0];
            if (c0.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in parts.EnumerateArray())
                {
                    if (p.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                        textoBuilder.Append(t.GetString());
                }
            }

            if (c0.TryGetProperty("groundingMetadata", out var gm))
            {
                if (gm.TryGetProperty("webSearchQueries", out var wsq) && wsq.ValueKind == JsonValueKind.Array)
                    buscasWeb = Math.Max(buscasWeb, wsq.GetArrayLength());

                if (gm.TryGetProperty("groundingChunks", out var chunks) && chunks.ValueKind == JsonValueKind.Array)
                {
                    foreach (var chunk in chunks.EnumerateArray())
                    {
                        if (chunk.TryGetProperty("web", out var web))
                        {
                            var uri = web.TryGetProperty("uri", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
                            var title = web.TryGetProperty("title", out var tt) && tt.ValueKind == JsonValueKind.String ? tt.GetString() : null;
                            if (!string.IsNullOrWhiteSpace(uri))
                                fontes.Add(new FonteWebIaDto(string.IsNullOrWhiteSpace(title) ? uri! : title!, uri!));
                        }
                    }
                    if (buscasWeb == 0 && fontes.Count > 0) buscasWeb = 1;
                }
            }
        }

        if (req.UsarGoogleSearch && buscasWeb == 0)
            buscasWeb = 1;

        long tokensEntrada = 0;
        long tokensSaida = 0;
        if (root.TryGetProperty("usageMetadata", out var usage))
        {
            if (usage.TryGetProperty("promptTokenCount", out var pt) && pt.TryGetInt64(out var ptv))
                tokensEntrada = ptv;
            if (usage.TryGetProperty("candidatesTokenCount", out var ctTok) && ctTok.TryGetInt64(out var ctv))
                tokensSaida = ctv;
        }

        return new GeminiPromptResponse(
            textoBuilder.ToString(),
            tokensEntrada,
            tokensSaida,
            buscasWeb,
            fontes.DistinctBy(f => f.Url).Take(8).ToList());
    }

    private static string TraduzirErroHttp(HttpStatusCode status, string body)
    {
        var detalhe = body.Length > 280 ? body[..280] : body;
        return status switch
        {
            HttpStatusCode.BadRequest => $"Requisição inválida na API Gemini (400): {detalhe}",
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Chave da API Gemini inválida, expirada ou sem permissão.",
            HttpStatusCode.TooManyRequests => "Limite de requisições ou cota da API Gemini atingido (429). Aguarde alguns instantes.",
            HttpStatusCode.ServiceUnavailable => "Serviço do Google Gemini temporariamente indisponível (503). Tente novamente em instantes.",
            _ => $"Falha na API Gemini ({(int)status}).",
        };
    }
}
