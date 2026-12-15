using System.Globalization;

namespace CalculoDespesas.Domain.Inventario;

public enum TipoInventario { Estoque, Ativo }
public enum TipoLocalInventario { Simples, Complexo, Desorganizado, Risco }
/// <summary>Qual variável o sistema recalcula quando as outras mudam.</summary>
public enum VariavelResolvida { Inventariantes, Dias }
public enum BaseCusto { Hora, Dia }

public record ClienteInventario
{
    public string? Nome { get; init; }
    public string? Cnpj { get; init; }
    public string? ContatoNome { get; init; }
    public string? ContatoEmail { get; init; }
    public string? ContatoTelefone { get; init; }
}

/// <summary>Premissas com valor padrão — vêm do projeto original (cliente de referência) e são editáveis.</summary>
public record PremissasInventario
{
    public decimal FatorGrande { get; init; } = 0.6m;        // item grande rende 60% do pequeno
    public decimal FatorPesagem { get; init; } = 0.4m;       // item com pesagem rende 40% do pequeno
    public int Contagens { get; init; } = 3;                 // 1ª completa, 2ª cega completa, 3ª divergências
    public decimal PctDivergencia { get; init; } = 0.10m;    // SKUs que vão para a 3ª contagem
    public decimal FatorTerceira { get; init; } = 0.5m;      // 3ª contagem: 40/80 SKUs/h no projeto original
    public decimal HorasPagas { get; init; } = 8m;
    public decimal HorasEfetivas { get; init; } = 6.5m;
    public int ContadoresPorLider { get; init; } = 9;
    public decimal Contingencia { get; init; }               // fração sobre o custo
    public decimal Impostos { get; init; } = 0.18m;          // fração sobre o preço
    public decimal Margem { get; init; } = 0.20m;            // fração sobre o preço
}

public record CustosInventario
{
    public BaseCusto Base { get; init; } = BaseCusto.Hora;
    /// <summary>Custo do inventariante: R$/hora (Base = Hora) ou R$/dia (Base = Dia).</summary>
    public decimal Inventariante { get; init; } = 160m;
    /// <summary>Vazio = mesmo custo do inventariante.</summary>
    public decimal? Lider { get; init; }
    public decimal? Coordenador { get; init; }
    public decimal? Analista { get; init; }
}

public record InventarioEstoqueRequest
{
    public string? Titulo { get; init; }
    public ClienteInventario Cliente { get; init; } = new();
    public TipoInventario Tipo { get; init; } = TipoInventario.Estoque;
    public int Skus { get; init; }
    public int Itens { get; init; }
    public int Locais { get; init; } = 1;
    public int GalpoesPorLocal { get; init; } = 1;
    /// <summary>Mix da base em percentual (0–100). Soma deve ser 100.</summary>
    public decimal PctGrande { get; init; }
    public decimal PctPequeno { get; init; } = 100;
    public decimal PctPesagem { get; init; }
    public TipoLocalInventario TipoLocal { get; init; } = TipoLocalInventario.Simples;
    /// <summary>SKUs por hora por técnico (base: itens pequenos).</summary>
    public decimal ProdutividadeSku { get; init; } = 80;
    public int Dias { get; init; } = 3;
    public int Inventariantes { get; init; } = 1;
    public VariavelResolvida Resolver { get; init; } = VariavelResolvida.Inventariantes;
    public CustosInventario Custos { get; init; } = new();
    public PremissasInventario Premissas { get; init; } = new();
}

public record EtapaContagem(string Nome, int Skus, decimal Produtividade, decimal HorasHomem);
public record DiaCronograma(int Dia, List<string> Etapas, decimal HorasHomem, decimal Capacidade);
public record FuncaoEquipe(string Funcao, int Quantidade, decimal CustoUnitario, string BaseUnitario, decimal CustoTotal);

