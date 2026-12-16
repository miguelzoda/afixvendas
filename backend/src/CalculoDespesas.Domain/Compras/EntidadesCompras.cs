namespace CalculoDespesas.Domain.Compras;

public enum CategoriaCompra
{
    Aereo,
    Hospedagem,
    VeiculoCombustivel,
    Alimentacao,
    PlacasInsumos,
    Outros,
}

public enum StatusProjetoCompra
{
    Aberto,
    EmExecucao,
    Encerrado,
}

public enum OrigemLancamentoCompra
{
    Compras,
    AppTecnicos,
}

public class ValidacaoComprasException(List<string> erros) : Exception(string.Join(" ", erros))
{
    public List<string> Erros { get; } = erros;
}

public class ProjetoCompra
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? OrcamentoServicoId { get; set; }
    public string? CodigoProjeto { get; set; }
    public string? CrmDealId { get; set; }
    public string Titulo { get; set; } = "";
    public string ClienteNome { get; set; } = "";
    public string? ClienteCnpj { get; set; }
    public StatusProjetoCompra Status { get; set; } = StatusProjetoCompra.Aberto;

    public decimal BudgetAereo { get; set; }
    public decimal BudgetHospedagem { get; set; }
    public decimal BudgetVeiculoCombustivel { get; set; }
    public decimal BudgetAlimentacao { get; set; }
    public decimal BudgetPlacasInsumos { get; set; }
    public decimal BudgetOutros { get; set; }

    public string CriadoPor { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;

    public List<LancamentoCompra> Lancamentos { get; set; } = [];
}

public class LancamentoCompra
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProjetoCompraId { get; set; }
    public CategoriaCompra Categoria { get; set; }
    public DateTime DataDespesa { get; set; }
    public string Descricao { get; set; } = "";
    public string? Fornecedor { get; set; }
    public decimal Valor { get; set; }
    public string? NumeroNfOuRecibo { get; set; }
    public string? Observacao { get; set; }
    public string? JustificativaEstouro { get; set; }
    public OrigemLancamentoCompra Origem { get; set; } = OrigemLancamentoCompra.Compras;
    public string? IdExterno { get; set; }
    public string LancadoPor { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
