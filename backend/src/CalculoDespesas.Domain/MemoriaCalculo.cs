using System.Globalization;

namespace CalculoDespesas.Domain;

/// <summary>Uma linha da memória de cálculo: o que foi calculado, a conta com os números e o resultado.</summary>
public record LinhaMemoria(string Item, string Calculo, string Resultado);

public static class MemoriaCalculo
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static string M(decimal v) => v.ToString("C2", Pt);
    private static string N(decimal v) => v.ToString("#,##0.##", Pt);
    private static string P(decimal v) => (v * 100).ToString("0.##", Pt) + "%";

    /// <summary>Passo a passo do cálculo de uma unidade, com os mesmos números usados em <see cref="CalculadoraDespesas"/>.</summary>
    public static List<LinhaMemoria> Gerar(int itens, int tecnicos, int prod, PrecosUnitarios p, ParametrosGerais g, ResultadoUnidade r)
    {
        var l = new List<LinhaMemoria>();
        if (r.QtdeLocais > 1)
        {
            l.Add(new("Locais na unidade", $"{r.QtdeLocais} locais; cada técnico começa em um — trocas = {r.QtdeLocais} − {tecnicos}", $"{r.TrocasLocais} troca(s)"));
            l.Add(new("Tempo de deslocamento", $"{r.TrocasLocais} troca(s) × {N(g.TempoTrocaLocalHoras)} h", $"{N(r.HorasDeslocamento)} h"));
            l.Add(new("Dias de trabalho", $"ARRED.CIMA(({N(itens)} itens ÷ {prod} itens/dia + {N(r.HorasDeslocamento)} h ÷ {N(g.JornadaHoras)} h) ÷ {tecnicos} técnico(s))", $"{r.DiasTrabalho} dia(s)"));
        }
        else
            l.Add(new("Dias de trabalho", $"ARRED.CIMA({N(itens)} itens ÷ {tecnicos} técnico(s) ÷ {prod} itens/dia)", $"{r.DiasTrabalho} dia(s)"));

        bool contaFds = g.FdsComoPlanilhaOriginal || p.TrabalhaFimDeSemana;
        l.Add(contaFds
            ? new("Finais de semana", $"ARRED.BAIXO({r.DiasTrabalho} ÷ 5) — cada 5 dias úteis = 1 fim de semana no destino", $"{r.FinaisDeSemana}")
            : new("Finais de semana", "Não considerados (equipe retorna/não pernoita)", "0"));
        l.Add(new("Dias p/ despesas", r.DiasViagem > 0
            ? $"{r.DiasTrabalho} + {r.FinaisDeSemana} × 2 + {r.DiasViagem} dia(s) de viagem"
            : $"{r.DiasTrabalho} + {r.FinaisDeSemana} × 2", $"{r.DiasDespesa} dia(s)"));
        l.Add(new("Quartos (duplos)", $"ARRED.CIMA({tecnicos} técnico(s) ÷ 2)", $"{r.Quartos}"));
        l.Add(new("Hospedagem", p.HospedagemDiariaDuplo == 0
            ? "Sem hospedagem (diária R$ 0,00 — equipe local)"
            : $"{M(p.HospedagemDiariaDuplo)} por quarto/noite × {r.NoitesHospedagem} noite(s) × {r.Quartos} quarto(s)", M(r.Hospedagem)));
        l.Add(new("Alimentação", $"{M(p.AlimentacaoDiariaTecnico)} por técnico/dia × {r.DiasDespesa} dias × {tecnicos} técnico(s)", M(r.Alimentacao)));
        l.Add(new("Carros", $"ARRED.CIMA({tecnicos} técnico(s) ÷ {g.PassageirosPorCarro} passageiros por carro)", $"{r.Carros}"));
        l.Add(new("Locação de carro", p.LocacaoCarroDiaria == 0
            ? $"Sem carro alugado ({MeiosTransporte.Nome(p.Transporte)})"
            : $"{M(p.LocacaoCarroDiaria)} por carro/dia × {r.DiasDespesa} dias × {r.Carros} carro(s)", M(r.LocacaoCarro)));
        l.Add(new("Locomoção (diária)", $"{M(p.LocomocaoDiaria)} por dia × {r.DiasDespesa} dias", M(r.LocomocaoDiaria)));
        l.Add(new("Locomoção (único)", "Valor fixo da classificação", M(r.LocomocaoUnico)));
        l.Add(new("Passagem aérea", r.UsaAereo
            ? $"{M(p.PassagemAereaPorTecnico)} ida+volta × {tecnicos} técnico(s)"
            : "Não usa avião", M(r.PassagemAerea)));
        l.Add(new("Deslocamento terrestre", p.Transporte switch
        {
            MeioTransporte.CarroAlugado => $"{N(p.DistanciaKm)} km × 2 (ida e volta) × {M(p.CustoKmCarro)}/km × {r.Carros} carro(s)",
            MeioTransporte.Onibus => $"{M(p.PassagemOnibusPorTecnico)} ida+volta × {tecnicos} técnico(s) ({N(p.DistanciaKm)} km)",
            _ => "Não se aplica",
        }, M(r.DeslocamentoTerrestre)));

        if (r.QtdeLocais > 1)
            l.Add(new("Deslocamento entre locais", p.LocacaoCarroDiaria > 0
                ? "Coberto pelo carro alugado"
                : $"{r.TrocasLocais} troca(s) × {M(g.CustoTrocaLocal)} (app/ônibus)", M(r.DeslocamentoLocais)));
        if (r.DeslocamentoPolo > 0)
            l.Add(new("Bate-volta do polo", "Ida e volta diária da hospedagem até os locais próximos (detalhe acima)", M(r.DeslocamentoPolo)));
        var baseOutros = r.Hospedagem + r.Alimentacao + r.LocacaoCarro + r.LocomocaoDiaria + r.LocomocaoUnico + r.PassagemAerea + r.DeslocamentoTerrestre + r.DeslocamentoLocais + r.DeslocamentoPolo;
        l.Add(new("Outros", $"{P(p.PercentualOutros)} × {M(baseOutros)} (soma dos itens acima)", M(r.Outros)));
        l.Add(new("Subtotal", $"{M(baseOutros)} + {M(r.Outros)}", M(r.Subtotal)));
        l.Add(new("Impostos", g.SomaImpostos
            ? $"{M(r.Subtotal)} ÷ (1 - {P(g.AliquotaImpostos)}) - {M(r.Subtotal)}"
            : "Não somados (parâmetro \"Soma impostos\" = Não)", M(r.Impostos)));
        l.Add(new("Total", $"{M(r.Subtotal)} + {M(r.Impostos)}", M(r.Total)));
        return l;
    }
}
