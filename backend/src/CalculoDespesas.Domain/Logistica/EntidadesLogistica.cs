using CalculoDespesas.Domain.Compras;

namespace CalculoDespesas.Domain.Operacoes;

public enum StatusAlocacaoLogistica
{
    Planejado,
    EmCampo,
    Concluido,
    Cancelado,
}

public enum StatusRequisicaoLogistica
{
    Pendente,
    EnviadaCompras,
    Comprada,
    Cancelada,
}

public class ValidacaoLogisticaException(List<string> erros) : Exception(string.Join(" ", erros))
{
    public List<string> Erros { get; } = erros;
}

public class TecnicoLogistica
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Nome { get; set; } = "";
    public string Cargo { get; set; } = "Técnico";
    public string Especialidade { get; set; } = "Inventário";
    public string BaseCidade { get; set; } = "São Paulo";
    public string BaseUf { get; set; } = "SP";
    public bool Ativo { get; set; } = true;
    public decimal CustoDiarioEstimado { get; set; }
    public string? Observacoes { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

public class AlocacaoLogistica
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? OrcamentoOrigemId { get; set; }
    public Guid? ProjetoCompraId { get; set; }
    public string? CodigoProjeto { get; set; }
    public string TituloProjeto { get; set; } = "";
    public string ClienteNome { get; set; } = "";
    public string Atividade { get; set; } = "Inventário Físico";
    public string Cidade { get; set; } = "";
    public string Uf { get; set; } = "SP";
    public double? Lat { get; set; }
    public double? Lon { get; set; }
    public DateTime DataInicio { get; set; }
    public DateTime DataFim { get; set; }
    public StatusAlocacaoLogistica Status { get; set; } = StatusAlocacaoLogistica.Planejado;
    public string? Observacoes { get; set; }
    public string CriadoPor { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;

    public List<AlocacaoLogisticaMembro> Membros { get; set; } = [];
}

public class AlocacaoLogisticaMembro
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AlocacaoLogisticaId { get; set; }
    public Guid TecnicoLogisticaId { get; set; }
    public string? FuncaoNaEquipe { get; set; }
}

public class RequisicaoCompraLogistica
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AlocacaoLogisticaId { get; set; }
    public Guid? ProjetoCompraId { get; set; }
    public Guid? LancamentoCompraId { get; set; }
    public CategoriaCompra Categoria { get; set; }
    public string Descricao { get; set; } = "";
    public int Quantidade { get; set; } = 1;
    public decimal ValorEstimado { get; set; }
    public DateTime DataNecessidade { get; set; }
    public StatusRequisicaoLogistica Status { get; set; } = StatusRequisicaoLogistica.Pendente;
    public string? Observacao { get; set; }
    public string CriadoPor { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}
