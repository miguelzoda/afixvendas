using System.Globalization;
using System.Text;

namespace CalculoDespesas.Domain;

public record InfoUf(string Uf, string Estado, string Capital, string Aeroporto);

public static class Localidades
{
    public static readonly IReadOnlyList<InfoUf> Ufs =
    [
        new("AC", "Acre", "Rio Branco", "RBR"),
        new("AL", "Alagoas", "Maceió", "MCZ"),
        new("AP", "Amapá", "Macapá", "MCP"),
        new("AM", "Amazonas", "Manaus", "MAO"),
        new("BA", "Bahia", "Salvador", "SSA"),
        new("CE", "Ceará", "Fortaleza", "FOR"),
        new("DF", "Distrito Federal", "Brasília", "BSB"),
        new("ES", "Espírito Santo", "Vitória", "VIX"),
        new("GO", "Goiás", "Goiânia", "GYN"),
        new("MA", "Maranhão", "São Luís", "SLZ"),
        new("MT", "Mato Grosso", "Cuiabá", "CGB"),
        new("MS", "Mato Grosso do Sul", "Campo Grande", "CGR"),
        new("MG", "Minas Gerais", "Belo Horizonte", "CNF"),
        new("PA", "Pará", "Belém", "BEL"),
        new("PB", "Paraíba", "João Pessoa", "JPA"),
        new("PR", "Paraná", "Curitiba", "CWB"),
        new("PE", "Pernambuco", "Recife", "REC"),
        new("PI", "Piauí", "Teresina", "THE"),
        new("RJ", "Rio de Janeiro", "Rio de Janeiro", "GIG"),
        new("RN", "Rio Grande do Norte", "Natal", "NAT"),
        new("RS", "Rio Grande do Sul", "Porto Alegre", "POA"),
        new("RO", "Rondônia", "Porto Velho", "PVH"),
        new("RR", "Roraima", "Boa Vista", "BVB"),
        new("SC", "Santa Catarina", "Florianópolis", "FLN"),
        new("SP", "São Paulo", "São Paulo", "GRU"),
        new("SE", "Sergipe", "Aracaju", "AJU"),
        new("TO", "Tocantins", "Palmas", "PMW"),
    ];

    public static InfoUf? Buscar(string? uf) =>
        Ufs.FirstOrDefault(u => string.Equals(u.Uf, uf?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Capital ou Interior, comparando a cidade com a capital da UF (sem acento/caixa).</summary>
    public static TipoLocalidade Classificar(string uf, string cidade)
    {
        var info = Buscar(uf);
        if (info is null) return TipoLocalidade.Interior;
        if (info.Uf == "DF") return TipoLocalidade.Capital;
        return Normalizar(info.Capital) == Normalizar(cidade) ? TipoLocalidade.Capital : TipoLocalidade.Interior;
    }

    public static string Normalizar(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var d = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
