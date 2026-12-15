using System.Collections.Concurrent;
using System.Net.Http.Json;
using CalculoDespesas.Domain;

namespace CalculoDespesas.Infrastructure.Localidade;

public record EnderecoCep(string Cep, string Cidade, string Uf, string? Bairro, string? Logradouro, TipoLocalidade Classificacao);

/// <summary>Consulta de CEP (ViaCEP) e lista de municípios por UF (IBGE).</summary>
public class LocalidadeService(HttpClient http)
{
    private static readonly ConcurrentDictionary<string, List<string>> CacheMunicipios = new();

    public async Task<EnderecoCep?> BuscarCepAsync(string cep, CancellationToken ct)
    {
        var digitos = new string(cep.Where(char.IsDigit).ToArray());
        if (digitos.Length != 8) return null;
        var r = await http.GetFromJsonAsync<ViaCepResposta>($"https://viacep.com.br/ws/{digitos}/json/", ct);
        if (r is null || string.IsNullOrEmpty(r.localidade)) return null; // CEP inexistente vem como {"erro": true}
        return new EnderecoCep($"{digitos[..5]}-{digitos[5..]}", r.localidade, r.uf ?? "", r.bairro, r.logradouro,
            Localidades.Classificar(r.uf ?? "", r.localidade));
    }

    public async Task<List<string>> MunicipiosAsync(string uf, CancellationToken ct)
    {
        uf = uf.ToUpperInvariant();
        if (Localidades.Buscar(uf) is null) return [];
        if (CacheMunicipios.TryGetValue(uf, out var lista)) return lista;
        var r = await http.GetFromJsonAsync<List<IbgeMunicipio>>(
            $"https://servicodados.ibge.gov.br/api/v1/localidades/estados/{uf}/municipios", ct) ?? [];
        lista = r.Select(m => m.nome).OrderBy(n => n).ToList();
        CacheMunicipios[uf] = lista;
        return lista;
    }

    private record ViaCepResposta(string? cep, string? logradouro, string? bairro, string? localidade, string? uf);
    private record IbgeMunicipio(string nome);
}
