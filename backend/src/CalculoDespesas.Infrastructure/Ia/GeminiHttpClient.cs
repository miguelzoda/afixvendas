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

    private static readonly string[] PreferenciaFallback =
    [
        "gemini-3.5-flash-lite",
        "gemini-3.8-flash",
        "gemini-2.5-flash-lite",
        "gemini-3-flash-preview",
        "gemini-2.5-flash",
        "gemini-2.0-flash",
    ];

    public async Task<GeminiPromptResponse> GerarConteudoAsync(string apiKey, GeminiPromptRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Chave da API Gemini não configurada.");

        var modeloUsado = req.Model;
        var (ok, status, body) = await EnviarGenerateContentAsync(apiKey, modeloUsado, req, ct);

        if (!ok && status == HttpStatusCode.NotFound)
        {
            var alternativo = await DescobrirModeloAtivoAsync(apiKey, modeloUsado, ct);
            if (!string.IsNullOrWhiteSpace(alternativo))
            {
                modeloUsado = alternativo;
                (ok, status, body) = await EnviarGenerateContentAsync(apiKey, modeloUsado, req, ct);
            }
        }

        if (!ok)
            throw new InvalidOperationException(TraduzirErroHttp(status, modeloUsado, body));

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
                    if (p.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True)
                        continue;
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
                tokensSaida += ctv;
            if (usage.TryGetProperty("thoughtsTokenCount", out var thTok) && thTok.TryGetInt64(out var thv))
                tokensSaida += thv;
        }

        return new GeminiPromptResponse(
            textoBuilder.ToString(),
            tokensEntrada,
            tokensSaida,
            buscasWeb,
            fontes.DistinctBy(f => f.Url).Take(8).ToList(),
            modeloUsado);
    }

    private async Task<(bool Ok, HttpStatusCode Status, string Body)> EnviarGenerateContentAsync(
        string apiKey,
        string modelo,
        GeminiPromptRequest req,
        CancellationToken ct)
    {
        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(modelo)}:generateContent";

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
        return (resp.IsSuccessStatusCode, resp.StatusCode, body);
    }

    private async Task<string?> DescobrirModeloAtivoAsync(string apiKey, string modeloFalhou, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(
                HttpMethod.Get,
                "https://generativelanguage.googleapis.com/v1beta/models?pageSize=100");
            req.Headers.Add("x-goog-api-key", apiKey.Trim());

            using var resp = await http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;

            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Array)
                return null;

            var disponiveis = new List<string>();
            foreach (var m in models.EnumerateArray())
            {
                var name = m.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                if (string.IsNullOrWhiteSpace(name)) continue;

                bool suporta = false;
                if (m.TryGetProperty("supportedGenerationMethods", out var metodos) && metodos.ValueKind == JsonValueKind.Array)
                {
                    foreach (var mt in metodos.EnumerateArray())
                    {
                        if (mt.ValueKind == JsonValueKind.String &&
                            string.Equals(mt.GetString(), "generateContent", StringComparison.OrdinalIgnoreCase))
                        {
                            suporta = true;
                            break;
                        }
                    }
                }
                if (!suporta) continue;

                var id = name.StartsWith("models/", StringComparison.OrdinalIgnoreCase) ? name[7..] : name;
                if (string.Equals(id, modeloFalhou, StringComparison.OrdinalIgnoreCase)) continue;
                disponiveis.Add(id);
            }

            foreach (var pref in PreferenciaFallback)
            {
                var match = disponiveis.FirstOrDefault(d => string.Equals(d, pref, StringComparison.OrdinalIgnoreCase));
                if (match is not null) return match;
            }

            var flashTexto = disponiveis.FirstOrDefault(d =>
                d.Contains("gemini", StringComparison.OrdinalIgnoreCase) &&
                d.Contains("flash", StringComparison.OrdinalIgnoreCase) &&
                !d.Contains("image", StringComparison.OrdinalIgnoreCase) &&
                !d.Contains("audio", StringComparison.OrdinalIgnoreCase) &&
                !d.Contains("tts", StringComparison.OrdinalIgnoreCase) &&
                !d.Contains("embedding", StringComparison.OrdinalIgnoreCase) &&
                !d.Contains("live", StringComparison.OrdinalIgnoreCase));
            if (flashTexto is not null) return flashTexto;

            return disponiveis.FirstOrDefault(d =>
                d.Contains("gemini", StringComparison.OrdinalIgnoreCase) &&
                !d.Contains("image", StringComparison.OrdinalIgnoreCase) &&
                !d.Contains("embedding", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private static string ExtrairMensagemGoogle(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err) &&
                err.TryGetProperty("message", out var msg) &&
                msg.ValueKind == JsonValueKind.String)
            {
                var s = msg.GetString() ?? "";
                return s.Length > 240 ? s[..240] : s;
            }
        }
        catch { }
        return body.Length > 240 ? body[..240] : body;
    }

    private static string TraduzirErroHttp(HttpStatusCode status, string modelo, string body)
    {
        var detalhe = ExtrairMensagemGoogle(body);
        var sufixo = string.IsNullOrWhiteSpace(detalhe) ? "" : $" {detalhe}";
        return status switch
        {
            HttpStatusCode.BadRequest => $"Requisição inválida na API Gemini (400):{sufixo}",
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                $"Chave da API Gemini inválida, expirada ou sem permissão ({(int)status}).{sufixo}",
            HttpStatusCode.NotFound =>
                $"Modelo '{modelo}' não encontrado ou descontinuado na API Gemini (404).{sufixo}",
            HttpStatusCode.TooManyRequests =>
                $"Limite de requisições ou cota da API Gemini atingido (429).{sufixo}",
            HttpStatusCode.ServiceUnavailable =>
                "Serviço do Google Gemini temporariamente indisponível (503). Tente novamente em instantes.",
            _ => $"Falha na API Gemini ({(int)status}).{sufixo}",
        };
    }
}
