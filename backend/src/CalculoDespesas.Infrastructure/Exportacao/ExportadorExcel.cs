using ClosedXML.Excel;
using CalculoDespesas.Domain;

namespace CalculoDespesas.Infrastructure.Exportacao;

/// <summary>Gera o .xlsx de uma estimativa: Resumo, uma aba por cenário (colunas da planilha) e Fontes.</summary>
public static class ExportadorExcel
{
    private const string FormatoMoeda = "\"R$\" #,##0.00";
    private static readonly XLColor CorCabecalho = XLColor.FromHtml("#1F4E79");
    private static readonly XLColor CorTotal = XLColor.FromHtml("#DDEBF7");

    public static byte[] Gerar(EstimativaResponse e)
    {
        using var wb = new XLWorkbook();
        Resumo(wb.AddWorksheet("Resumo"), e);
        if ((e.Otimizado ?? e.Padrao)?.Venda is not null) PrecoVenda(wb.AddWorksheet("Preço de venda"), e);
        if (e.Padrao is not null) Cenario(wb.AddWorksheet("Padrão (planilha)"), e.Padrao);
        if (e.Otimizado is not null) Cenario(wb.AddWorksheet("Otimizado (pesquisa)"), e.Otimizado);
        if (e.Distribuicao is not null) Equipe(wb.AddWorksheet("Equipe"), e.Distribuicao);
        if (e.Logistica is { } lg && (lg.Polos.Count > 0 || lg.Rota is not null)) Logistica(wb.AddWorksheet("Logística"), lg);
        if (e.Otimizado is not null) Cotacoes(wb.AddWorksheet("Cotações"), e.Otimizado);
        Memoria(wb.AddWorksheet("Memória de cálculo"), e);
        Fontes(wb.AddWorksheet("Fontes"), e);

        foreach (var ws in wb.Worksheets)
        {
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
            ws.PageSetup.FitToPages(1, 0);
            ws.PageSetup.Margins.Left = ws.PageSetup.Margins.Right = 0.4;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public static string NomeArquivo(EstimativaResponse e, string extensao)
    {
        var titulo = string.IsNullOrWhiteSpace(e.Cabecalho.Titulo) ? "estimativa-despesas" : e.Cabecalho.Titulo!;
        var limpo = string.Concat(titulo.Split(Path.GetInvalidFileNameChars())).Trim();
        return $"{limpo} - {e.CalculadoEm.ToLocalTime():yyyy-MM-dd}.{extensao}";
    }

    private static void Resumo(IXLWorksheet ws, EstimativaResponse e)
    {
        int l = 1;
        ws.Cell(l, 1).Value = string.IsNullOrWhiteSpace(e.Cabecalho.Titulo) ? "Estimativa de despesas" : e.Cabecalho.Titulo;
        ws.Cell(l, 1).Style.Font.SetBold().Font.SetFontSize(16);
        l += 1;
        ws.Cell(l++, 1).Value = $"{NomeModo(e.Modo)} · calculado em {e.CalculadoEm.ToLocalTime():dd/MM/yyyy HH:mm}";
        l++;

        void Par(string rotulo, XLCellValue valor, string? formato = null)
        {
            ws.Cell(l, 1).Value = rotulo;
            ws.Cell(l, 1).Style.Font.SetBold();
            ws.Cell(l, 2).Value = valor;
            if (formato is not null) ws.Cell(l, 2).Style.NumberFormat.Format = formato;
            l++;
        }

        Titulo(ws, l++, "Cabeçalho");
        Par("Produtividade padrão (itens/dia/técnico)", e.Cabecalho.ProdutividadePadrao ?? 0);
        Par("Vr. refeição padrão", e.Cabecalho.ValorRefeicaoPadrao is { } r ? r : "—", e.Cabecalho.ValorRefeicaoPadrao is null ? null : FormatoMoeda);
        Par("Execução", e.Cabecalho.Execucao switch { ModoExecucao.Paralela => "Em paralelo", ModoExecucao.Mista => "Mista (técnicos remanejados ao terminar)", _ => "Sequencial" });
        Par("Início", e.Prazo.DataInicio?.ToString("dd/MM/yyyy") ?? "—");
        Par("Prazo do cliente (dias úteis)", e.Prazo.PrazoDiasUteis is { } p ? p : "não informado");
        Par("Dias úteis necessários", e.Prazo.DiasNecessarios);
        Par("Término previsto", e.Prazo.DataTerminoPrevista?.ToString("dd/MM/yyyy") ?? "—");
        foreach (var a in e.Prazo.Alertas)
        {
            ws.Cell(l, 1).Value = a.Tipo == TipoAlertaPrazo.Atraso ? "⚠ Atraso" : "⚠ Equipe";
            ws.Cell(l, 2).Value = a.Mensagem;
            ws.Range(l, 1, l, 2).Style.Font.SetFontColor(a.Tipo == TipoAlertaPrazo.Atraso ? XLColor.DarkRed : XLColor.FromHtml("#7F6000"));
            l++;
        }
        foreach (var a in e.Avisos)
        {
            ws.Cell(l, 1).Value = "Aviso";
            ws.Cell(l++, 2).Value = a;
        }
        l++;

        Titulo(ws, l++, "Totais");
        if (e.Padrao is not null) Par("Total — cálculo padrão", e.Padrao.Totais.Total, FormatoMoeda);
        if (e.Otimizado is not null) Par("Total — cálculo otimizado", e.Otimizado.Totais.Total, FormatoMoeda);
        foreach (var cen in new[] { e.Padrao, e.Otimizado })
            if (cen?.Venda is { } v)
            {
                Par($"Mão de obra (custo) — {NomeModo(cen.Modo).ToLowerInvariant()}", v.CustoMaoDeObra, FormatoMoeda);
                Par($"PREÇO DE VENDA — {NomeModo(cen.Modo).ToLowerInvariant()}", v.PrecoVenda, FormatoMoeda);
                ws.Range(l - 1, 1, l - 1, 2).Style.Font.SetBold().Font.SetFontColor(XLColor.FromHtml("#375623"));
            }

        if (e.Comparativo is { } c)
        {
            Par("Diferença (otimizado − padrão)", c.Total.Diferenca, FormatoMoeda);
            l++;
            Tabela(ws, ref l, "Comparativo por categoria", "Categoria", c.PorCategoria);
            l++;
            Tabela(ws, ref l, "Comparativo por unidade", "Unidade", c.PorUnidade);
        }

        ws.Column(1).Width = 42;
        ws.Column(2).Width = 22;
        ws.Columns(3, 6).Width = 18;
        ws.Column(2).Style.Alignment.SetWrapText();
    }

    private static void Tabela(IXLWorksheet ws, ref int l, string titulo, string primeira, List<ItemComparativo> itens)
    {
        Titulo(ws, l++, titulo);
        string[] cab = [primeira, "Padrão", "Otimizado", "Diferença", "%"];
        for (int i = 0; i < cab.Length; i++) ws.Cell(l, i + 1).Value = cab[i];
        EstiloCabecalho(ws.Range(l, 1, l, cab.Length));
        l++;
        foreach (var it in itens)
        {
            ws.Cell(l, 1).Value = it.Item;
            ws.Cell(l, 2).Value = it.Padrao;
            ws.Cell(l, 3).Value = it.Otimizado;
            ws.Cell(l, 4).Value = it.Diferenca;
            if (it.Percentual is { } pct) ws.Cell(l, 5).Value = pct / 100;
            ws.Range(l, 2, l, 4).Style.NumberFormat.Format = FormatoMoeda;
            ws.Cell(l, 5).Style.NumberFormat.Format = "0.0%";
            ws.Range(l, 4, l, 5).Style.Font.SetFontColor(it.Diferenca > 0 ? XLColor.DarkRed : it.Diferenca < 0 ? XLColor.DarkGreen : XLColor.Black);
            l++;
        }
    }

    private static readonly string[] ColunasCenario =
    [
        "Unidade", "Cidade/UF", "Classificação", "Transporte", "Distância (km ida)", "Qtde locais", "Qtde itens", "Qtde técnicos", "Produtividade",
        "Trocas de local", "Horas deslocamento", "Dias trabalho", "Nr FDS", "Dias p/ despesas", "Quartos", "Cst. Hospedagem", "Cst. Alimentação",
        "Qtde carros", "Cst. Locação", "Cst. Locomoção (diária)", "Cst. Locomoção (único)", "Usa aéreo",
        "Cst. Passagem aérea", "Cst. Deslocamento terrestre", "Cst. Deslocamento entre locais / polo", "Cst. Outros", "Sub-total", "Impostos", "Total despesas",
    ];

    private static readonly string[] ColunasVenda =
        ["Técnico-dias", "Custo mão de obra", "PV mão de obra", "Despesas c/ impostos", "PV total", "PV por local", "PV por item"];

    private static void Cenario(IXLWorksheet ws, CenarioResultado c)
    {
        bool venda = c.Venda is not null;
        var colunas = venda ? [.. ColunasCenario, .. ColunasVenda] : ColunasCenario;
        for (int i = 0; i < colunas.Length; i++) ws.Cell(1, i + 1).Value = colunas[i];
        EstiloCabecalho(ws.Range(1, 1, 1, colunas.Length));
        if (venda) ws.Range(1, ColunasCenario.Length + 1, 1, colunas.Length).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#375623"));
        ws.Row(1).Height = 32;
        ws.Row(1).Style.Alignment.SetWrapText();

        int l = 2;
        foreach (var u in c.Unidades)
        {
            var r = u.Resultado;
            List<XLCellValue> v =
            [
                u.Entrada.Descricao + (u.Polo is null ? "" : u.AtendidaPeloPolo ? $" — bate-volta ({u.Polo})" : $" — sede ({u.Polo})"), (string.IsNullOrWhiteSpace(u.Entrada.Cidade) ? u.Entrada.Uf : $"{u.Entrada.Cidade}/{u.Entrada.Uf}"), u.CodigoRegional, MeiosTransporte.Nome(r.Transporte),
                r.DistanciaKm > 0 ? r.DistanciaKm : "", r.QtdeLocais, u.Entrada.QtdeItens,
                r.Tecnicos > 0 || u.AtendidaPeloPolo ? r.Tecnicos : u.Entrada.QtdeTecnicos, u.ProdutividadeUsada, r.TrocasLocais, r.HorasDeslocamento, r.DiasTrabalho, r.FinaisDeSemana, r.DiasDespesa, r.Quartos,
                r.Hospedagem, r.Alimentacao, r.Carros, r.LocacaoCarro, r.LocomocaoDiaria, r.LocomocaoUnico,
                r.UsaAereo ? "S" : "N", r.PassagemAerea, r.DeslocamentoTerrestre, r.DeslocamentoLocais + r.DeslocamentoPolo, r.Outros, r.Subtotal, r.Impostos, r.Total,
            ];
            if (u.Venda is { } vd)
                v.AddRange([vd.TecnicoDias, vd.CustoMaoDeObra, vd.PvMaoDeObra, vd.DespesasRepassadas, vd.PrecoVenda, vd.PorLocal, vd.PorItem]);
            for (int i = 0; i < v.Count; i++) ws.Cell(l, i + 1).Value = v[i];
            l++;
        }

        int ultima = l - 1;
        ws.Cell(l, 1).Value = $"Total ({c.Unidades.Count} unidade{(c.Unidades.Count > 1 ? "s" : "")})";
        var somar = new List<int> { 6, 7, 8, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 23, 24, 25, 26, 27, 28, 29 };
        if (venda) somar.AddRange([30, 31, 32, 33, 34]);
        foreach (var col in somar)
            ws.Cell(l, col).FormulaA1 = $"SUM({ws.Cell(2, col).Address}:{ws.Cell(ultima, col).Address})";
        if (venda)
        {
            ws.Cell(l, 35).FormulaA1 = $"{ws.Cell(l, 34).Address}/{ws.Cell(l, 6).Address}";
            ws.Cell(l, 36).FormulaA1 = $"{ws.Cell(l, 34).Address}/{ws.Cell(l, 7).Address}";
        }
        ws.Range(l, 1, l, colunas.Length).Style.Font.SetBold().Fill.SetBackgroundColor(CorTotal);

        var moeda = new List<int> { 16, 17, 19, 20, 21, 23, 24, 25, 26, 27, 28, 29 };
        if (venda) moeda.AddRange([31, 32, 33, 34, 35]);
        foreach (var col in moeda)
            ws.Range(2, col, l, col).Style.NumberFormat.Format = FormatoMoeda;
        if (venda) ws.Range(2, 36, l, 36).Style.NumberFormat.Format = "\"R$\" #,##0.0000";
        ws.Range(2, 5, l, 7).Style.NumberFormat.Format = "#,##0";
        ws.Column(29).Style.Font.SetBold();
        if (venda) ws.Column(34).Style.Font.SetBold();

        ws.Range(1, 1, l, colunas.Length).Style.Border.SetInsideBorder(XLBorderStyleValues.Hair)
            .Border.SetOutsideBorder(XLBorderStyleValues.Thin);
        ws.Columns().AdjustToContents(8, 40);
        ws.SheetView.FreezeRows(1);
        ws.SheetView.FreezeColumns(1);
    }

    /// <summary>Aba "Preço de venda": mão de obra, markup e despesas repassadas, como na planilha do Glauco.</summary>
    private static void PrecoVenda(IXLWorksheet ws, EstimativaResponse e)
    {
        int l = 1;
        ws.Cell(l, 1).Value = "Mão de obra e preço de venda";
        ws.Cell(l++, 1).Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(CorCabecalho);
        l++;
        foreach (var c in new[] { e.Padrao, e.Otimizado })
        {
            if (c?.Venda is not { } v) continue;
            Titulo(ws, l++, NomeModo(c.Modo));
            void Linha(string rotulo, XLCellValue valor, string formato, string? conta = null)
            {
                ws.Cell(l, 1).Value = rotulo;
                ws.Cell(l, 2).Value = valor;
                ws.Cell(l, 2).Style.NumberFormat.Format = formato;
                if (conta is not null) { ws.Cell(l, 3).Value = conta; ws.Cell(l, 3).Style.Font.SetFontColor(XLColor.Gray); }
                l++;
            }
            Linha("Custo do técnico por dia", v.CustoMoDia, FormatoMoeda, "salário × encargos ÷ dias úteis no mês");
            Linha("Impostos (venda)", v.ImpostosPct, "0.0%");
            Linha("ADM + COM", v.AdmComPct, "0.0%");
            Linha("Lucro", v.LucroPct, "0.0%");
            Linha("Markup", v.Markup, "0.0000", "1 ÷ (1 − impostos − ADM/COM − lucro)");
            l++;
            Linha("Técnico-dias", v.TecnicoDias, "#,##0", "dias de trabalho × técnicos, somados por unidade");
            Linha("Custo da mão de obra", v.CustoMaoDeObra, FormatoMoeda, "técnico-dias × custo/dia");
            Linha("   Impostos sobre a MO", v.ImpostosMaoDeObra, FormatoMoeda);
            Linha("   ADM + COM sobre a MO", v.AdmComMaoDeObra, FormatoMoeda);
            Linha("   Lucro sobre a MO", v.LucroMaoDeObra, FormatoMoeda);
            Linha("PV da mão de obra", v.PvMaoDeObra, FormatoMoeda, "custo × markup");
            l++;
            Linha("Despesas de viagem", v.Despesas, FormatoMoeda, "subtotal do cálculo de despesas");
            Linha("   Impostos sobre as despesas", v.ImpostosDespesas, FormatoMoeda);
            Linha("Despesas repassadas c/ impostos", v.DespesasRepassadas, FormatoMoeda, "despesas ÷ (1 − impostos)");
            l++;
            Linha("PREÇO DE VENDA (PV)", v.PrecoVenda, FormatoMoeda, "PV mão de obra + despesas repassadas");
            ws.Range(l - 1, 1, l - 1, 2).Style.Font.SetBold().Font.SetFontSize(13).Fill.SetBackgroundColor(CorTotal);
            Linha("Locais (agências)", v.Locais, "#,##0");
            Linha("PV por local", v.PorLocal, FormatoMoeda);
            Linha("Itens", v.Itens, "#,##0");
            Linha("PV por item", v.PorItem, "\"R$\" #,##0.0000");
            l++;
        }
        ws.Column(1).Width = 36;
        ws.Column(2).Width = 20;
        ws.Column(3).Width = 48;
    }

    private static void Memoria(IXLWorksheet ws, EstimativaResponse e)
    {
        ws.Cell(1, 1).Value = "Memória de cálculo";
        ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(CorCabecalho);
        ws.Cell(2, 1).Value = "ARRED.CIMA = arredonda para cima · ARRED.BAIXO = arredonda para baixo · valores unitários vêm da planilha de parâmetros, " +
                              "do cabeçalho ou da pesquisa online (ver aba Fontes).";
        ws.Cell(2, 1).Style.Font.SetItalic().Font.SetFontColor(XLColor.Gray);
        int l = 4;
        foreach (var c in new[] { e.Padrao, e.Otimizado }.Where(x => x is not null))
        foreach (var u in c!.Unidades)
        {
            ws.Cell(l, 1).Value = $"{NomeModo(c.Modo)} — {u.Entrada.Descricao} ({(string.IsNullOrWhiteSpace(u.Entrada.Cidade) ? "" : u.Entrada.Cidade + "/")}{u.Entrada.Uf}, {u.CodigoRegional})";
            ws.Range(l, 1, l, 3).Merge().Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(CorCabecalho);
            l++;
            ws.Cell(l, 1).Value = "Transporte";
            ws.Cell(l, 2).Value = u.TransporteDescricao;
            ws.Cell(l, 1).Style.Font.SetBold();
            l++;
            foreach (var m in u.Memoria)
            {
                ws.Cell(l, 1).Value = m.Item;
                ws.Cell(l, 2).Value = m.Calculo;
                ws.Cell(l, 3).Value = m.Resultado;
                ws.Cell(l, 1).Style.Font.SetBold();
                ws.Cell(l, 3).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
                if (m.Item == "Total") ws.Range(l, 1, l, 3).Style.Font.SetBold().Fill.SetBackgroundColor(CorTotal);
                l++;
            }
            l++;
        }
        ws.Column(1).Width = 26;
        ws.Column(2).Width = 95;
        ws.Column(3).Width = 18;
        ws.Column(2).Style.Alignment.SetWrapText();
    }

    /// <summary>Distribuição dos técnicos por local e comparação dos modos de execução.</summary>
    private static void Equipe(IXLWorksheet ws, DistribuicaoTecnicos d)
    {
        int l = 1;
        ws.Cell(l, 1).Value = $"Equipe — execução {d.Execucao.ToString().ToLowerInvariant()}: {d.TecnicosUsados} técnico(s), {d.DiasPrevistos} dias úteis" +
                              (d.PrazoDiasUteis is { } p ? $" (prazo {p})" : "");
        ws.Cell(l++, 1).Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(CorCabecalho);
        foreach (var t in d.Recomendacoes.Concat(d.Alternativa is { } a ? new[] { a } : Array.Empty<string>()))
            ws.Cell(l++, 1).Value = "• " + t;
        l++;
        if (d.Comparacao.Count > 0)
        {
            string[] cc = ["Modo de execução", "Dias úteis", "Cumpre o prazo", "Como funciona"];
            for (int i = 0; i < cc.Length; i++) ws.Cell(l, i + 1).Value = cc[i];
            EstiloCabecalho(ws.Range(l, 1, l, cc.Length));
            l++;
            foreach (var c in d.Comparacao)
            {
                ws.Cell(l, 1).Value = c.Nome + (c.Execucao == d.Execucao ? " (usado)" : "");
                ws.Cell(l, 2).Value = c.Dias is { } x ? x : "—";
                ws.Cell(l, 3).Value = c.Cumpre ? "Sim" : "Não";
                ws.Cell(l, 4).Value = c.Observacao;
                l++;
            }
            l++;
        }
        bool mista = d.Execucao == ModoExecucao.Mista;
        var cab = new List<string> { "#", "Local", "Itens (c/ deslocamento)", "Técnico-dias", "Técnicos (média)", "Dias no local" };
        if (mista) cab.AddRange(["Do dia", "Ao dia", "Equipe máx."]);
        for (int i = 0; i < cab.Count; i++) ws.Cell(l, i + 1).Value = cab[i];
        EstiloCabecalho(ws.Range(l, 1, l, cab.Count));
        int ini = ++l;
        foreach (var x in d.Linhas)
        {
            List<XLCellValue> v = [x.Indice + 1, x.Descricao, x.Itens, x.TecnicoDias, x.TecnicosSugeridos, x.DiasPrevistos];
            if (mista) v.AddRange([x.DiaInicio is { } di ? di : "", x.DiaFim is { } df ? df : "", x.EquipeMaxima is { } em ? em : ""]);
            for (int i = 0; i < v.Count; i++) ws.Cell(l, i + 1).Value = v[i];
            l++;
        }
        ws.Range(ini, 3, l, 4).Style.NumberFormat.Format = "#,##0.#";
        if (d.Movimentos.Count > 0)
        {
            l++;
            ws.Cell(l++, 1).Value = "Remanejamentos";
            foreach (var m in d.Movimentos) ws.Cell(l++, 1).Value = m;
        }
        ws.Column(1).Width = 8;
        ws.Column(2).Width = 48;
        ws.Columns(3, 9).Width = 14;
        ws.Column(4).Width = 50;
        ws.SheetView.FreezeRows(0);
    }

    /// <summary>Polos (locais feitos a partir da mesma hospedagem) e rota de visita.</summary>
    private static void Logistica(IXLWorksheet ws, LogisticaResultado lg)
    {
        int l = 1;
        ws.Cell(l, 1).Value = $"Logística — polos a até {lg.RaioKm} km e rota de visita";
        ws.Cell(l++, 1).Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(CorCabecalho);
        foreach (var o in lg.Observacoes) ws.Cell(l++, 1).Value = "• " + o;
        if (lg.PesquisasReaproveitadas > 0) ws.Cell(l++, 1).Value = $"• {lg.PesquisasReaproveitadas} pesquisa(s) de preço evitada(s) (cidade vizinha ou satélite de polo).";
        l++;
        if (lg.Polos.Count > 0)
        {
            Titulo(ws, l++, $"Polos ({lg.Polos.Count}) — a sede hospeda a equipe; os demais locais são feitos em bate-volta");
            string[] cc = ["Polo", "Papel", "Local", "Cidade/UF", "Itens", "Km até a sede", "Técnicos do polo", "Dias de trabalho do polo"];
            for (int i = 0; i < cc.Length; i++) ws.Cell(l, i + 1).Value = cc[i];
            EstiloCabecalho(ws.Range(l, 1, l, cc.Length));
            l++;
            foreach (var p in lg.Polos)
            {
                foreach (var (m, sede) in new[] { (p.Sede, true) }.Concat(p.Satelites.Select(x => (x, false))))
                {
                    List<XLCellValue> v = [p.Nome, sede ? "Sede" : "Bate-volta", m.Descricao, $"{m.Cidade}/{m.Uf}", m.Itens, sede ? "" : m.Km,
                        sede ? p.Tecnicos : "", sede ? p.DiasTrabalho : ""];
                    for (int i = 0; i < v.Count; i++) ws.Cell(l, i + 1).Value = v[i];
                    if (sede) ws.Range(l, 1, l, cc.Length).Style.Font.SetBold();
                    l++;
                }
            }
            l++;
        }
        if (lg.Rota is { } r)
        {
            Titulo(ws, l++, $"Rota saindo de {r.Origem}: {r.TotalKm:N0} km (ida e volta a cada local seria {r.KmSemRota:N0} km)" +
                            (r.AplicadaNoCusto ? " — usada no custo" : " — sugestão de ordem"));
            string[] cc = ["Ordem", "Local", "Cidade/UF", "Km do trecho (chegada)"];
            for (int i = 0; i < cc.Length; i++) ws.Cell(l, i + 1).Value = cc[i];
            EstiloCabecalho(ws.Range(l, 1, l, cc.Length));
            l++;
            foreach (var p in r.Paradas)
            {
                List<XLCellValue> v = [p.Ordem, p.Descricao, $"{p.Cidade}/{p.Uf}", p.KmTrecho];
                for (int i = 0; i < v.Count; i++) ws.Cell(l, i + 1).Value = v[i];
                l++;
            }
            ws.Cell(l, 1).Value = "Volta"; ws.Cell(l, 2).Value = $"Retorno a {r.Origem}"; ws.Cell(l, 4).Value = r.KmVolta;
            ws.Cell(++l, 2).Value = "Total"; ws.Cell(l, 4).Value = r.TotalKm;
            ws.Range(l, 1, l, 4).Style.Font.SetBold();
        }
        ws.Column(1).Width = 26;
        ws.Column(2).Width = 14;
        ws.Column(3).Width = 50;
        ws.Columns(4, 8).Width = 16;
    }

    /// <summary>Cotações dos portais, uma linha por região/item/portal (a média de cada item é a usada no cálculo).</summary>
    private static void Cotacoes(IXLWorksheet ws, CenarioResultado c)
    {
        var linhas = c.Unidades
            .SelectMany(u => u.Fontes.Where(f => !f.Origem.StartsWith("Planilha") && f.Origem != "Valor padrão informado").Select(f => (u.CodigoRegional, f)))
            .GroupBy(x => (x.CodigoRegional, x.f.Item, x.f.Origem, x.f.Url, x.f.Valor))
            .Select(g => (g.Key, Unidades: g.Count()))
            .OrderBy(x => x.Key.CodigoRegional).ThenBy(x => x.Key.Item).ToList();
        string[] cab = ["Região", "Item", "Portal / detalhe", "Valor", "Unidades", "Link"];
        for (int i = 0; i < cab.Length; i++) ws.Cell(1, i + 1).Value = cab[i];
        EstiloCabecalho(ws.Range(1, 1, 1, cab.Length));
        int l = 2;
        foreach (var (k, n) in linhas)
        {
            ws.Cell(l, 1).Value = k.CodigoRegional;
            ws.Cell(l, 2).Value = k.Item;
            ws.Cell(l, 3).Value = k.Origem;
            if (k.Valor is { } v) ws.Cell(l, 4).Value = v;
            ws.Cell(l, 5).Value = n;
            if (!string.IsNullOrWhiteSpace(k.Url) && Uri.TryCreate(k.Url, UriKind.Absolute, out var uri))
            {
                ws.Cell(l, 6).Value = k.Url;
                ws.Cell(l, 6).SetHyperlink(new XLHyperlink(uri));
            }
            l++;
        }
        ws.Range(2, 4, l, 4).Style.NumberFormat.Format = FormatoMoeda;
        ws.Column(1).Width = 16; ws.Column(2).Width = 18; ws.Column(3).Width = 70; ws.Column(4).Width = 14; ws.Column(5).Width = 10; ws.Column(6).Width = 60;
        ws.SheetView.FreezeRows(1);
    }

    private static void Fontes(IXLWorksheet ws, EstimativaResponse e)
    {
        string[] cab = ["Cenário", "Unidade", "Item", "Fonte", "Link"];
        for (int i = 0; i < cab.Length; i++) ws.Cell(1, i + 1).Value = cab[i];
        EstiloCabecalho(ws.Range(1, 1, 1, cab.Length));
        int l = 2;
        foreach (var c in new[] { e.Padrao, e.Otimizado }.Where(x => x is not null))
        foreach (var u in c!.Unidades)
        {
            foreach (var f in u.Fontes)
            {
                ws.Cell(l, 1).Value = NomeModo(c.Modo);
                ws.Cell(l, 2).Value = u.Entrada.Descricao;
                ws.Cell(l, 3).Value = f.Item;
                ws.Cell(l, 4).Value = f.Origem;
                if (!string.IsNullOrWhiteSpace(f.Url) && Uri.TryCreate(f.Url, UriKind.Absolute, out var uri))
                {
                    ws.Cell(l, 5).Value = f.Url;
                    ws.Cell(l, 5).SetHyperlink(new XLHyperlink(uri));
                }
                l++;
            }
            foreach (var o in u.Observacoes)
            {
                ws.Cell(l, 1).Value = NomeModo(c.Modo);
                ws.Cell(l, 2).Value = u.Entrada.Descricao;
                ws.Cell(l, 3).Value = "Observação";
                ws.Cell(l, 4).Value = o;
                l++;
            }
        }
        ws.Columns().AdjustToContents(10, 70);
    }

    private static void Titulo(IXLWorksheet ws, int l, string texto)
    {
        ws.Cell(l, 1).Value = texto;
        ws.Cell(l, 1).Style.Font.SetBold().Font.SetFontSize(12).Font.SetFontColor(CorCabecalho);
    }

    private static void EstiloCabecalho(IXLRange r) =>
        r.Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(CorCabecalho)
            .Alignment.SetVertical(XLAlignmentVerticalValues.Center);

    private static string NomeModo(ModoCalculo m) => m switch
    {
        ModoCalculo.Padrao => "Cálculo padrão",
        ModoCalculo.Otimizado => "Cálculo otimizado",
        _ => "Comparativo",
    };
}
