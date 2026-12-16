using System.Globalization;
using System.Text.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CalculoDespesas.Infrastructure.Localidade;

/// <summary>
/// Distância rodoviária entre duas cidades: geocodificação no Nominatim (OpenStreetMap) e rota no OSRM.
/// Resultado guardado no banco (distâncias não mudam), para não repetir consultas.
/// </summary>
public class DistanciaService(HttpClient http, AppDbContext db, ILogger<DistanciaService> log)
{
    private static readonly SemaphoreSlim Nominatim = new(1); // política do Nominatim: 1 requisição/s

    public async Task<decimal?> RodoviariaKmAsync(string cidadeOrigem, string ufOrigem, string cidadeDestino, string ufDestino, CancellationToken ct)
    {
        if (Localidades.Normalizar(cidadeOrigem) == Localidades.Normalizar(cidadeDestino) &&
            string.Equals(ufOrigem, ufDestino, StringComparison.OrdinalIgnoreCase))
            return 0;

        var chave = $"dist|{Localidades.Normalizar(cidadeOrigem)}|{ufOrigem.ToUpperInvariant()}|{Localidades.Normalizar(cidadeDestino)}|{ufDestino.ToUpperInvariant()}";
        var cache = await db.PesquisasCache.AsNoTracking().FirstOrDefaultAsync(p => p.Chave == chave, ct);
        if (cache is not null) return decimal.Parse(cache.Json, CultureInfo.InvariantCulture);

        try
        {
            var a = await GeocodificarAsync(cidadeOrigem, ufOrigem, ct);
            var b = await GeocodificarAsync(cidadeDestino, ufDestino, ct);
            if (a is null || b is null) return null;

            var url = string.Create(CultureInfo.InvariantCulture,
                $"https://router.project-osrm.org/route/v1/driving/{a.Value.lon},{a.Value.lat};{b.Value.lon},{b.Value.lat}?overview=false");
            using var doc = JsonDocument.Parse(await http.GetStringAsync(url, ct));
            var metros = doc.RootElement.GetProperty("routes")[0].GetProperty("distance").GetDouble();
            var km = Math.Round((decimal)metros / 1000m, 0);

            db.PesquisasCache.Add(new PesquisaCache { Chave = chave, Json = km.ToString(CultureInfo.InvariantCulture) });
            await db.SaveChangesAsync(ct);
            return km;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Falha OSRM {Origem}/{UfO} → {Destino}/{UfD}; usando estimativa Haversine", cidadeOrigem, ufOrigem, cidadeDestino, ufDestino);
            var a = BaseIbgeOffline.Buscar(cidadeOrigem, ufOrigem);
            var b = BaseIbgeOffline.Buscar(cidadeDestino, ufDestino);
            if (a is not null && b is not null)
                return Logistica.KmEstrada(new Coordenada(a.Lat, a.Lon), new Coordenada(b.Lat, b.Lon));
            return null;
        }
    }

    /// <summary>Coordenadas já guardadas no banco, por "cidade|UF" normalizado (uma leitura só).</summary>
    public async Task<Dictionary<string, Coordenada>> CoordenadasGuardadasAsync(CancellationToken ct)
    {
        var linhas = await db.PesquisasCache.AsNoTracking().Where(p => p.Chave.StartsWith("geo|")).Select(p => new { p.Chave, p.Json }).ToListAsync(ct);
        var r = new Dictionary<string, Coordenada>();
        foreach (var l in linhas)
            if (l.Json.Split(';') is [var la, var lo])
                r[l.Chave[4..]] = new(double.Parse(la, CultureInfo.InvariantCulture), double.Parse(lo, CultureInfo.InvariantCulture));
        return r;
    }

    public static string ChaveCidade(string cidade, string uf) => $"{Localidades.Normalizar(cidade)}|{uf.ToUpperInvariant()}";

    /// <summary>Coordenadas da cidade (base IBGE offline -> banco -> Nominatim); null se não encontrada.</summary>
    public async Task<Coordenada?> CoordenadaAsync(string cidade, string uf, CancellationToken ct)
    {
        if (BaseIbgeOffline.Buscar(cidade, uf) is { } ibge)
            return new Coordenada(ibge.Lat, ibge.Lon);
        try { return await GeocodificarAsync(cidade, uf, ct) is { } x ? new Coordenada(x.lat, x.lon) : null; }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "Falha ao localizar {Cidade}/{Uf}", cidade, uf);
            return null;
        }
    }

    private async Task<(double lat, double lon)?> GeocodificarAsync(string cidade, string uf, CancellationToken ct)
    {
        if (BaseIbgeOffline.Buscar(cidade, uf) is { } ibge)
            return (ibge.Lat, ibge.Lon);

        var chave = $"geo|{Localidades.Normalizar(cidade)}|{uf.ToUpperInvariant()}";
        var cache = await db.PesquisasCache.AsNoTracking().FirstOrDefaultAsync(p => p.Chave == chave, ct);
        if (cache is not null && cache.Json.Split(';') is [var la, var lo])
            return (double.Parse(la, CultureInfo.InvariantCulture), double.Parse(lo, CultureInfo.InvariantCulture));
        var r = await GeocodificarOnlineAsync(cidade, uf, ct);
        if (r is { } x)
        {
            db.PesquisasCache.Add(new PesquisaCache { Chave = chave, Json = string.Create(CultureInfo.InvariantCulture, $"{x.lat};{x.lon}") });
            await db.SaveChangesAsync(ct);
        }
        return r;
    }

    private async Task<(double lat, double lon)?> GeocodificarOnlineAsync(string cidade, string uf, CancellationToken ct)
    {
        var estado = Localidades.Buscar(uf)?.Estado ?? uf;
        var url = $"https://nominatim.openstreetmap.org/search?city={Uri.EscapeDataString(cidade)}" +
                  $"&state={Uri.EscapeDataString(estado)}&country=Brazil&format=json&limit=1";
        await Nominatim.WaitAsync(ct);
        try
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync(url, ct));
            await Task.Delay(1000, ct);
            if (doc.RootElement.GetArrayLength() == 0) return null;
            var r = doc.RootElement[0];
            return (double.Parse(r.GetProperty("lat").GetString()!, CultureInfo.InvariantCulture),
                    double.Parse(r.GetProperty("lon").GetString()!, CultureInfo.InvariantCulture));
        }
        finally { Nominatim.Release(); }
    }
}
