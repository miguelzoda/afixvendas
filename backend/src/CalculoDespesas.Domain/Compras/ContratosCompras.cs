namespace CalculoDespesas.Domain.Compras;

public record CaixinhaBudgetDto(
    CategoriaCompra Categoria,
    string Rotulo,
    decimal Orcado,
    decimal RealizadoCompras,
    decimal RealizadoAppTecnicos,
    decimal RealizadoTotal,
    decimal Saldo,
    decimal PercentualConsumido,
    string Semaforo);

public record LancamentoCompraDto(
    Guid Id,
    CategoriaCompra Categoria,
    string CategoriaRotulo,
    DateTime DataDespesa,
    string Descricao,
    string? Fornecedor,
    decimal Valor,
    string? NumeroNfOuRecibo,
    string? Observacao,
    string? JustificativaEstouro,
    OrigemLancamentoCompra Origem,
    string? IdExterno,
    string LancadoPor,
    DateTime CriadoEm);

public record ProjetoCompraResumoDto(
    Guid Id,
    Guid? OrcamentoServicoId,
    string? CodigoProjeto,
    string? CrmDealId,
    string Titulo,
    string ClienteNome,
    string? ClienteCnpj,
    StatusProjetoCompra Status,
    decimal TotalOrcado,
    decimal TotalRealizado,
    decimal SaldoGlobal,
    decimal PercentualConsumido,
    int QuantidadeLancamentos,
    DateTime AtualizadoEm);

public record ProjetoCompraDetalheDto(
    ProjetoCompraResumoDto Resumo,
    List<CaixinhaBudgetDto> Caixinhas,
    List<LancamentoCompraDto> Lancamentos);

public record CriarProjetoCompraRequest(
    string Titulo,
    string ClienteNome,
    string? ClienteCnpj,
    string? CodigoProjeto,
    Guid? OrcamentoServicoId,
    string? CrmDealId,
    decimal BudgetAereo,
    decimal BudgetHospedagem,
    decimal BudgetVeiculoCombustivel,
    decimal BudgetAlimentacao,
    decimal BudgetPlacasInsumos,
    decimal BudgetOutros);

public record AtualizarProjetoCompraRequest(
    string? CodigoProjeto,
    StatusProjetoCompra? Status,
    decimal? BudgetAereo,
    decimal? BudgetHospedagem,
    decimal? BudgetVeiculoCombustivel,
    decimal? BudgetAlimentacao,
    decimal? BudgetPlacasInsumos,
    decimal? BudgetOutros);

public record CriarLancamentoCompraRequest(
    CategoriaCompra Categoria,
    DateTime DataDespesa,
    string Descricao,
    string? Fornecedor,
    decimal Valor,
    string? NumeroNfOuRecibo,
    string? Observacao,
    string? JustificativaEstouro);

public record DespesaTecnicoExternaDto(
    string IdExterno,
    DateTime DataDespesa,
    int? CodigoDespesa,
    string TipoDescricao,
    string Descricao,
    decimal Valor,
    string? Funcionario,
    string? NumeroRelatorio);

public record ResultadoSyncAppTecnicosDto(
    bool Conectado,
    int Importados,
    int Atualizados,
    int Ignorados,
    string Mensagem,
    ProjetoCompraDetalheDto? Projeto);

public record StatusAppDespesasDto(bool Configurada, string Origem);
