using CalculoDespesas.Domain.Geo;

namespace CalculoDespesas.Domain.Compras;

public static class CalculadoraCompras
{
    public static readonly IReadOnlyList<(CategoriaCompra Categoria, string Rotulo)> OrdemCaixinhas =
    [
        (CategoriaCompra.Aereo, "Aéreo"),
        (CategoriaCompra.Hospedagem, "Hospedagem"),
        (CategoriaCompra.VeiculoCombustivel, "Veículo / Combustível"),
        (CategoriaCompra.Alimentacao, "Alimentação"),
        (CategoriaCompra.PlacasInsumos, "Placas / Insumos"),
        (CategoriaCompra.Outros, "Outros"),
    ];

    public static string Rotulo(CategoriaCompra c) => c switch
    {
        CategoriaCompra.Aereo => "Aéreo",
        CategoriaCompra.Hospedagem => "Hospedagem",
        CategoriaCompra.VeiculoCombustivel => "Veículo / Combustível",
        CategoriaCompra.Alimentacao => "Alimentação",
        CategoriaCompra.PlacasInsumos => "Placas / Insumos",
        _ => "Outros",
    };

    public static decimal BudgetDaCategoria(ProjetoCompra p, CategoriaCompra c) => c switch
    {
        CategoriaCompra.Aereo => p.BudgetAereo,
        CategoriaCompra.Hospedagem => p.BudgetHospedagem,
        CategoriaCompra.VeiculoCombustivel => p.BudgetVeiculoCombustivel,
        CategoriaCompra.Alimentacao => p.BudgetAlimentacao,
        CategoriaCompra.PlacasInsumos => p.BudgetPlacasInsumos,
        _ => p.BudgetOutros,
    };

    public static List<CaixinhaBudgetDto> CalcularCaixinhas(
        ProjetoCompra projeto,
        IReadOnlyList<LancamentoCompra> lancamentos)
    {
        var lista = new List<CaixinhaBudgetDto>(OrdemCaixinhas.Count);

        foreach (var (cat, rotulo) in OrdemCaixinhas)
        {
            decimal orcado = Math.Round(BudgetDaCategoria(projeto, cat), 2, MidpointRounding.AwayFromZero);
            var itensCat = lancamentos.Where(l => l.Categoria == cat).ToList();

            decimal realCompras = Math.Round(
                itensCat.Where(l => l.Origem == OrigemLancamentoCompra.Compras).Sum(l => l.Valor),
                2,
                MidpointRounding.AwayFromZero);

            decimal realApp = Math.Round(
                itensCat.Where(l => l.Origem == OrigemLancamentoCompra.AppTecnicos).Sum(l => l.Valor),
                2,
                MidpointRounding.AwayFromZero);

            decimal realTotal = realCompras + realApp;
            decimal saldo = Math.Round(orcado - realTotal, 2, MidpointRounding.AwayFromZero);

            decimal pct = orcado > 0m
                ? Math.Round((realTotal / orcado) * 100m, 1, MidpointRounding.AwayFromZero)
                : (realTotal > 0m ? 100m : 0m);

            string semaforo = (orcado > 0m && realTotal > orcado) || (orcado == 0m && realTotal > 0m)
                ? "Vermelho"
                : pct >= 80m
                    ? "Amarelo"
                    : "Verde";

            lista.Add(new CaixinhaBudgetDto(
                cat,
                rotulo,
                orcado,
                realCompras,
                realApp,
                realTotal,
                saldo,
                pct,
                semaforo));
        }

        return lista;
    }

    public static (bool Estoura, decimal OrcadoCategoria, decimal RealizadoApos, decimal SaldoApos) VerificarEstouro(
        ProjetoCompra projeto,
        IReadOnlyList<LancamentoCompra> existentes,
        CategoriaCompra categoria,
        decimal novoValor)
    {
        decimal orcado = Math.Round(BudgetDaCategoria(projeto, categoria), 2, MidpointRounding.AwayFromZero);
        decimal atual = Math.Round(existentes.Where(l => l.Categoria == categoria).Sum(l => l.Valor), 2, MidpointRounding.AwayFromZero);
        decimal apos = Math.Round(atual + novoValor, 2, MidpointRounding.AwayFromZero);
        decimal saldoApos = Math.Round(orcado - apos, 2, MidpointRounding.AwayFromZero);
        bool estoura = apos > orcado;
        return (estoura, orcado, apos, saldoApos);
    }
}

public static class MapeadorCategoriaDespesaApp
{
    public static CategoriaCompra Classificar(int? codigoDespesa, string? tipoDescricao)
    {
        if (codigoDespesa == 6)
            return CategoriaCompra.VeiculoCombustivel;

        var norm = Localidades.Normalizar(tipoDescricao ?? "");
        if (string.IsNullOrWhiteSpace(norm))
            return CategoriaCompra.Outros;

        if (norm.Contains("aereo") || norm.Contains("voo") || norm.Contains("passagem") || norm.Contains("aviao"))
            return CategoriaCompra.Aereo;

        if (norm.Contains("hotel") || norm.Contains("hospedagem") || norm.Contains("diaria") || norm.Contains("pousada"))
            return CategoriaCompra.Hospedagem;

        if (norm.Contains("combustivel") || norm.Contains("pedagio") || norm.Contains("estacionamento") ||
            norm.Contains("carro") || norm.Contains("locacao") || norm.Contains("uber") ||
            norm.Contains("taxi") || norm.Contains("km") || norm.Contains("veiculo"))
            return CategoriaCompra.VeiculoCombustivel;

        if (norm.Contains("refeicao") || norm.Contains("alimentacao") || norm.Contains("almoco") ||
            norm.Contains("jantar") || norm.Contains("cafe") || norm.Contains("lanche") || norm.Contains("restaurante"))
            return CategoriaCompra.Alimentacao;

        if (norm.Contains("placa") || norm.Contains("etiqueta") || norm.Contains("insumo") || norm.Contains("material"))
            return CategoriaCompra.PlacasInsumos;

        return CategoriaCompra.Outros;
    }
}
