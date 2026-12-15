using ClosedXML.Excel;
using CalculoDespesas.Domain.Inventario;

namespace CalculoDespesas.Infrastructure.Exportacao;

/// <summary>Relatório do inventário de estoque: Resumo (cliente, premissas, equipe, preço), Cronograma e Memória de cálculo.</summary>
public static class ExportadorInventarioExcel
{
    private const string Moeda = "\"R$\" #,##0.00";
    private static readonly XLColor Azul = XLColor.FromHtml("#1F4E79");
    private static readonly XLColor Claro = XLColor.FromHtml("#DDEBF7");

    public static byte[] Gerar(InventarioEstoqueResponse r)
    {
        using var wb = new XLWorkbook();
        Resumo(wb.AddWorksheet("Resumo"), r);
        Cronograma(wb.AddWorksheet("Cronograma"), r);
        Memoria(wb.AddWorksheet("Memória de cálculo"), r);
        foreach (var ws in wb.Worksheets)
        {
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.FitToPages(1, 0);
        }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public static string NomeArquivo(InventarioEstoqueResponse r, string ext)
    {
        var e = r.Entrada;
        var nome = e.Titulo is { Length: > 0 } t ? t : e.Cliente.Nome is { Length: > 0 } c ? $"Inventário {c}" : "Inventário de estoque";
        return $"{string.Concat(nome.Split(Path.GetInvalidFileNameChars())).Trim()} - {r.CalculadoEm.ToLocalTime():yyyy-MM-dd}.{ext}";
    }

    private static void Resumo(IXLWorksheet ws, InventarioEstoqueResponse r)
    {
        var e = r.Entrada;
        var p = e.Premissas;
        int l = 1;
        ws.Cell(l, 1).Value = e.Titulo is { Length: > 0 } t ? t : "Inventário de estoque — dimensionamento e proposta";
        ws.Cell(l++, 1).Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(Azul);
        ws.Cell(l++, 1).Value = $"Calculado em {r.CalculadoEm.ToLocalTime():dd/MM/yyyy HH:mm}";
        if (r.PendenteAnaliseGlauco)
        {
            ws.Cell(l, 1).Value = "ATENÇÃO: local de risco — valor pendente de análise do Glauco. Não enviar ao cliente antes da aprovação.";
            ws.Range(l, 1, l, 4).Merge().Style.Font.SetBold().Font.SetFontColor(XLColor.DarkRed).Fill.SetBackgroundColor(XLColor.FromHtml("#FDE7E4"));
            l++;
        }
        l++;

        void Sec(string titulo) { ws.Cell(l, 1).Value = titulo; ws.Range(l, 1, l, 4).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(Azul); l++; }
        void Par(string k, XLCellValue v, string? fmt = null)
        {
            ws.Cell(l, 1).Value = k; ws.Cell(l, 1).Style.Font.SetBold();
            ws.Cell(l, 2).Value = v; if (fmt is not null) ws.Cell(l, 2).Style.NumberFormat.Format = fmt;
            l++;
        }

        Sec("Cliente");
        Par("Cliente", e.Cliente.Nome ?? "");
        Par("CNPJ", e.Cliente.Cnpj ?? "");
        Par("Contato", e.Cliente.ContatoNome ?? "");
        Par("E-mail", e.Cliente.ContatoEmail ?? "");
        Par("Telefone", e.Cliente.ContatoTelefone ?? "");
        l++;

        Sec("Estoque e locais");
        Par("Tipo de inventário", e.Tipo.ToString());
        Par("SKUs", e.Skus, "#,##0");
        Par("Itens (soma)", e.Itens, "#,##0");
        Par("Itens por SKU", r.PecasPorSku, "0.00");
        Par("Locais × galpões por local", $"{e.Locais} × {e.GalpoesPorLocal}");
        Par("Tipo de item", $"Pequeno {e.PctPequeno}% · Grande {e.PctGrande}% · Pesagem {e.PctPesagem}%");
        Par("Tipo de local", CalculadoraInventario.NomeLocal(e.TipoLocal));
        l++;

        Sec("Dimensionamento");
        Par("Produtividade informada (SKUs/h/técnico)", e.ProdutividadeSku, "0.##");
        Par("Produtividade efetiva (mix)", r.ProdutividadeEfetiva, "0.##");
        Par("Contagens", p.Contagens);
        Par("Horas-homem produtivas", r.HorasHomemProdutivas, "#,##0.00");
        Par("Dias de inventário", r.Dias);
        Par("Turno (h pagas / h efetivas)", $"{p.HorasPagas} / {p.HorasEfetivas}");
        Par("Ocupação da equipe", r.OcupacaoEquipe, "0.0%");
        Par("Horas-homem pagas", r.HorasHomemPagas, "#,##0.00");
        l++;

        Sec("Equipe e custo");
        string[] cab = ["Função", "Quantidade", "Custo unitário", "Custo total"];
        for (int i = 0; i < cab.Length; i++) ws.Cell(l, i + 1).Value = cab[i];
        ws.Range(l, 1, l, 4).Style.Font.SetBold().Fill.SetBackgroundColor(Claro);
        l++;
        foreach (var f in r.Equipe)
        {
            ws.Cell(l, 1).Value = f.Funcao;
            ws.Cell(l, 2).Value = f.Quantidade;
            ws.Cell(l, 3).Value = f.CustoUnitario;
            ws.Cell(l, 3).Style.NumberFormat.Format = Moeda + $"\"{f.BaseUnitario}\"";
            ws.Cell(l, 4).Value = f.CustoTotal;
            ws.Cell(l, 4).Style.NumberFormat.Format = Moeda;
            l++;
        }
        ws.Cell(l, 1).Value = "Total de pessoas";
        ws.Cell(l, 2).Value = r.TotalPessoas;
        ws.Range(l, 1, l, 4).Style.Font.SetBold();
        l += 2;

        Sec("Valor ao cliente");
        Par("Custo de mão de obra", r.CustoMaoDeObra, Moeda);
        Par($"Acréscimo do local ({r.PctAcrescimoLocal:P0})", r.AcrescimoLocal, Moeda);
        Par($"Contingência ({p.Contingencia:P0})", r.ContingenciaValor, Moeda);
        Par("Custo total", r.CustoTotal, Moeda);
        Par($"Impostos ({p.Impostos:P0} do preço)", r.ImpostosValor, Moeda);
        Par($"Margem ({p.Margem:P0} do preço)", r.MargemValor, Moeda);
        Par("VALOR A REPASSAR AO CLIENTE", r.PrecoCliente, Moeda);
        ws.Range(l - 1, 1, l - 1, 2).Style.Font.SetBold().Font.SetFontSize(12).Fill.SetBackgroundColor(Claro);
        Par("Valor por SKU", r.PrecoPorSku, "\"R$\" #,##0.0000");
        if (r.PrecoPorItem > 0) Par("Valor por item", r.PrecoPorItem, "\"R$\" #,##0.0000");
        Par("Valor por dia", r.PrecoPorDia, Moeda);

        if (r.Avisos.Count > 0)
        {
            l++;
            Sec("Avisos");
            foreach (var a in r.Avisos) { ws.Cell(l, 1).Value = a; ws.Range(l, 1, l, 4).Merge(); l++; }
        }

        ws.Column(1).Width = 44;
        ws.Column(2).Width = 34;
        ws.Columns(3, 4).Width = 20;
    }

    private static void Cronograma(IXLWorksheet ws, InventarioEstoqueResponse r)
    {
        string[] cab = ["Dia", "Atividades", "HH produtivas", "Capacidade (HH)", "Ocupação"];
        for (int i = 0; i < cab.Length; i++) ws.Cell(1, i + 1).Value = cab[i];
        ws.Range(1, 1, 1, cab.Length).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(Azul);
        int l = 2;
        foreach (var d in r.Cronograma)
        {
            ws.Cell(l, 1).Value = d.Dia;
            ws.Cell(l, 2).Value = d.Etapas.Count > 0 ? string.Join("\n", d.Etapas) : "Folga / conferência final";
            ws.Cell(l, 3).Value = d.HorasHomem;
            ws.Cell(l, 4).Value = d.Capacidade;
            ws.Cell(l, 5).Value = d.Capacidade == 0 ? 0 : d.HorasHomem / d.Capacidade;
            ws.Cell(l, 5).Style.NumberFormat.Format = "0%";
            ws.Range(l, 3, l, 4).Style.NumberFormat.Format = "#,##0.00";
            l++;
        }
        ws.Column(1).Width = 6;
        ws.Column(2).Width = 60;
        ws.Column(2).Style.Alignment.SetWrapText();
        ws.Columns(3, 5).Width = 16;

        l += 1;
        ws.Cell(l, 1).Value = "Etapas de contagem";
        ws.Cell(l++, 1).Style.Font.SetBold().Font.SetFontColor(Azul);
        string[] cab2 = ["", "Etapa", "SKUs", "Produtividade (SKUs/h)", "HH"];
        for (int i = 0; i < cab2.Length; i++) ws.Cell(l, i + 1).Value = cab2[i];
        ws.Range(l, 2, l, 5).Style.Font.SetBold().Fill.SetBackgroundColor(Claro);
        l++;
        foreach (var e in r.Etapas)
        {
            ws.Cell(l, 2).Value = e.Nome;
            ws.Cell(l, 3).Value = e.Skus;
            ws.Cell(l, 4).Value = e.Produtividade;
            ws.Cell(l, 5).Value = e.HorasHomem;
            l++;
        }
    }

    private static void Memoria(IXLWorksheet ws, InventarioEstoqueResponse r)
    {
        ws.Cell(1, 1).Value = "Memória de cálculo";
        ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(Azul);
        string[] cab = ["Item", "Cálculo", "Resultado"];
        for (int i = 0; i < cab.Length; i++) ws.Cell(3, i + 1).Value = cab[i];
        ws.Range(3, 1, 3, 3).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(Azul);
        int l = 4;
        foreach (var m in r.Memoria)
        {
            ws.Cell(l, 1).Value = m.Item;
            ws.Cell(l, 2).Value = m.Calculo;
            ws.Cell(l, 3).Value = m.Resultado;
            ws.Cell(l, 1).Style.Font.SetBold();
            ws.Cell(l, 3).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
            if (m.Item is "Valor ao cliente" or "Custo total") ws.Range(l, 1, l, 3).Style.Fill.SetBackgroundColor(Claro).Font.SetBold();
            l++;
        }
        ws.Column(1).Width = 30;
        ws.Column(2).Width = 100;
        ws.Column(3).Width = 20;
        ws.Column(2).Style.Alignment.SetWrapText();
    }
}
