using ClosedXML.Excel;
using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Exportacao;
using CalculoDespesas.Infrastructure.Servicos;

namespace CalculoDespesas.Tests;

public class ExportadorExcelTests
{
    private static CenarioResultado Cenario(ModoCalculo modo, decimal total) => new()
    {
        Modo = modo,
        Unidades =
        [
            new UnidadeResultado
            {
                Indice = 0, CodigoRegional = "PR - Capital", ProdutividadeUsada = 190,
                Entrada = new UnidadeEntrada { Descricao = "EBANX CURITIBA", Uf = "PR", Cidade = "Curitiba", QtdeItens = 3500, QtdeTecnicos = 4 },
                Resultado = new ResultadoUnidade { DiasTrabalho = 5, Subtotal = total, Total = total },
                Fontes = [new FontePreco("Hospedagem", "Trivago", "https://www.trivago.com.br")],
            },
        ],
        Totais = new ResultadoUnidade { Total = total },
    };

    [Fact]
    public void Gera_abas_com_valores_e_paisagem()
    {
        var p = Cenario(ModoCalculo.Padrao, 14236.60m);
        var o = Cenario(ModoCalculo.Otimizado, 15000m);
        var resp = new EstimativaResponse
        {
            Modo = ModoCalculo.Comparativo, Padrao = p, Otimizado = o,
            Comparativo = EstimativaService.Comparar(p, o),
            Cabecalho = new CabecalhoEstimativa { Titulo = "Projeto Ebanx" },
        };

        using var wb = new XLWorkbook(new MemoryStream(ExportadorExcel.Gerar(resp)));
        Assert.Equal(["Resumo", "Padrão (planilha)", "Otimizado (pesquisa)", "Cotações", "Memória de cálculo", "Fontes"], wb.Worksheets.Select(w => w.Name));
        var ws = wb.Worksheet("Padrão (planilha)");
        Assert.Equal("EBANX CURITIBA", ws.Cell(2, 1).GetString());
        Assert.Equal(14236.60, ws.Cell(2, 29).GetDouble(), 2); // coluna "Total despesas"
        Assert.Equal(XLPageOrientation.Landscape, ws.PageSetup.PageOrientation);
        Assert.StartsWith("Projeto Ebanx", ExportadorExcel.NomeArquivo(resp, "xlsx"));
    }
}
