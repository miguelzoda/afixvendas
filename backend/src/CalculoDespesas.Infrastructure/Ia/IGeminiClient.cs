using CalculoDespesas.Domain.Ia;

namespace CalculoDespesas.Infrastructure.Ia;

public record GeminiPromptRequest(
    string Model,
    string SystemInstruction,
    string UserPrompt,
    bool UsarGoogleSearch = false,
    bool ExigirJson = false,
    int MaxOutputTokens = 2048,
    double Temperature = 0.1);

public record GeminiPromptResponse(
    string Texto,
    long TokensEntrada,
    long TokensSaida,
    int BuscasWeb,
    List<FonteWebIaDto> Fontes,
    string? ModeloEfetivo = null);

public interface IGeminiClient
{
    Task<GeminiPromptResponse> GerarConteudoAsync(string apiKey, GeminiPromptRequest req, CancellationToken ct);
}