public record InventarioEstoqueResponse
{
    public InventarioEstoqueRequest Entrada { get; init; } = new();
    public decimal ProdutividadeEfetiva { get; init; }
    public decimal PecasPorSku { get; init; }
    public List<EtapaContagem> Etapas { get; init; } = [];
    public decimal HorasHomemProdutivas { get; init; }
    public int Dias { get; init; }
    public int Inventariantes { get; init; }
    public int Lideres { get; init; }
    public int Coordenadores { get; init; }
    public int Analistas { get; init; }
    public int TotalPessoas { get; init; }
    public decimal HorasHomemPagas { get; init; }
    public decimal OcupacaoEquipe { get; init; }      // HH produtivas ÷ capacidade contratada
    public List<DiaCronograma> Cronograma { get; init; } = [];
    public List<FuncaoEquipe> Equipe { get; init; } = [];
    public decimal CustoMaoDeObra { get; init; }
    public decimal PctAcrescimoLocal { get; init; }
    public decimal AcrescimoLocal { get; init; }
    public decimal ContingenciaValor { get; init; }
    public decimal CustoTotal { get; init; }
    public decimal MargemValor { get; init; }
    public decimal ImpostosValor { get; init; }
    public decimal PrecoCliente { get; init; }
    public decimal PrecoPorSku { get; init; }
    public decimal PrecoPorItem { get; init; }
    public decimal PrecoPorDia { get; init; }
    public bool PendenteAnaliseGlauco { get; init; }
    public List<string> Avisos { get; init; } = [];
    public List<LinhaMemoria> Memoria { get; init; } = [];
    public DateTime CalculadoEm { get; init; } = DateTime.UtcNow;
}

public class ValidacaoInventarioException(List<string> erros) : Exception(string.Join(" ", erros))
{
    public List<string> Erros { get; } = erros;
}

