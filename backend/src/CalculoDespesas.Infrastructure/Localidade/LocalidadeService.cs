using System.Net.Http.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Geo;

namespace CalculoDespesas.Infrastructure.Localidade;

public record EnderecoCep(string Cep, string Cidade, string Uf, string? Bairro, string? Logradouro, TipoLocalidade Classificacao);

/// <summary>Consulta de CEP (ViaCEP) e lista de municípios por UF (base offline IBGE 5.571 cidades).</summary>
public class LocalidadeService(HttpClient http)
{
    public async Task<EnderecoCep?> BuscarCepAsync(string cep, CancellationToken ct)
    {
        var digitos = new string(cep.Where(char.IsDigit).ToArray());
        if (digitos.Length != 8) return null;
        var r = await http.GetFromJsonAsync<ViaCepResposta>($"https://viacep.com.br/ws/{digitos}/json/", ct);
        if (r is null || string.IsNullOrEmpty(r.localidade)) return null;
        return new EnderecoCep($"{digitos[..5]}-{digitos[5..]}", r.localidade, r.uf ?? "", r.bairro, r.logradouro,
            Localidades.Classificar(r.uf ?? "", r.localidade));
    }

    public Task<List<string>> MunicipiosAsync(string uf, CancellationToken ct)
    {
        uf = uf.ToUpperInvariant();
        if (Localidades.Buscar(uf) is null) return Task.FromResult<List<string>>([]);
        return Task.FromResult(BaseIbgeOffline.NomesPorUf(uf));
    }

    private record ViaCepResposta(string? cep, string? logradouro, string? bairro, string? localidade, string? uf);
}
