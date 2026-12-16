using System.Reflection;
using System.Text.Json;

namespace CalculoDespesas.Domain.Geo;

public record MunicipioIbge(int Ibge, string Nome, string Uf, double Lat, double Lon, bool Cap);

/// <summary>
/// Base offline embutida com os 5.571 municípios do IBGE (0 ms, sem dependência de Nominatim/IBGE online).
/// </summary>
public static class BaseIbgeOffline
{
    private static readonly Lazy<DadosIbge> Dados = new(Carregar);

    private static readonly Dictionary<string, string> AliasesCidadeSp = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jabaquara"] = "sao paulo",
        ["cidade de deus"] = "osasco",
        ["unifieo"] = "osasco",
        ["jardim conceicao"] = "osasco",
        ["vila yara"] = "osasco",
        ["alphaville"] = "barueri",
        ["tambore"] = "barueri",
        ["granja viana"] = "cotia",
        ["granjaviana"] = "cotia",
        ["abc"] = "santo andre",
        ["sao bernardo"] = "sao bernardo do campo",
        ["sao caetano"] = "sao caetano do sul",
        ["taboao"] = "taboao da serra",
    };

    public static IReadOnlyList<MunicipioIbge> Todos => Dados.Value.Lista;

    public static MunicipioIbge? Buscar(string? cidade, string? uf)
    {
        if (string.IsNullOrWhiteSpace(cidade) || string.IsNullOrWhiteSpace(uf)) return null;
        var ufNorm = uf.Trim().ToUpperInvariant();
        var cidNorm = Localidades.Normalizar(cidade);
        if (ufNorm == "SP" && AliasesCidadeSp.TryGetValue(cidNorm, out var oficial))
            cidNorm = oficial;

        return Dados.Value.PorChave.TryGetValue($"{cidNorm}|{ufNorm}", out var m) ? m : null;
    }

    public static List<string> NomesPorUf(string uf)
    {
        var ufNorm = (uf ?? "").Trim().ToUpperInvariant();
        return Dados.Value.PorUf.TryGetValue(ufNorm, out var lista) ? lista : [];
    }

    public static List<MunicipioIbge> Pesquisar(string? termo, string? uf = null, int limite = 20)
    {
        var t = Localidades.Normalizar(termo ?? "");
        var ufNorm = string.IsNullOrWhiteSpace(uf) ? null : uf.Trim().ToUpperInvariant();
        IEnumerable<MunicipioIbge> query = Dados.Value.Lista;
        if (ufNorm is not null)
            query = query.Where(m => m.Uf == ufNorm);
        if (t.Length > 0)
            query = query.Where(m => Localidades.Normalizar(m.Nome).Contains(t, StringComparison.Ordinal));

        return query
            .OrderByDescending(m => Localidades.Normalizar(m.Nome).StartsWith(t, StringComparison.Ordinal))
            .ThenByDescending(m => m.Cap)
            .ThenBy(m => m.Nome)
            .Take(Math.Clamp(limite, 1, 50))
            .ToList();
    }

    private static DadosIbge Carregar()
    {
        var asm = Assembly.GetExecutingAssembly();
        var resName = asm.GetManifestResourceNames().Single(n => n.EndsWith("municipios_ibge.json", StringComparison.OrdinalIgnoreCase));
        using var stream = asm.GetManifestResourceStream(resName)!;
        var lista = JsonSerializer.Deserialize<List<MunicipioIbge>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Falha ao carregar municipios_ibge.json.");

        var porChave = new Dictionary<string, MunicipioIbge>(lista.Count, StringComparer.Ordinal);
        var porUf = new Dictionary<string, List<string>>(27, StringComparer.Ordinal);
        foreach (var m in lista)
        {
            var uf = m.Uf.ToUpperInvariant();
            var chave = $"{Localidades.Normalizar(m.Nome)}|{uf}";
            porChave.TryAdd(chave, m);

            if (!porUf.TryGetValue(uf, out var nomes))
            {
                nomes = [];
                porUf[uf] = nomes;
            }
            nomes.Add(m.Nome);
        }

        foreach (var kv in porUf)
            kv.Value.Sort(StringComparer.CurrentCultureIgnoreCase);

        return new DadosIbge(lista, porChave, porUf);
    }

    private sealed record DadosIbge(
        IReadOnlyList<MunicipioIbge> Lista,
        Dictionary<string, MunicipioIbge> PorChave,
        Dictionary<string, List<string>> PorUf);
}