public static class CalculadoraInventario
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");
    private static string M(decimal v) => v.ToString("C2", Pt);
    private static string N(decimal v, string f = "#,##0.##") => v.ToString(f, Pt);
    private static string P(decimal v) => (v * 100).ToString("0.##", Pt) + "%";

    public static decimal AcrescimoLocal(TipoLocalInventario t) => t switch
    {
        TipoLocalInventario.Complexo => 0.20m,
        TipoLocalInventario.Desorganizado => 0.35m,
        _ => 0m,
    };

    public static string NomeLocal(TipoLocalInventario t) => t switch
    {
        TipoLocalInventario.Complexo => "Complexo (+20% no custo)",
        TipoLocalInventario.Desorganizado => "Desorganizado (+35% no custo)",
        TipoLocalInventario.Risco => "De risco (requer análise do Glauco)",
        _ => "Simples",
    };

    public static InventarioEstoqueResponse Calcular(InventarioEstoqueRequest r)
    {
        var p = r.Premissas;
        var erros = new List<string>();
        if (r.Tipo == TipoInventario.Ativo) erros.Add("A rotina de inventário de ativo ainda está em definição — selecione Estoque.");
        if (r.Skus <= 0) erros.Add("Informe a quantidade de SKUs.");
        if (r.Itens < 0) erros.Add("Quantidade de itens inválida.");
        if (r.Locais <= 0) erros.Add("Informe ao menos 1 local.");
        if (r.GalpoesPorLocal <= 0) erros.Add("Informe ao menos 1 galpão por local.");
        if (r.PctGrande < 0 || r.PctPequeno < 0 || r.PctPesagem < 0) erros.Add("Percentuais do tipo de item não podem ser negativos.");
        var somaMix = r.PctGrande + r.PctPequeno + r.PctPesagem;
        if (Math.Abs(somaMix - 100) > 0.5m) erros.Add($"O tipo de item deve somar 100% (está em {N(somaMix)}%).");
        if (r.ProdutividadeSku <= 0) erros.Add("Produtividade por SKU deve ser maior que zero.");
        if (p.HorasEfetivas <= 0 || p.HorasPagas <= 0) erros.Add("Horas do turno devem ser maiores que zero.");
        if (p.HorasEfetivas > p.HorasPagas) erros.Add("Horas efetivas não podem passar das horas pagas.");
        if (p.FatorGrande <= 0 || p.FatorPesagem <= 0 || p.FatorTerceira <= 0) erros.Add("Fatores de produtividade devem ser maiores que zero.");
        if (p.Contagens is < 1 or > 3) erros.Add("Número de contagens deve ser 1, 2 ou 3.");
        if (p.Impostos + p.Margem >= 1) erros.Add("Impostos + margem devem ser menores que 100%.");
        if (r.Custos.Inventariante <= 0) erros.Add("Informe o custo do inventariante.");
        if (r.Resolver == VariavelResolvida.Inventariantes && r.Dias <= 0) erros.Add("Informe a quantidade de dias.");
        if (r.Resolver == VariavelResolvida.Dias && r.Inventariantes <= 0) erros.Add("Informe a quantidade de inventariantes.");
        if (erros.Count > 0) throw new ValidacaoInventarioException(erros);

        var avisos = new List<string>();
        var mem = new List<LinhaMemoria>();

        // ---- Produtividade efetiva (média ponderada pelo tempo) ----
        decimal fp = r.PctPequeno / somaMix, fg = r.PctGrande / somaMix, fw = r.PctPesagem / somaMix;
        decimal prod = r.ProdutividadeSku;
        decimal prodEf = 1 / (fp / prod + fg / (prod * p.FatorGrande) + fw / (prod * p.FatorPesagem));
        prodEf = Math.Round(prodEf, 2);
        mem.Add(new("Produtividade efetiva",
            $"1 ÷ ({P(fp)} ÷ {N(prod)} + {P(fg)} ÷ ({N(prod)} × {N(p.FatorGrande)}) + {P(fw)} ÷ ({N(prod)} × {N(p.FatorPesagem)}))  [pequeno / grande / pesagem]",
            $"{N(prodEf)} SKUs/h"));

        // ---- Etapas de contagem ----
        var etapas = new List<EtapaContagem> { new("1ª contagem (completa)", r.Skus, prodEf, Math.Round(r.Skus / prodEf, 2)) };
        if (p.Contagens >= 2) etapas.Add(new("2ª contagem cega (completa)", r.Skus, prodEf, Math.Round(r.Skus / prodEf, 2)));
        if (p.Contagens >= 3)
        {
            int skus3 = (int)Math.Round(r.Skus * p.PctDivergencia, MidpointRounding.AwayFromZero);
            var prod3 = Math.Round(prodEf * p.FatorTerceira, 2);
            if (skus3 > 0) etapas.Add(new("3ª contagem (divergências)", skus3, prod3, Math.Round(skus3 / prod3, 2)));
        }
        foreach (var e in etapas)
            mem.Add(new(e.Nome, $"{N(e.Skus)} SKUs ÷ {N(e.Produtividade)} SKUs/h", $"{N(e.HorasHomem)} HH"));
        decimal hh = etapas.Sum(e => e.HorasHomem);
        mem.Add(new("Horas-homem produtivas", string.Join(" + ", etapas.Select(e => N(e.HorasHomem))), $"{N(hh)} HH"));

        // ---- Dias × inventariantes (um define o outro) ----
        int dias, inv;
        if (r.Resolver == VariavelResolvida.Inventariantes)
        {
            dias = r.Dias;
            inv = Math.Max(1, (int)Math.Ceiling(hh / (dias * p.HorasEfetivas)));
            mem.Add(new("Inventariantes", $"ARRED.CIMA({N(hh)} HH ÷ ({dias} dia(s) × {N(p.HorasEfetivas)} h efetivas))", $"{inv}"));
        }
        else
        {
            inv = r.Inventariantes;
            dias = Math.Max(1, (int)Math.Ceiling(hh / (inv * p.HorasEfetivas)));
            mem.Add(new("Dias de inventário", $"ARRED.CIMA({N(hh)} HH ÷ ({inv} inventariante(s) × {N(p.HorasEfetivas)} h efetivas))", $"{dias} dia(s)"));
        }

        int galpoes = r.Locais * r.GalpoesPorLocal;
        int lideres = Math.Max((int)Math.Ceiling(inv / (decimal)p.ContadoresPorLider), Math.Min(galpoes, inv));
        int coord = r.Locais;
        int analistas = 1;
        int pessoas = inv + lideres + coord + analistas;
        mem.Add(new("Líderes", $"maior entre ARRED.CIMA({inv} ÷ {p.ContadoresPorLider}) e 1 por galpão ({galpoes} galpão(ões))", $"{lideres}"));
        mem.Add(new("Coordenadores", $"1 por local ({r.Locais} local(is))", $"{coord}"));
        mem.Add(new("Analista de dados", "1 por projeto", "1"));
        mem.Add(new("Total de pessoas", $"{inv} + {lideres} + {coord} + {analistas}", $"{pessoas}"));

        decimal hhPagas = pessoas * dias * p.HorasPagas;
        decimal capacidade = inv * dias * p.HorasEfetivas;
        decimal ocupacao = capacidade == 0 ? 0 : Math.Round(hh / capacidade, 4);
        mem.Add(new("Horas-homem pagas", $"{pessoas} pessoas × {dias} dia(s) × {N(p.HorasPagas)} h pagas", $"{N(hhPagas)} HH"));
        mem.Add(new("Ocupação da equipe", $"{N(hh)} HH produtivas ÷ ({inv} × {dias} × {N(p.HorasEfetivas)}) HH disponíveis", P(ocupacao)));

        // ---- Cronograma: preenche a capacidade diária na ordem das contagens ----
        var crono = new List<DiaCronograma>();
        decimal capDia = inv * p.HorasEfetivas;
        var restante = etapas.Select(e => e.HorasHomem).ToArray();
        int atual = 0;
        for (int d = 1; d <= dias; d++)
        {
            decimal livre = capDia, usado = 0;
            var nomes = new List<string>();
            while (atual < etapas.Count && livre > 0.0001m)
            {
                var feito = Math.Min(restante[atual], livre);
                livre -= feito;
                usado += feito;
                restante[atual] -= feito;
                nomes.Add($"{etapas[atual].Nome}: {N(feito)} HH");
                if (restante[atual] <= 0.0001m) atual++;
            }
            crono.Add(new DiaCronograma(d, nomes, Math.Round(usado, 2), capDia));
        }

        // ---- Custos ----
        var c = r.Custos;
        decimal Diaria(decimal v) => c.Base == BaseCusto.Hora ? v * p.HorasPagas : v;
        string baseTxt = c.Base == BaseCusto.Hora ? "/hora" : "/dia";
        FuncaoEquipe F(string nome, int qtd, decimal valor) => new(nome, qtd, valor, baseTxt, Math.Round(qtd * dias * Diaria(valor), 2));
        var equipe = new List<FuncaoEquipe>
        {
            F("Inventariante", inv, c.Inventariante),
            F("Líder", lideres, c.Lider ?? c.Inventariante),
            F("Coordenador", coord, c.Coordenador ?? c.Inventariante),
            F("Analista de dados", analistas, c.Analista ?? c.Inventariante),
        };
        foreach (var f in equipe)
            mem.Add(new($"Custo — {f.Funcao}", c.Base == BaseCusto.Hora
                ? $"{f.Quantidade} × {dias} dia(s) × {N(p.HorasPagas)} h × {M(f.CustoUnitario)}/h"
                : $"{f.Quantidade} × {dias} dia(s) × {M(f.CustoUnitario)}/dia", M(f.CustoTotal)));

        decimal mo = equipe.Sum(f => f.CustoTotal);
        decimal pctLocal = AcrescimoLocal(r.TipoLocal);
        decimal acresc = Math.Round(mo * pctLocal, 2);
        decimal cont = Math.Round((mo + acresc) * p.Contingencia, 2);
        decimal custo = mo + acresc + cont;
        decimal preco = Math.Round(custo / (1 - p.Impostos - p.Margem), 2);
        decimal impostos = Math.Round(preco * p.Impostos, 2);
        decimal margem = preco - custo - impostos;

        mem.Add(new("Custo de mão de obra", string.Join(" + ", equipe.Select(f => M(f.CustoTotal))), M(mo)));
        mem.Add(new("Acréscimo do local", $"{NomeLocal(r.TipoLocal)}: {P(pctLocal)} × {M(mo)}", M(acresc)));
        mem.Add(new("Contingência", $"{P(p.Contingencia)} × {M(mo + acresc)}", M(cont)));
        mem.Add(new("Custo total", $"{M(mo)} + {M(acresc)} + {M(cont)}", M(custo)));
        mem.Add(new("Valor ao cliente", $"{M(custo)} ÷ (1 - {P(p.Impostos)} impostos - {P(p.Margem)} margem)", M(preco)));
        mem.Add(new("Impostos (no preço)", $"{P(p.Impostos)} × {M(preco)}", M(impostos)));
        mem.Add(new("Margem (no preço)", $"{M(preco)} - {M(custo)} - {M(impostos)}", M(margem)));

        // ---- Avisos ----
        bool risco = r.TipoLocal == TipoLocalInventario.Risco;
        if (risco) avisos.Add("Local de risco: o valor é apenas uma referência — solicite a análise do Glauco antes de enviar ao cliente.");
        if (r.Itens > 0 && r.Itens < r.Skus) avisos.Add("A soma de itens é menor que a quantidade de SKUs — confira os dados.");
        if (dias < etapas.Count) avisos.Add($"{etapas.Count} contagens em {dias} dia(s): mais de uma contagem no mesmo dia — a 2ª contagem cega deve ser feita por outra equipe ou em outro setor.");
        if (ocupacao < 0.6m) avisos.Add($"Equipe ocupada só {P(ocupacao)} do tempo disponível — dá para reduzir inventariantes ou dias.");
        if (inv > 60) avisos.Add($"{inv} inventariantes simultâneos: verifique se o espaço físico comporta essa equipe.");

        return new InventarioEstoqueResponse
        {
            Entrada = r with { Dias = dias, Inventariantes = inv },
            ProdutividadeEfetiva = prodEf,
            PecasPorSku = r.Skus == 0 ? 0 : Math.Round(r.Itens / (decimal)r.Skus, 2),
            Etapas = etapas,
            HorasHomemProdutivas = hh,
            Dias = dias,
            Inventariantes = inv,
            Lideres = lideres,
            Coordenadores = coord,
            Analistas = analistas,
            TotalPessoas = pessoas,
            HorasHomemPagas = hhPagas,
            OcupacaoEquipe = ocupacao,
            Cronograma = crono,
            Equipe = equipe,
            CustoMaoDeObra = mo,
            PctAcrescimoLocal = pctLocal,
            AcrescimoLocal = acresc,
            ContingenciaValor = cont,
            CustoTotal = custo,
            MargemValor = margem,
            ImpostosValor = impostos,
            PrecoCliente = preco,
            PrecoPorSku = Math.Round(preco / r.Skus, 4),
            PrecoPorItem = r.Itens > 0 ? Math.Round(preco / r.Itens, 4) : 0,
            PrecoPorDia = Math.Round(preco / dias, 2),
            PendenteAnaliseGlauco = risco,
            Avisos = avisos,
            Memoria = mem,
        };
    }

    /// <summary>CNPJ com 14 dígitos e dígitos verificadores válidos.</summary>
    public static bool CnpjValido(string? cnpj)
    {
        var d = new string((cnpj ?? "").Where(char.IsDigit).ToArray());
        if (d.Length != 14 || d.Distinct().Count() == 1) return false;
        int Dv(string s, int[] pesos) { int soma = s.Select((ch, i) => (ch - '0') * pesos[i]).Sum(); int r = soma % 11; return r < 2 ? 0 : 11 - r; }
        int[] p1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], p2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        return Dv(d[..12], p1) == d[12] - '0' && Dv(d[..13], p2) == d[13] - '0';
    }
}
