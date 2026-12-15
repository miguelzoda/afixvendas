using System.Diagnostics;
using System.Text.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CalculoDespesas.Infrastructure.Localidade;

/// <summary>
/// CEP de referência de um município (para unidades importadas sem CEP).
/// 1) ViaCEP por logradouro comum da cidade (Praça/Avenida/Rua) — devolve um CEP real do município;
/// 2) se a cidade tem CEP único (sem logradouros), OpenStreetMap/Nominatim (postcode do município).
/// Resultado guardado no banco: cada cidade é pesquisada uma única vez.
/// </summary>
public class CepMunicipioService(HttpClient http, AppDbContext db, ILogger<CepMunicipioService> log)
{
    private static readonly SemaphoreSlim Nominatim = new(1);
    private static readonly string[] Termos = ["Praça", "Avenida", "Rua"];

    public async Task<Dictionary<(string uf, string cidade), string?>> BuscarVariosAsync(
        IEnumerable<(string uf, string cidade)> cidades, TimeSpan limite, CancellationToken ct)
    {
        var resultado = new Dictionary<(string, string), string?>();
        var pendentes = new List<(string uf, string cidade, string chave)>();
        foreach (var (uf, cidade) in cidades.Distinct())
        {
            var chave = Chave(uf, cidade);
            var c = await db.PesquisasCache.AsNoTracking().FirstOrDefaultAsync(p => p.Chave == chave, ct);
            if (c is not null) resultado[(uf, cidade)] = c.Json == "" ? null : c.Json;
            else pendentes.Add((uf, cidade, chave));
        }
        if (pendentes.Count == 0) return resultado;

        var relogio = Stopwatch.StartNew();
        using var limitador = new SemaphoreSlim(5);
        var tarefas = pendentes.Select(async p =>
        {
            await limitador.WaitAsync(ct);
            try
            {
                if (relogio.Elapsed > limite) return (p, cep: (string?)null, pesquisou: false);
                return (p, cep: await BuscarAsync(p.uf, p.cidade, ct), pesquisou: true);
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "CEP do município {Cidade}/{Uf} não encontrado", p.cidade, p.uf);
                return (p, cep: (string?)null, pesquisou: false);
            }
            finally { limitador.Release(); }
        }).ToList();

        foreach (var (p, cep, pesquisou) in await Task.WhenAll(tarefas))
        {
            resultado[(p.uf, p.cidade)] = cep;
            if (pesquisou) db.PesquisasCache.Add(new PesquisaCache { Chave = p.chave, Json = cep ?? "" });
        }
        await db.SaveChangesAsync(ct);
        return resultado;
    }

    private async Task<string?> BuscarAsync(string uf, string cidade, CancellationToken ct)
    {
        var alvo = Localidades.Normalizar(cidade);
        foreach (var termo in Termos)
        {
            var url = $"https://viacep.com.br/ws/{uf}/{Uri.EscapeDataString(cidade)}/{Uri.EscapeDataString(termo)}/json/";
            using var resp = await http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) continue;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) continue;
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                var loc = e.TryGetProperty("localidade", out var l) ? l.GetString() : null;
                var cep = e.TryGetProperty("cep", out var c) ? c.GetString() : null;
                if (cep is { Length: >= 8 } && Localidades.Normalizar(loc) == alvo) return Formatar(cep);
            }
        }

        // cidade com CEP único: o postcode do município no OpenStreetMap
        var estado = Localidades.Buscar(uf)?.Estado ?? uf;
        await Nominatim.WaitAsync(ct);
        try
        {
            var url = $"https://nominatim.openstreetmap.org/search?city={Uri.EscapeDataString(cidade)}&state={Uri.EscapeDataString(estado)}" +
                      "&country=Brazil&format=json&addressdetails=1&limit=1";
            using var doc = JsonDocument.Parse(await http.GetStringAsync(url, ct));
            await Task.Delay(1000, ct);
            if (doc.RootElement.GetArrayLength() > 0 && doc.RootElement[0].TryGetProperty("address", out var a)
                && a.TryGetProperty("postcode", out var pc) && pc.GetString() is { } postcode
                && new string(postcode.Where(char.IsDigit).ToArray()) is { Length: 8 } d)
                return Formatar(d);
        }
        finally { Nominatim.Release(); }
        return null;
    }

    private static string Formatar(string cep)
    {
        var d = new string(cep.Where(char.IsDigit).ToArray());
        return d.Length == 8 ? $"{d[..5]}-{d[5..]}" : cep;
    }

    private static string Chave(string uf, string cidade) => $"cepmun|{uf.ToUpperInvariant()}|{Localidades.Normalizar(cidade)}";
}
