using ClosedXML.Excel;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;

namespace CalculoDespesas.Infrastructure.Exportacao;

/// <summary>
/// Relatório Executivo de Estimativa de Despesas de Viagem voltado ao cliente (sem expor MO/margem interna).
/// </summary>
public static class ExportadorViagemClienteExcel
{
    private const string Moeda = "\"R$\" #,##0.00";
    private static readonly XLColor Navy = XLColor.FromHtml("#002449");
    private static readonly XLColor FundoTotal = XLColor.FromHtml("#EEF5FB");

    public static byte[] Gerar(CalculoViagemV2Request req, CalculoViagemV2Response resp)
    {
        using var wb = new XLWorkbook();
        GerarResumo(wb.AddWorksheet("Resumo Executivo"), req, resp);
        GerarUnidades(wb.AddWorksheet("Detalhamento por Unidade"), resp);

        foreach (var ws in wb.Worksheets)
        {
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.FitToPages(1, 0);
            ws.Columns().AdjustToContents();
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void GerarResumo(IXLWorksheet ws, CalculoViagemV2Request req, CalculoViagemV2Response resp)
    {
        ws.Cell(1, 1).Value = "AFIXCODE · Estimativa de Despesas de Viagem";
        ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(15).Font.SetFontColor(Navy);
        ws.Cell(2, 1).Value = $"Cliente: {(string.IsNullOrWhiteSpace(req.ClienteNome) ? req.Titulo ?? "—" : req.ClienteNome)}   |   CNPJ: {req.ClienteCnpj ?? "—"}";
        ws.Cell(3, 1).Value = req.RegimeFiscal == RegimeDespesasViagem.Reembolso
            ? "Regime: Reembolso Direto via Nota de Débito (sem incidência de impostos ou margem)"
            : $"Regime: Despesas Inclusas na NF (Gross-up imposto {resp.Resumo.AliquotaImposto * 100m:N2}%)";

        int r = 5;
        ws.Cell(r, 1).Value = "Categoria de Despesa";
        ws.Cell(r, 2).Value = "Valor Estimado (R$)";
        ws.Range(r, 1, r, 2).Style.Fill.SetBackgroundColor(Navy).Font.SetFontColor(XLColor.White).Font.SetBold();
        r++;

        void Linha(string cat, decimal val, bool destaque = false)
        {
            ws.Cell(r, 1).Value = cat;
            ws.Cell(r, 2).Value = val;
            ws.Cell(r, 2).Style.NumberFormat.Format = Moeda;
            if (destaque)
                ws.Range(r, 1, r, 2).Style.Fill.SetBackgroundColor(FundoTotal).Font.SetBold();
            r++;
        }

        Linha("Hospedagem", resp.Resumo.Hospedagem);
        Linha("Alimentação", resp.Resumo.Alimentacao);
        Linha("Passagens Aéreas", resp.Resumo.Aereo);
        Linha("Veículos e Deslocamento Rodoviário", resp.Resumo.VeiculoEDeslocamento);
        Linha("Locomoção Local", resp.Resumo.Locomocao);
        Linha("Contingência / Outros (10%)", resp.Resumo.Outros);
        Linha("Subtotal Despesas", resp.Resumo.Subtotal, destaque: true);
        if (resp.Resumo.Impostos > 0)
            Linha($"Impostos ({resp.Resumo.AliquotaImposto * 100m:N2}%)", resp.Resumo.Impostos);
        Linha("TOTAL ESTIMADO DE VIAGEM", resp.Resumo.TotalGeral, destaque: true);
    }

    private static void GerarUnidades(IXLWorksheet ws, CalculoViagemV2Response resp)
    {
        string[] cols =
        [
            "Unidade", "Cidade/UF", "Aeroporto", "Dist. SP (km)", "Itens", "Técnicos",
            "Dias Úteis", "Dias Desp.", "Noites", "Modal", "Polo",
            "Hospedagem", "Alimentação", "Aéreo", "Veículo/Km", "Locomoção", "Outros", "Impostos", "Total (R$)"
        ];
        for (int c = 0; c < cols.Length; c++)
            ws.Cell(1, c + 1).Value = cols[c];
        ws.Range(1, 1, 1, cols.Length).Style.Fill.SetBackgroundColor(Navy).Font.SetFontColor(XLColor.White).Font.SetBold();

        int r = 2;
        foreach (var u in resp.Unidades)
        {
            ws.Cell(r, 1).Value = u.Nome;
            ws.Cell(r, 2).Value = $"{u.Cidade}/{u.Uf}";
            ws.Cell(r, 3).Value = u.AeroportoIata;
            ws.Cell(r, 4).Value = u.DistanciaBaseKm;
            ws.Cell(r, 5).Value = u.QtdeItens;
            ws.Cell(r, 6).Value = u.Tecnicos;
            ws.Cell(r, 7).Value = u.DiasUteis;
            ws.Cell(r, 8).Value = u.DiasDespesa;
            ws.Cell(r, 9).Value = u.NoitesHospedagem;
            ws.Cell(r, 10).Value = u.ModalEfetivo.ToString();
            ws.Cell(r, 11).Value = u.PapelPolo == "Satelite" ? $"Satélite ({u.PoloSedeNome})" : u.PapelPolo;
            ws.Cell(r, 12).Value = u.Hospedagem;
            ws.Cell(r, 13).Value = u.Alimentacao;
            ws.Cell(r, 14).Value = u.PassagemAerea;
            ws.Cell(r, 15).Value = u.LocacaoCarro + u.DeslocamentoTerrestre;
            ws.Cell(r, 16).Value = u.LocomocaoDiaria;
            ws.Cell(r, 17).Value = u.Outros;
            ws.Cell(r, 18).Value = u.Impostos;
            ws.Cell(r, 19).Value = u.Total;
            for (int c = 12; c <= 19; c++)
                ws.Cell(r, c).Style.NumberFormat.Format = Moeda;
            r++;
        }

        ws.Cell(r, 1).Value = "TOTAL";
        for (int c = 12; c <= 19; c++)
        {
            ws.Cell(r, c).FormulaA1 = $"SUM({ws.Cell(2, c).Address}:{ws.Cell(r - 1, c).Address})";
            ws.Cell(r, c).Style.NumberFormat.Format = Moeda;
        }
        ws.Range(r, 1, r, cols.Length).Style.Fill.SetBackgroundColor(FundoTotal).Font.SetBold();
    }
}
