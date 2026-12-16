using CalculoDespesas.Domain.Compras;

namespace CalculoDespesas.Domain.Operacoes;

public record SalvarTecnicoLogisticaRequest(
    string Nome,
    string Cargo,
    string Especialidade,
    string BaseCidade,
    string BaseUf,
    bool Ativo,
    decimal CustoDiarioEstimado,
    string? Observacoes);

public record TecnicoCapacidadeDto(
    Guid Id,
    string Nome,
    string Cargo,
    string Especialidade,
    string BaseCidade,
    string BaseUf,
    bool Ativo,
    decimal CustoDiarioEstimado,
    string? Observacoes,
    string SituacaoHoje,
    string? ProjetoAtual,
    string? CidadeAtual,
    string? AtividadeAtual,
    string? ProximoProjeto,
    DateTime? ProximoInicio,
    int DiasAlocadosProximos30d,
    decimal OcupacaoProximos30dPct);

public record MembroAlocacaoDto(
    Guid TecnicoId,
    string Nome,
    string Cargo);

public record AlocacaoLogisticaDto(
    Guid Id,
    Guid? ProjetoCompraId,
    string? CodigoProjeto,
    string TituloProjeto,
    string ClienteNome,
    string Atividade,
    string Cidade,
    string Uf,
    double? Lat,
    double? Lon,
    DateTime DataInicio,
    DateTime DataFim,
    StatusAlocacaoLogistica Status,
    string? Observacoes,
    List<MembroAlocacaoDto> Membros,
    int RequisicoesPendentes);

public record SalvarAlocacaoLogisticaRequest(
    string TituloProjeto,
    string ClienteNome,
    string? CodigoProjeto,
    string Atividade,
    string Cidade,
    string Uf,
    DateTime DataInicio,
    DateTime DataFim,
    StatusAlocacaoLogistica Status,
    string? Observacoes,
    Guid? ProjetoCompraId,
    List<Guid> TecnicosIds);

public record MoverAlocacaoLogisticaRequest(
    DateTime? DataInicio,
    DateTime? DataFim,
    StatusAlocacaoLogistica? Status,
    List<Guid>? TecnicosIds);

public record CriarRequisicaoLogisticaRequest(
    Guid AlocacaoLogisticaId,
    CategoriaCompra Categoria,
    string Descricao,
    int Quantidade,
    decimal ValorEstimado,
    DateTime DataNecessidade,
    string? Observacao);

public record AtualizarStatusRequisicaoLogisticaRequest(
    StatusRequisicaoLogistica Status,
    Guid? LancamentoCompraId);

public record RequisicaoCompraLogisticaDto(
    Guid Id,
    Guid AlocacaoLogisticaId,
    string TituloProjeto,
    string ClienteNome,
    string CidadeUf,
    Guid? ProjetoCompraId,
    Guid? LancamentoCompraId,
    CategoriaCompra Categoria,
    string CategoriaRotulo,
    string Descricao,
    int Quantidade,
    decimal ValorEstimado,
    DateTime DataNecessidade,
    StatusRequisicaoLogistica Status,
    string? Observacao,
    string CriadoPor,
    DateTime CriadoEm);

public record CapacidadeSemanalDto(
    string SemanaRotulo,
    DateTime InicioSemana,
    DateTime FimSemana,
    int TecnicosAlocados,
    int CapacidadeTotal,
    decimal OcupacaoPct,
    bool EhPresente,
    bool EhPassado);

public record PinoMapaLogisticaDto(
    Guid AlocacaoId,
    string TituloProjeto,
    string ClienteNome,
    string Atividade,
    string CidadeUf,
    double Lat,
    double Lon,
    StatusAlocacaoLogistica Status,
    DateTime DataInicio,
    DateTime DataFim,
    List<string> Tecnicos);

public record ConflitoAgendaDto(
    Guid TecnicoId,
    string TecnicoNome,
    Guid AlocacaoAId,
    string ProjetoA,
    Guid AlocacaoBId,
    string ProjetoB,
    DateTime InicioConflito,
    DateTime FimConflito);

public record AtividadeResumoDto(
    string Atividade,
    int Projetos,
    int DiasEquipe);

public record UfResumoDto(
    string Uf,
    int Projetos,
    int TecnicosAlocados);

public record DashboardLogisticaDto(
    int TotalTecnicosAtivos,
    int TecnicosEmCampoHoje,
    int TecnicosDisponiveisHoje,
    decimal TaxaOcupacaoAtualPct,
    decimal TaxaOcupacaoFutura30dPct,
    int ProjetosEmCampoHoje,
    int ProjetosPlanejadosFuturo,
    int ProjetosConcluidos,
    int RequisicoesPendentesCompras,
    decimal ValorPendenteCompras,
    int ConflitosCount,
    List<CapacidadeSemanalDto> CapacidadeSemanal,
    List<AtividadeResumoDto> PorAtividade,
    List<UfResumoDto> PorUf,
    List<PinoMapaLogisticaDto> PinosMapa,
    List<ConflitoAgendaDto> Conflitos);

public record VendaDisponivelLogisticaDto(
    string Origem,
    Guid? OrcamentoServicoId,
    Guid? ProjetoCompraId,
    string Titulo,
    string ClienteNome,
    string? ClienteCnpj,
    string? CodigoProjeto,
    string Status,
    int AnoReferencia,
    int UnidadesViagem,
    decimal TotalProposta,
    decimal TotalViagem,
    bool JaImportadaLogistica,
    DateTime AtualizadoEm);

public record ImportarVendaLogisticaRequest(
    Guid? OrcamentoServicoId,
    Guid? ProjetoCompraId,
    DateTime? DataInicioPrevista,
    bool ModoSequencial = true);

public record ResultadoImportacaoVendaLogisticaDto(
    int AlocacoesCriadas,
    string Mensagem,
    List<AlocacaoLogisticaDto> Alocacoes);
