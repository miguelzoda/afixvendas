using System.Globalization;
using System.Text.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CalculoDespesas.Infrastructure.Localidade;

public record RotaRodoviariaResultado(decimal Km, List<double[]> Coordenadas, bool RotaComprovada);

/// <summary>
/// Distância rodoviária entre duas cidades: geocodificação no Nominatim (OpenStreetMap) e rota no OSRM.
/// Resultado guardado no banco (distâncias não mudam), para não repetir consultas.
/// </summary>
public class DistanciaService(HttpClient http, AppDbContext db, ILogger<DistanciaService> log)
{
    private static readonly SemaphoreSlim Nominatim = new(1); // política do Nominatim: 1 requisição/s
    private static readonly JsonSerializerOptions RotaJsonOpts = new(JsonSerializerDefaults.Web);
    private const int MaxPontosGeometria = 350;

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
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(4));
            using var doc = JsonDocument.Parse(await http.GetStringAsync(url, cts.Token));
            var metros = doc.RootElement.GetProperty("routes")[0].GetProperty("distance").GetDouble();
            var km = Math.Round((decimal)metros / 1000m, 0);

            db.PesquisasCache.Add(new PesquisaCache { Chave = chave, Json = km.ToString(CultureInfo.InvariantCulture) });
            await db.SaveChangesAsync(ct);
            return km;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "Falha OSRM {Origem}/{UfO} → {Destino}/{UfD}; usando estimativa Haversine", cidadeOrigem, ufOrigem, cidadeDestino, ufDestino);
            var a = BaseIbgeOffline.Buscar(cidadeOrigem, ufOrigem);
            var b = BaseIbgeOffline.Buscar(cidadeDestino, ufDestino);
            if (a is not null && b is not null)
                return Logistica.KmEstrada(new Coordenada(a.Lat, a.Lon), new Coordenada(b.Lat, b.Lon));
            return null;
        }
    }

    public async Task<RotaRodoviariaResultado?> RotaRodoviariaAsync(
        Coordenada origem,
        Coordenada destino,
        string chaveOrigem,
        string chaveDestino,
        CancellationToken ct)
    {
        if (Math.Abs(origem.Lat - destino.Lat) < 0.0001 && Math.Abs(origem.Lon - destino.Lon) < 0.0001)
        {
            return new RotaRodoviariaResultado(
                0m,
                [[Math.Round(origem.Lat, 5), Math.Round(origem.Lon, 5)], [Math.Round(destino.Lat, 5), Math.Round(destino.Lon, 5)]],
                true);
        }

        var chave = ConstruirChaveRota(chaveOrigem, chaveDestino);
        var cache = await db.PesquisasCache.AsNoTracking().FirstOrDefaultAsync(p => p.Chave == chave, ct);
        if (cache is not null)
        {
            try
            {
                var cached = JsonSerializer.Deserialize<RotaRodoviariaResultado>(cache.Json, RotaJsonOpts);
                if (cached is { RotaComprovada: true, Coordenadas.Count: >= 2 })
                    return cached;
            }
            catch (JsonException)
            {
                // Ignora entrada corrompida e consulta novamente
            }
        }

        try
        {
            var url = string.Create(CultureInfo.InvariantCulture,
                $"https://router.project-osrm.org/route/v1/driving/{origem.Lon},{origem.Lat};{destino.Lon},{destino.Lat}?overview=full&geometries=geojson");

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(4));

            using var resp = await http.GetAsync(url, cts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                log.LogWarning("OSRM retornou HTTP {Status} para rota {Origem} → {Destino}", (int)resp.StatusCode, chaveOrigem, chaveDestino);
                return new RotaRodoviariaResultado(0m, [], false);
            }

            var json = await resp.Content.ReadAsStringAsync(cts.Token);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var code = root.TryGetProperty("code", out var codeProp) ? codeProp.GetString() : null;
            if (!string.Equals(code, "Ok", StringComparison.OrdinalIgnoreCase))
            {
                log.LogWarning("OSRM retornou code={Code} para rota {Origem} → {Destino}", code ?? "desconhecido", chaveOrigem, chaveDestino);
                return new RotaRodoviariaResultado(0m, [], false);
            }

            if (!root.TryGetProperty("routes", out var routes) || routes.GetArrayLength() == 0)
                return new RotaRodoviariaResultado(0m, [], false);

            var route = routes[0];
            var metros = route.GetProperty("distance").GetDouble();
            var km = Math.Round((decimal)metros / 1000m, 0);

            var coords = new List<double[]>();
            if (route.TryGetProperty("geometry", out var geom) && geom.TryGetProperty("coordinates", out var coordArray))
            {
                foreach (var par in coordArray.EnumerateArray())
                {
                    if (par.GetArrayLength() < 2) continue;
                    double lon = Math.Round(par[0].GetDouble(), 5);
                    double lat = Math.Round(par[1].GetDouble(), 5);
                    coords.Add([lat, lon]);
                }
            }

            if (coords.Count < 2)
                return new RotaRodoviariaResultado(km, coords, false);

            var compacta = DownsampleCoordenadas(coords, MaxPontosGeometria);
            var resultado = new RotaRodoviariaResultado(km, compacta, true);

            var existente = await db.PesquisasCache.FirstOrDefaultAsync(p => p.Chave == chave, ct);
            var serialized = JsonSerializer.Serialize(resultado, RotaJsonOpts);
            if (existente is null)
                db.PesquisasCache.Add(new PesquisaCache { Chave = chave, Json = serialized });
            else
            {
                existente.Json = serialized;
                existente.CriadoEm = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(ct);

            return resultado;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Falha OSRM geometria {Origem} → {Destino}; usando fallback reto", chaveOrigem, chaveDestino);
            return new RotaRodoviariaResultado(0m, [], false);
        }
    }

    public static string ConstruirChaveRota(string chaveOrigem, string chaveDestino)
    {
        var raw = $"rota|{Localidades.Normalizar(chaveOrigem)}|{Localidades.Normalizar(chaveDestino)}";
        return raw.Length <= 250 ? raw : raw[..250];
    }

    public static List<double[]> DownsampleCoordenadas(List<double[]> pontos, int maxPontos = MaxPontosGeometria)
    {
        if (pontos.Count <= maxPontos || maxPontos < 2)
            return pontos;

        var resultado = new List<double[]>(maxPontos);
        double step = (pontos.Count - 1) / (double)(maxPontos - 1);
        int ultimoIndice = -1;

        for (int i = 0; i < maxPontos - 1; i++)
        {
            int idx = (int)Math.Round(i * step);
            if (idx >= pontos.Count - 1) break;
            if (idx != ultimoIndice)
            {
                resultado.Add(pontos[idx]);
                ultimoIndice = idx;
            }
        }

        resultado.Add(pontos[^1]);
        return resultado;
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
