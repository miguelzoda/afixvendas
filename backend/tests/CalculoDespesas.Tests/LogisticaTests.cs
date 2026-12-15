using CalculoDespesas.Domain;

namespace CalculoDespesas.Tests;

public class LogisticaTests
{
    private static readonly Coordenada SaoPaulo = new(-23.55, -46.63);
    private static readonly Coordenada Curitiba = new(-25.43, -49.27);
    private static readonly Coordenada SaoJoseDosPinhais = new(-25.53, -49.21);   // ~15 km de Curitiba
    private static readonly Coordenada Colombo = new(-25.29, -49.22);             // ~20 km de Curitiba
    private static readonly Coordenada PontaGrossa = new(-25.09, -50.16);         // ~100 km de Curitiba
    private static readonly Coordenada Londrina = new(-23.31, -51.16);

    [Fact]
    public void Linha_reta_entre_capitais_tem_ordem_de_grandeza_certa()
    {
        var km = Logistica.LinhaReta(SaoPaulo, Curitiba);
        Assert.InRange(km, 330, 350);
        Assert.Equal(Math.Round((decimal)(km * Logistica.FatorEstrada), 0), Logistica.KmEstrada(SaoPaulo, Curitiba));
    }

    [Fact]
    public void Maior_local_vira_sede_e_leva_os_proximos_dentro_do_raio()
    {
        var polos = Logistica.Agrupar(
        [
            (0, SaoJoseDosPinhais, 300), (1, Curitiba, 7000), (2, Colombo, 150), (3, PontaGrossa, 700),
        ], raioKm: 40);

        var polo = Assert.Single(polos);
        Assert.Equal(1, polo.Sede);
        Assert.Equal([0, 2], polo.Satelites.Select(s => s.indice).Order());
        Assert.All(polo.Satelites, s => Assert.InRange(s.km, 1, 40));
    }

    [Fact]
    public void Sem_vizinhos_no_raio_nao_forma_polo()
    {
        Assert.Empty(Logistica.Agrupar([(0, Curitiba, 100), (1, PontaGrossa, 100), (2, Londrina, 100)], raioKm: 40));
        Assert.Empty(Logistica.Agrupar([(0, Curitiba, 100), (1, Colombo, 100)], raioKm: 0));
    }

    [Fact]
    public void Rota_visita_em_sequencia_logica_e_fecha_na_base()
    {
        // fora de ordem de propósito: o melhor é SP → Curitiba → Ponta Grossa → Londrina → SP (ou o inverso)
        var rota = Logistica.Ordenar(SaoPaulo, [(10, Londrina), (20, Curitiba), (30, PontaGrossa)]);

        Assert.Equal(3, rota.Ordem.Count);
        Assert.Equal(4, rota.Trechos.Count);           // 3 chegadas + volta
        Assert.Equal(30, rota.Ordem[1]);               // Ponta Grossa fica no meio
        decimal idaEVolta = new[] { Londrina, Curitiba, PontaGrossa }.Sum(c => 2 * Logistica.KmEstrada(SaoPaulo, c));
        Assert.True(rota.TotalKm < idaEVolta);
    }

    [Fact]
    public void Bate_volta_do_polo_entra_no_subtotal_com_outros()
    {
        var precos = new PrecosUnitarios { PercentualOutros = 0.1m };
        var g = new ParametrosGerais { FdsComoPlanilhaOriginal = false };
        var r = CalculadoraDespesas.Calcular(1000, 2, 200, precos, g, deslocamentoPolo: 100);

        Assert.Equal(100m, r.DeslocamentoPolo);
        Assert.Equal(110m, r.Subtotal);
        Assert.Equal(1000, r.Itens);
        Assert.Equal(2, r.Tecnicos);
    }
}
