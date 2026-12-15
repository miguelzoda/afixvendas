namespace CalculoDespesas.Domain;

public readonly record struct Coordenada(double Lat, double Lon);

/// <summary>Um polo: locais próximos atendidos a partir da hospedagem do maior (sede), em bate-volta diário.</summary>
/// <param name="Sede">Índice da unidade onde a equipe se hospeda.</param>
/// <param name="Satelites">Índices das unidades atendidas a partir da sede e a distância (km estimados por estrada) até ela.</param>
public record Polo(int Sede, List<(int indice, decimal km)> Satelites);

/// <summary>Ordem de visita saindo da base e voltando a ela; <see cref="Trechos"/>[i] é a chegada à parada i, o último é a volta.</summary>
public record Rota(List<int> Ordem, List<decimal> Trechos)
{
    public decimal TotalKm => Trechos.Sum();
}

/// <summary>Agrupamento por proximidade e ordenação da rota (distâncias em linha reta × fator de estrada).</summary>
public static class Logistica
{
    /// <summary>Estrada ≈ 1,25 × linha reta (média de malha rodoviária); evita uma consulta de rota por par de cidades.</summary>
    public const double FatorEstrada = 1.25;

    public static decimal KmEstrada(Coordenada a, Coordenada b) => Math.Round((decimal)(LinhaReta(a, b) * FatorEstrada), 0);

    public static double LinhaReta(Coordenada a, Coordenada b)
    {
        const double R = 6371;
        double Rad(double g) => g * Math.PI / 180;
        double dLat = Rad(b.Lat - a.Lat), dLon = Rad(b.Lon - a.Lon);
        double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(Rad(a.Lat)) * Math.Cos(Rad(b.Lat)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * R * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    /// <summary>
    /// Forma polos: a maior unidade ainda livre vira sede e leva as livres a até <paramref name="raioKm"/> dela.
    /// Só retorna polos com satélites; quem fica sozinho segue normal.
    /// </summary>
    public static List<Polo> Agrupar(IReadOnlyList<(int indice, Coordenada c, int itens)> locais, decimal raioKm)
    {
        var polos = new List<Polo>();
        if (raioKm <= 0) return polos;
        var livres = locais.OrderByDescending(l => l.itens).ThenBy(l => l.indice).ToList();
        while (livres.Count > 0)
        {
            var sede = livres[0];
            livres.RemoveAt(0);
            var sat = livres.Select(l => (l, km: KmEstrada(sede.c, l.c))).Where(x => x.km <= raioKm).ToList();
            if (sat.Count == 0) continue;
            foreach (var s in sat) livres.Remove(s.l);
            polos.Add(new Polo(sede.indice, sat.OrderBy(s => s.km).Select(s => (s.l.indice, s.km)).ToList()));
        }
        return polos;
    }

    /// <summary>Rota fechada base → paradas → base: vizinho mais próximo + melhoria 2-opt.</summary>
    public static Rota Ordenar(Coordenada origem, IReadOnlyList<(int id, Coordenada c)> paradas)
    {
        if (paradas.Count == 0) return new Rota([], []);
        var pts = paradas.ToList();
        var ordem = new List<int>();
        var livres = Enumerable.Range(0, pts.Count).ToList();
        var atual = origem;
        while (livres.Count > 0)
        {
            int prox = livres.MinBy(i => LinhaReta(atual, pts[i].c));
            ordem.Add(prox); livres.Remove(prox); atual = pts[prox].c;
        }

        Coordenada P(int pos) => pos < 0 || pos >= ordem.Count ? origem : pts[ordem[pos]].c;
        bool melhorou = true;
        for (int volta = 0; melhorou && volta < 50; volta++)
        {
            melhorou = false;
            for (int i = 0; i < ordem.Count - 1; i++)
                for (int k = i + 1; k < ordem.Count; k++)
                {
                    double antes = LinhaReta(P(i - 1), P(i)) + LinhaReta(P(k), P(k + 1));
                    double depois = LinhaReta(P(i - 1), P(k)) + LinhaReta(P(i), P(k + 1));
                    if (depois < antes - 1e-6) { ordem.Reverse(i, k - i + 1); melhorou = true; }
                }
        }

        var trechos = new List<decimal>();
        for (int i = 0; i <= ordem.Count; i++) trechos.Add(KmEstrada(P(i - 1), P(i)));
        return new Rota(ordem.Select(i => pts[i].id).ToList(), trechos);
    }
}
