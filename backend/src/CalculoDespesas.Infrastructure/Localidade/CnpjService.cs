using System.Text.Json;
using CalculoDespesas.Domain.Inventario;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Infrastructure.Localidade;

public record EmpresaCnpj(
    string Cnpj,
    string RazaoSocial,
    string? NomeFantasia,
    string? Cidade,
    string? Uf,
    string? Telefone,
    string? Email,
    string? Situacao,
    string? CnaeCodigo = null,
    string? CnaeDescricao = null,
    int SetorId = 3,
    string SetorNome = "Outras Empresas de Serviços",
    bool SetorPorCnae = false);

/// <summary>Consulta pública de CNPJ (BrasilAPI — dados da Receita Federal + CNAE → Setor Afixcode).</summary>
public class CnpjService(HttpClient http, AppDbContext? db = null)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<EmpresaCnpj?> ConsultarAsync(string cnpj, CancellationToken ct)
    {
        var d = new string(cnpj.Where(char.IsDigit).ToArray());
        if (!CalculadoraInventario.CnpjValido(d)) return null;

        var chave = $"cnpj|{d}";
        if (db is not null)
        {
            var cache = await db.PesquisasCache.AsNoTracking().FirstOrDefaultAsync(p => p.Chave == chave, ct);
            if (cache is not null && cache.CriadoEm >= DateTime.UtcNow.AddDays(-30))
            {
                var cached = JsonSerializer.Deserialize<EmpresaCnpj>(cache.Json, JsonOpts);
                if (cached is not null) return cached;
            }
        }

        using var resp = await http.GetAsync($"https://brasilapi.com.br/api/cnpj/v1/{d}", ct);
        if (!resp.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var r = doc.RootElement;

        string? S(string campo) => r.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s.Trim() : null;
        string? CnaeStr()
        {
            if (!r.TryGetProperty("cnae_fiscal", out var v)) return null;
            return v.ValueKind switch
            {
                JsonValueKind.Number => v.GetInt64().ToString(),
                JsonValueKind.String => v.GetString()?.Trim(),
                _ => null,
            };
        }

        var cnaeCodigo = CnaeStr();
        var cnaeDesc = S("cnae_fiscal_descricao");
        var setor = CnaeSetorMapper.Classificar(cnaeCodigo);

        var empresa = new EmpresaCnpj(
            $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}",
            S("razao_social") ?? "",
            S("nome_fantasia"),
            S("municipio"),
            S("uf"),
            S("ddd_telefone_1"),
            S("email"),
            S("descricao_situacao_cadastral"),
            cnaeCodigo,
            cnaeDesc,
            setor.SetorId,
            setor.SetorNome,
            setor.PorCnae);

        if (db is not null)
        {
            var existente = await db.PesquisasCache.FirstOrDefaultAsync(p => p.Chave == chave, ct);
            var json = JsonSerializer.Serialize(empresa, JsonOpts);
            if (existente is null)
                db.PesquisasCache.Add(new PesquisaCache { Chave = chave, Json = json, CriadoEm = DateTime.UtcNow });
            else
            {
                existente.Json = json;
                existente.CriadoEm = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(ct);
        }

        return empresa;
    }
}
