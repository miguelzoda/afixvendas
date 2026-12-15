namespace CalculoDespesas.Infrastructure.Pesquisa;

public record ModeloIa(string Id, string Nome, string Descricao, decimal UsdEntradaMTok, decimal UsdSaidaMTok);

/// <summary>Modelos disponíveis e tabela de preço da API Anthropic (US$ por milhão de tokens; busca na web US$ 10 por 1.000).</summary>
public static class PrecosIa
{
    public const decimal UsdPorBuscaWeb = 0.01m;

    public static readonly IReadOnlyList<ModeloIa> Modelos =
    [
        new("claude-opus-5-5", "Claude Opus 5.5", "Mais preciso nas pesquisas (padrão)", 4m, 20m),
        new("claude-sonnet-5-5", "Claude Sonnet 5.5", "Cerca de metade do custo, um pouco menos detalhado", 2m, 10m),
        new("claude-haiku-5-5", "Claude Haiku 5.5", "O mais econômico: tokens ~40× mais baratos que o Opus; pesquisa mais simples", 0.10m, 0.50m),
    ];

    public static ModeloIa? Buscar(string? id) => Modelos.FirstOrDefault(m => m.Id == id);

    public static decimal CustoUsd(string? modelo, long entrada, long saida, long buscas)
    {
        var m = Buscar(modelo) ?? Modelos[0];
        return Math.Round(entrada / 1_000_000m * m.UsdEntradaMTok + saida / 1_000_000m * m.UsdSaidaMTok + buscas * UsdPorBuscaWeb, 4);
    }
}
