using ClosedXML.Excel;
using CalculoDespesas.Infrastructure.Planilha;

namespace CalculoDespesas.Tests;

public class ImportadorPlanilhaTests
{
    [Fact]
    public void Le_aba_de_configuracao_pelo_titulo_das_colunas()
    {
        using var wb = new XLWorkbook();
        wb.AddWorksheet("Estimativa de despesas");
        var ws = wb.AddWorksheet("Config. Est. despesas ");
        string[] cab = ["Cód. Classificação Despesas", "Aux", "Região", "Estado", "UF", "Cst. Hospedagem (diária duplo)",
            "Cst. Alimentação (diária/téc)", "Cst. Locação Carro (Diária)", "Cst. Locomoção (diária)", "Cst. Locomoção (único)",
            "Usa Aéreo", "Cst. Passagem Aérea", "% Outros", "ST_FDS", "", "Cst. Passagem Aérea (c/ antecedência de +15 dias)"];
        for (int i = 0; i < cab.Length; i++) ws.Cell(1, i + 1).Value = cab[i];
        object[] linha = ["BA - Capital", "Capital", "Nordeste", "Bahia", "BA", 310, 110, 200, 35, 0, "S", 2570.43, 0.1, "S", "", 1852.58];
        for (int i = 0; i < linha.Length; i++) ws.Cell(2, i + 1).Value = XLCellValue.FromObject(linha[i]);
        ws.Cell(63, 1).Value = "Produtividade físico (diária/tec)"; ws.Cell(63, 3).Value = 210;
        ws.Cell(64, 1).Value = "Qtde de passageiros por carro"; ws.Cell(64, 3).Value = 4;
        ws.Cell(65, 1).Value = "Soma Impostos"; ws.Cell(65, 3).Value = "S";
        ws.Cell(66, 1).Value = "Aliquota impostos"; ws.Cell(66, 3).Value = 0.2;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var r = ImportadorPlanilha.Ler(ms);
        var ba = Assert.Single(r.Regionais);
        Assert.Equal("BA - Capital", ba.Codigo);
        Assert.Equal(310m, ba.HospedagemDiariaDuplo);
        Assert.Equal(200m, ba.LocacaoCarroDiaria);
        Assert.Equal(35m, ba.LocomocaoDiaria);
        Assert.True(ba.UsaAereo);
        Assert.Equal(2570.43m, ba.PassagemAerea);
        Assert.Equal(1852.58m, ba.PassagemAereaAntecedencia);
        Assert.True(ba.TrabalhaFimDeSemana);
        Assert.Equal(210, r.Produtividade);
        Assert.Equal(4, r.PassageirosPorCarro);
        Assert.True(r.SomaImpostos);
        Assert.Equal(0.2m, r.Aliquota);
    }
}
