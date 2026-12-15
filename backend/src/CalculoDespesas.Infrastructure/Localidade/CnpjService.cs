using System.Text.Json;
using CalculoDespesas.Domain.Inventario;

namespace CalculoDespesas.Infrastructure.Localidade;

public record EmpresaCnpj(string Cnpj, string RazaoSocial, string? NomeFantasia, string? Cidade, string? Uf,
    string? Telefone, string? Email, string? Situacao);

/// <summary>Consulta pública de CNPJ (BrasilAPI — dados da Receita Federal).</summary>
public class CnpjService(HttpClient http)
{
    public async Task<EmpresaCnpj?> ConsultarAsync(string cnpj, CancellationToken ct)
    {
        var d = new string(cnpj.Where(char.IsDigit).ToArray());
        if (!CalculadoraInventario.CnpjValido(d)) return null;
        using var resp = await http.GetAsync($"https://brasilapi.com.br/api/cnpj/v1/{d}", ct);
        if (!resp.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var r = doc.RootElement;
        string? S(string campo) => r.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s.Trim() : null;
        return new EmpresaCnpj(
            $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}",
            S("razao_social") ?? "", S("nome_fantasia"), S("municipio"), S("uf"),
            S("ddd_telefone_1"), S("email"), S("descricao_situacao_cadastral"));
    }
}
