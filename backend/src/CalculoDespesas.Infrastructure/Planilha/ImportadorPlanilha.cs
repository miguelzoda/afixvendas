using ClosedXML.Excel;
using CalculoDespesas.Domain;

namespace CalculoDespesas.Infrastructure.Planilha;

public record ResultadoLeituraPlanilha(
    string Aba,
    List<ParametroRegional> Regionais,
    int? Produtividade,
    int? PassageirosPorCarro,
    bool? SomaImpostos,
    decimal? Aliquota,
    List<string> Avisos);

/// <summary>
/// Lê a aba "Config. Est. despesas" da tabela de vendas. As colunas são localizadas
/// pelo título (linha 1), então a planilha pode ganhar/reordenar colunas sem quebrar.
/// </summary>
public static class ImportadorPlanilha
{
    public static ResultadoLeituraPlanilha Ler(Stream arquivo)
    {
        using var wb = new XLWorkbook(arquivo);
        var ws = wb.Worksheets.FirstOrDefault(w =>
                     Norm(w.Name).StartsWith("config") && Norm(w.Name).Contains("desp"))
                 ?? throw new InvalidOperationException(
                     "Aba \"Config. Est. despesas\" não encontrada. Abas disponíveis: " +
                     string.Join(", ", wb.Worksheets.Select(w => w.Name.Trim())));

        var avisos = new List<string>();
        var cab = new Dictionary<string, int>();
        foreach (var cell in ws.Row(1).CellsUsed())
            cab[Norm(cell.GetString())] = cell.Address.ColumnNumber;

        int Col(Func<string, bool> pred, string nome, bool obrigatoria = true)
        {
            var hit = cab.FirstOrDefault(kv => pred(kv.Key));
            if (hit.Key is null)
            {
                if (obrigatoria) throw new InvalidOperationException($"Coluna \"{nome}\" não encontrada na aba {ws.Name.Trim()}.");
                avisos.Add($"Coluna \"{nome}\" não encontrada — valor 0 assumido.");
                return -1;
            }
            return hit.Value;
        }

        int cCod = Col(k => k.StartsWith("cod") && k.Contains("classific"), "Cód. Classificação Despesas");
        int cTipo = Col(k => k == "aux", "Aux", false);
        int cReg = Col(k => k.StartsWith("regiao"), "Região", false);
        int cEst = Col(k => k == "estado", "Estado", false);
        int cUf = Col(k => k == "uf", "UF", false);
        int cHosp = Col(k => k.Contains("hospedagem"), "Cst. Hospedagem");
        int cAlim = Col(k => k.Contains("alimentacao"), "Cst. Alimentação");
        int cCarro = Col(k => k.Contains("locacao"), "Cst. Locação Carro");
        int cLocDia = Col(k => k.Contains("locomocao") && k.Contains("diaria"), "Cst. Locomoção (diária)");
        int cLocUni = Col(k => k.Contains("locomocao") && k.Contains("unico"), "Cst. Locomoção (único)");
        int cUsaAereo = Col(k => k.Contains("usa aereo"), "Usa Aéreo");
        int cPass = Col(k => k.Contains("passagem") && !k.Contains("anteced"), "Cst. Passagem Aérea");
        int cPassAnt = Col(k => k.Contains("passagem") && k.Contains("anteced"), "Cst. Passagem Aérea (antecedência)", false);
        int cOutros = Col(k => k.Contains("outros"), "% Outros");
        int cFds = Col(k => k.Contains("fds"), "ST_FDS", false);

        var regionais = new List<ParametroRegional>();
        int? prod = null, pass = null; bool? somaImp = null; decimal? aliq = null;

        foreach (var row in ws.RowsUsed().Where(r => r.RowNumber() > 1))
        {
            var cod = row.Cell(cCod).GetString().Trim();
            var codN = Norm(cod);

            // Parâmetros gerais no rodapé (rótulo na coluna A, valor na primeira célula numérica/texto seguinte)
            if (codN.StartsWith("produtividade")) { prod = (int?)ValorRodape(row); continue; }
            if (codN.Contains("passageiros")) { pass = (int?)ValorRodape(row); continue; }
            if (codN.StartsWith("soma impostos")) { somaImp = TextoRodape(row)?.ToUpperInvariant() == "S"; continue; }
            if (codN.StartsWith("aliquota")) { aliq = ValorRodape(row); continue; }

            if (!System.Text.RegularExpressions.Regex.IsMatch(cod, @"^[A-Za-z]{2}\s*-\s*\S")) continue;

            var partes = cod.Split('-', 2, StringSplitOptions.TrimEntries);
            regionais.Add(new ParametroRegional
            {
                Codigo = $"{partes[0].ToUpperInvariant()} - {partes[1]}",
                Tipo = cTipo > 0 ? row.Cell(cTipo).GetString().Trim() : partes[1],
                Regiao = cReg > 0 ? row.Cell(cReg).GetString().Trim() : "",
                Estado = cEst > 0 ? row.Cell(cEst).GetString().Trim() : "",
                Uf = cUf > 0 ? row.Cell(cUf).GetString().Trim().ToUpperInvariant() : partes[0].ToUpperInvariant(),
                HospedagemDiariaDuplo = Num(row, cHosp),
                AlimentacaoDiariaTecnico = Num(row, cAlim),
                LocacaoCarroDiaria = Num(row, cCarro),
                LocomocaoDiaria = Num(row, cLocDia),
                LocomocaoUnico = Num(row, cLocUni),
                UsaAereo = row.Cell(cUsaAereo).GetString().Trim().ToUpperInvariant() == "S",
                PassagemAerea = Num(row, cPass),
                PassagemAereaAntecedencia = Num(row, cPassAnt),
                PercentualOutros = Num(row, cOutros),
                TrabalhaFimDeSemana = cFds <= 0 || row.Cell(cFds).GetString().Trim().ToUpperInvariant() != "N",
            });
        }

        if (regionais.Count == 0)
            throw new InvalidOperationException("Nenhuma linha de classificação (ex.: \"SP - Capital\") encontrada.");
        if (prod is null) avisos.Add("Produtividade padrão não encontrada no rodapé — mantido o valor atual.");

        return new ResultadoLeituraPlanilha(ws.Name.Trim(), regionais, prod, pass, somaImp, aliq, avisos);
    }

    private static decimal Num(IXLRow row, int col)
    {
        if (col <= 0) return 0;
        var c = row.Cell(col);
        if (c.IsEmpty()) return 0;
        if (c.TryGetValue(out double d)) return Math.Round((decimal)d, 4);
        return decimal.TryParse(c.GetString().Replace("R$", "").Trim(),
            System.Globalization.NumberStyles.Any, new System.Globalization.CultureInfo("pt-BR"), out var v) ? v : 0;
    }

    private static decimal? ValorRodape(IXLRow row)
    {
        foreach (var c in row.CellsUsed().Skip(1))
            if (c.DataType == XLDataType.Number) return (decimal)c.GetDouble();
        return null;
    }

    private static string? TextoRodape(IXLRow row) =>
        row.CellsUsed().Skip(1).Select(c => c.GetString().Trim()).FirstOrDefault(s => s.Length > 0);

    private static string Norm(string s) => Localidades.Normalizar(s).Replace(".", "").Trim();
}
