using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Localidade;

namespace CalculoDespesas.Infrastructure.Viagem;

public class ViagemRotaEnricher(DistanciaService distancias)
{
    private const int PontosArcoAereo = 28;

    public async Task<CalculoViagemV2Response> EnriquecerAsync(
        CalculoViagemV2Response resp,
        ParametrosViagemV2 pv,
        CancellationToken ct)
    {
        var rotas = new List<RotaMapaDto>();
        var baseCoord = new Coordenada(resp.Mapa.BaseLat, resp.Mapa.BaseLon);
        var baseChave = DistanciaService.ChaveCidade(pv.BaseCidade, pv.BaseUf);
        bool osrmIndisponivel = false;

        int total = Math.Min(resp.Unidades.Count, resp.Mapa.Pontos.Count);
        for (int i = 0; i < total; i++)
        {
            var u = resp.Unidades[i];
            var p = resp.Mapa.Pontos[i];

            if (string.Equals(u.PapelPolo, "Satelite", StringComparison.OrdinalIgnoreCase))
                continue;

            var unitCoord = new Coordenada(p.Lat, p.Lon);
            var unitChave = DistanciaService.ChaveCidade(u.Cidade, u.Uf);

            if (u.ModalEfetivo is ModalViagemV2.AviaoCarro or ModalViagemV2.AviaoSemCarro)
            {
                bool transferAero = u.KmAeroporto > 10m && p.AeroportoLat.HasValue && p.AeroportoLon.HasValue;
                var airDest = transferAero
                    ? new Coordenada(p.AeroportoLat!.Value, p.AeroportoLon!.Value)
                    : unitCoord;
                var airDestNome = transferAero && !string.IsNullOrWhiteSpace(u.AeroportoIata)
                    ? $"{u.AeroportoIata} ({u.AeroportoNome})"
                    : u.Nome;

                var airKm = Math.Round((decimal)Logistica.LinhaReta(baseCoord, airDest), 0);
                var arcPoints = GerarArcoAereo(baseCoord, airDest, PontosArcoAereo);

                rotas.Add(new RotaMapaDto(
                    resp.Mapa.BaseNome,
                    airDestNome,
                    u.ModalEfetivo.ToString(),
                    "Aereo",
                    true,
                    airKm,
                    u.AeroportoIata,
                    arcPoints));

                if (transferAero)
                {
                    var aeroChave = $"aero|{u.AeroportoIata}";
                    var (tipo, comprovada, kmTrecho, pontosTrecho) = await ResolverTrechoRodoviarioAsync(
                        airDest,
                        unitCoord,
                        aeroChave,
                        unitChave,
                        u.KmAeroporto,
                        osrmIndisponivel,
                        ct);

                    if (!comprovada) osrmIndisponivel = true;

                    rotas.Add(new RotaMapaDto(
                        airDestNome,
                        u.Nome,
                        "TransferAeroporto",
                        tipo,
                        comprovada,
                        kmTrecho,
                        u.AeroportoIata,
                        pontosTrecho));
                }
            }
            else
            {
                var (tipo, comprovada, kmTrecho, pontosTrecho) = await ResolverTrechoRodoviarioAsync(
                    baseCoord,
                    unitCoord,
                    baseChave,
                    unitChave,
                    u.DistanciaBaseKm,
                    osrmIndisponivel,
                    ct);

                if (!comprovada) osrmIndisponivel = true;

                rotas.Add(new RotaMapaDto(
                    resp.Mapa.BaseNome,
                    u.Nome,
                    u.ModalEfetivo.ToString(),
                    tipo,
                    comprovada,
                    kmTrecho,
                    null,
                    pontosTrecho));
            }
        }

        foreach (var con in resp.Mapa.ConexoesPolo)
        {
            var sedePonto = resp.Mapa.Pontos.FirstOrDefault(p =>
                string.Equals(p.PapelPolo, "Sede", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.Lat - con.SedeLat) < 0.0001 &&
                Math.Abs(p.Lon - con.SedeLon) < 0.0001);
            var satPonto = resp.Mapa.Pontos.FirstOrDefault(p =>
                string.Equals(p.PapelPolo, "Satelite", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(p.Lat - con.SatLat) < 0.0001 &&
                Math.Abs(p.Lon - con.SatLon) < 0.0001);

            var sedeNome = sedePonto?.Nome ?? "Polo Sede";
            var satNome = satPonto?.Nome ?? "Satélite";
            var sedeChave = sedePonto is not null
                ? DistanciaService.ChaveCidade(sedePonto.Cidade, sedePonto.Uf)
                : $"{con.SedeLat:F4},{con.SedeLon:F4}";
            var satChave = satPonto is not null
                ? DistanciaService.ChaveCidade(satPonto.Cidade, satPonto.Uf)
                : $"{con.SatLat:F4},{con.SatLon:F4}";

            var (tipo, comprovada, kmTrecho, pontosTrecho) = await ResolverTrechoRodoviarioAsync(
                new Coordenada(con.SedeLat, con.SedeLon),
                new Coordenada(con.SatLat, con.SatLon),
                sedeChave,
                satChave,
                con.Km,
                osrmIndisponivel,
                ct);

            if (!comprovada) osrmIndisponivel = true;

            rotas.Add(new RotaMapaDto(
                sedeNome,
                satNome,
                "PoloTransfer",
                tipo,
                comprovada,
                kmTrecho,
                null,
                pontosTrecho));
        }

        return resp with { Mapa = resp.Mapa with { Rotas = rotas } };
    }

    private async Task<(string tipoTrajeto, bool comprovada, decimal km, List<double[]> pontos)> ResolverTrechoRodoviarioAsync(
        Coordenada origem,
        Coordenada destino,
        string chaveOrigem,
        string chaveDestino,
        decimal kmFallback,
        bool osrmIndisponivel,
        CancellationToken ct)
    {
        if (!osrmIndisponivel)
        {
            var rota = await distancias.RotaRodoviariaAsync(origem, destino, chaveOrigem, chaveDestino, ct);
            if (rota is { RotaComprovada: true, Coordenadas.Count: >= 2 })
            {
                return ("Terrestre", true, rota.Km > 0m ? rota.Km : kmFallback, rota.Coordenadas);
            }
        }

        return (
            "FallbackReto",
            false,
            kmFallback,
            [[Math.Round(origem.Lat, 5), Math.Round(origem.Lon, 5)], [Math.Round(destino.Lat, 5), Math.Round(destino.Lon, 5)]]);
    }

    public static List<double[]> GerarArcoAereo(Coordenada origem, Coordenada destino, int totalPontos = PontosArcoAereo)
    {
        if (totalPontos < 2) totalPontos = 2;

        double dLat = destino.Lat - origem.Lat;
        double dLon = destino.Lon - origem.Lon;
        double distDeg = Math.Sqrt(dLat * dLat + dLon * dLon);

        if (distDeg < 1e-6)
            return [[Math.Round(origem.Lat, 5), Math.Round(origem.Lon, 5)], [Math.Round(destino.Lat, 5), Math.Round(destino.Lon, 5)]];

        double perpLat = -dLon / distDeg;
        double perpLon = dLat / distDeg;
        if (perpLat < 0 || (Math.Abs(perpLat) < 0.1 && perpLon < 0))
        {
            perpLat = -perpLat;
            perpLon = -perpLon;
        }

        double offset = Math.Clamp(distDeg * 0.14, 0.35, 3.0);
        double midLat = (origem.Lat + destino.Lat) / 2.0 + perpLat * offset;
        double midLon = (origem.Lon + destino.Lon) / 2.0 + perpLon * offset;

        var pontos = new List<double[]>(totalPontos);
        int passos = totalPontos - 1;
        for (int i = 0; i < totalPontos; i++)
        {
            if (i == 0)
            {
                pontos.Add([Math.Round(origem.Lat, 5), Math.Round(origem.Lon, 5)]);
                continue;
            }
            if (i == passos)
            {
                pontos.Add([Math.Round(destino.Lat, 5), Math.Round(destino.Lon, 5)]);
                continue;
            }

            double t = i / (double)passos;
            double umMenosT = 1.0 - t;
            double lat = umMenosT * umMenosT * origem.Lat + 2.0 * umMenosT * t * midLat + t * t * destino.Lat;
            double lon = umMenosT * umMenosT * origem.Lon + 2.0 * umMenosT * t * midLon + t * t * destino.Lon;
            pontos.Add([Math.Round(lat, 5), Math.Round(lon, 5)]);
        }

        return pontos;
    }
}
