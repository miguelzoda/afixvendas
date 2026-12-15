namespace CalculoDespesas.Domain;

/// <summary>
/// Uma linha da aba "Config. Est. despesas" da planilha (ex.: "SP - Capital").
/// </summary>
public class ParametroRegional
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";          // "SP - Capital"
    public string Tipo { get; set; } = "";            // Capital | Interior
    public string Regiao { get; set; } = "";
    public string Estado { get; set; } = "";
    public string Uf { get; set; } = "";
    public decimal HospedagemDiariaDuplo { get; set; }
    public decimal AlimentacaoDiariaTecnico { get; set; }
    public decimal LocacaoCarroDiaria { get; set; }
    public decimal LocomocaoDiaria { get; set; }
    public decimal LocomocaoUnico { get; set; }
    public bool UsaAereo { get; set; }
    public decimal PassagemAerea { get; set; }
    public decimal PassagemAereaAntecedencia { get; set; }
    public decimal PercentualOutros { get; set; }
    public bool TrabalhaFimDeSemana { get; set; }

    public static string MontarCodigo(string uf, TipoLocalidade tipo) =>
        $"{uf.ToUpperInvariant()} - {(tipo == TipoLocalidade.Capital ? "Capital" : "Interior")}";
}

/// <summary>
/// Parâmetros gerais (rodapé da aba de configuração + opções do sistema).
/// </summary>
public class ParametrosGerais
{
    public int Id { get; set; } = 1;
    public int ProdutividadePadrao { get; set; } = 190;        // itens/dia por técnico
    public int PassageirosPorCarro { get; set; } = 5;
    public bool SomaImpostos { get; set; }
    public decimal AliquotaImpostos { get; set; } = 0.18m;

    /// <summary>
    /// A planilha original busca o "St_FDS" na coluna errada (Cst. Passagem Aérea),
    /// então SEMPRE conta finais de semana. true = reproduz a planilha exatamente;
    /// false = usa a coluna ST_FDS como pretendido.
    /// </summary>
    public bool FdsComoPlanilhaOriginal { get; set; } = true;

    /// <summary>
    /// Opcional (a planilha não usa): aplica a "Cst. Passagem Aérea (c/ antecedência)" quando o início
    /// estiver a pelo menos <see cref="DiasAntecedenciaPassagem"/> dias.
    /// </summary>
    public bool UsarPassagemAntecedencia { get; set; }
    public int DiasAntecedenciaPassagem { get; set; } = 15;

    /// <summary>Carro alugado saindo da base: combustível + pedágio + desgaste, por km rodado.</summary>
    public decimal CustoKmCarro { get; set; } = 0.80m;
    /// <summary>Estimativa de passagem de ônibus por km (usada quando não há pesquisa online).</summary>
    public decimal TarifaOnibusKm { get; set; } = 0.25m;

    /// <summary>Cidade-base da equipe (origem das passagens na pesquisa online).</summary>
    public string CidadeOrigem { get; set; } = "São Paulo";
    public string UfOrigem { get; set; } = "SP";

    /// <summary>Cidades com equipe própria ("São Paulo/SP; Rio de Janeiro/RJ"): locais perto delas não têm hospedagem.</summary>
    public string BasesSemHospedagem { get; set; } = "São Paulo/SP; Rio de Janeiro/RJ";
    /// <summary>Distância rodoviária máxima (km) de uma base para a equipe ir e voltar no dia, sem hospedagem. 0 = desligado.</summary>
    public int RaioSemHospedagemKm { get; set; } = 60;
    /// <summary>Proximidade (km por estrada) para: reaproveitar pesquisa de preços de cidade vizinha e formar polos
    /// (locais próximos feitos a partir de uma só hospedagem). 0 = desligado.</summary>
    public int RaioProximidadeKm { get; set; } = 40;

    // ---- Deslocamento entre locais (ex.: agências) de uma mesma unidade ----
    /// <summary>Horas que um técnico perde a cada troca de local (trânsito até a próxima agência).</summary>
    public decimal TempoTrocaLocalHoras { get; set; } = 1m;
    public decimal JornadaHoras { get; set; } = 8m;
    /// <summary>Custo de cada troca de local por técnico quando NÃO há carro alugado (app/ônibus). Com carro, a locação cobre.</summary>
    public decimal CustoTrocaLocal { get; set; } = 25m;

    // ---- Mão de obra e preço de venda (modelo da planilha do Glauco) ----
    public decimal SalarioTecnico { get; set; } = 2500m;
    public decimal FatorEncargos { get; set; } = 1.6m;
    public int DiasUteisMes { get; set; } = 20;
    public decimal ImpostosVenda { get; set; } = 0.256m;
    public decimal AdmComVenda { get; set; } = 0.20m;
    public decimal LucroVenda { get; set; } = 0.17m;
    /// <summary>Custo de um técnico por dia útil: salário × encargos ÷ dias úteis no mês.</summary>
    public decimal CustoMoDia => DiasUteisMes > 0 ? Math.Round(SalarioTecnico * FatorEncargos / DiasUteisMes, 2) : 0;

    /// <summary>Lista de (cidade, UF) das bases.</summary>
    public List<(string cidade, string uf)> Bases() => BasesSemHospedagem
        .Split([';', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(b => b.Split('/', '-') is [var c, var u] ? (c.Trim(), u.Trim().ToUpperInvariant()) : (b.Trim(), ""))
        .Where(b => b.Item1.Length > 0 && b.Item2.Length == 2).ToList();

    public string FonteParametros { get; set; } = "Tabela de vendas AFIXCODE 1S2026_v4.xlsx";
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

public enum TipoLocalidade { Capital, Interior }
