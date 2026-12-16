CREATE TABLE [AlocacoesLogistica] (
    [Id] uniqueidentifier NOT NULL,
    [OrcamentoOrigemId] uniqueidentifier NULL,
    [ProjetoCompraId] uniqueidentifier NULL,
    [CodigoProjeto] nvarchar(60) NULL,
    [TituloProjeto] nvarchar(200) NOT NULL,
    [ClienteNome] nvarchar(200) NOT NULL,
    [Atividade] nvarchar(100) NOT NULL,
    [Cidade] nvarchar(120) NOT NULL,
    [Uf] nvarchar(4) NOT NULL,
    [Lat] float NULL,
    [Lon] float NULL,
    [DataInicio] datetime2 NOT NULL,
    [DataFim] datetime2 NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [Observacoes] nvarchar(500) NULL,
    [CriadoPor] nvarchar(180) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_AlocacoesLogistica] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [AuditoriaLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [UsuarioEmail] nvarchar(180) NOT NULL,
    [Perfil] nvarchar(30) NOT NULL,
    [Acao] nvarchar(80) NOT NULL,
    [Entidade] nvarchar(80) NOT NULL,
    [DetalhesJson] nvarchar(max) NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_AuditoriaLogs] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [CargosMdo] (
    [Id] int NOT NULL IDENTITY,
    [Codigo] nvarchar(40) NOT NULL,
    [Nome] nvarchar(120) NOT NULL,
    [Grupo] nvarchar(30) NOT NULL,
    [SalarioMensal] decimal(18,4) NOT NULL,
    [HorasMes] decimal(18,4) NOT NULL,
    [PercentualEncargos] decimal(18,4) NOT NULL,
    [CustoHoraBaseOverride] decimal(18,4) NULL,
    [Ativo] bit NOT NULL,
    CONSTRAINT [PK_CargosMdo] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [CatalogoCivil] (
    [Id] int NOT NULL IDENTITY,
    [Codigo] nvarchar(40) NOT NULL,
    [Nome] nvarchar(160) NOT NULL,
    [Categoria] nvarchar(60) NOT NULL,
    [ValorCompleta] decimal(18,4) NOT NULL,
    [ValorSomenteVu] decimal(18,4) NOT NULL,
    [ValorSeguros] decimal(18,4) NOT NULL,
    [AcrescimoDistanciaPct] decimal(18,4) NOT NULL,
    [Ativo] bit NOT NULL,
    CONSTRAINT [PK_CatalogoCivil] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [CatalogoPlacas] (
    [Id] int NOT NULL IDENTITY,
    [Codigo] nvarchar(40) NOT NULL,
    [Nome] nvarchar(160) NOT NULL,
    [Fornecedor] nvarchar(80) NOT NULL,
    [Unidade] nvarchar(20) NOT NULL,
    [QtdMinima] int NOT NULL,
    [PrecoMinimo] decimal(18,4) NOT NULL,
    [PrecoSugerido] decimal(18,4) NOT NULL,
    [Ativo] bit NOT NULL,
    CONSTRAINT [PK_CatalogoPlacas] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Configuracoes] (
    [Chave] nvarchar(120) NOT NULL,
    [Valor] nvarchar(max) NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_Configuracoes] PRIMARY KEY ([Chave])
);
GO


CREATE TABLE [Estimativas] (
    [Id] uniqueidentifier NOT NULL,
    [Titulo] nvarchar(200) NOT NULL,
    [Modo] int NOT NULL,
    [QtdeUnidades] int NOT NULL,
    [TotalPadrao] decimal(18,4) NULL,
    [TotalOtimizado] decimal(18,4) NULL,
    [RequestJson] nvarchar(max) NOT NULL,
    [ResponseJson] nvarchar(max) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_Estimativas] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Importacoes] (
    [Id] int NOT NULL IDENTITY,
    [Arquivo] nvarchar(260) NOT NULL,
    [Regionais] int NOT NULL,
    [Resumo] nvarchar(max) NOT NULL,
    [ImportadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_Importacoes] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Inventarios] (
    [Id] uniqueidentifier NOT NULL,
    [Titulo] nvarchar(200) NOT NULL,
    [Cliente] nvarchar(200) NOT NULL,
    [Skus] int NOT NULL,
    [Dias] int NOT NULL,
    [Inventariantes] int NOT NULL,
    [PrecoCliente] decimal(18,4) NOT NULL,
    [PendenteAnalise] bit NOT NULL,
    [RequestJson] nvarchar(max) NOT NULL,
    [ResponseJson] nvarchar(max) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_Inventarios] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [MatrizesSetorPorte] (
    [Id] int NOT NULL IDENTITY,
    [SetorId] int NOT NULL,
    [SetorNome] nvarchar(120) NOT NULL,
    [OrdemFaixa] int NOT NULL,
    [FaixaDescricao] nvarchar(80) NOT NULL,
    [ItensMin] int NOT NULL,
    [ItensMax] int NULL,
    [ProdFisico] int NOT NULL,
    [ProdContabil] int NOT NULL,
    [ProdAvaliacao] int NOT NULL,
    [ProdReconstituicao] int NOT NULL,
    [HorasSaneamento] int NOT NULL,
    [PrazoDias] int NOT NULL,
    CONSTRAINT [PK_MatrizesSetorPorte] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [OAuthClientes] (
    [ClientId] nvarchar(80) NOT NULL,
    [ClientName] nvarchar(160) NOT NULL,
    [RedirectUrisJson] nvarchar(1000) NOT NULL,
    [TokenEndpointAuthMethod] nvarchar(40) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_OAuthClientes] PRIMARY KEY ([ClientId])
);
GO


CREATE TABLE [OAuthCodigos] (
    [CodeHash] nvarchar(64) NOT NULL,
    [ClientId] nvarchar(80) NOT NULL,
    [UsuarioId] uniqueidentifier NOT NULL,
    [RedirectUri] nvarchar(500) NOT NULL,
    [CodeChallenge] nvarchar(128) NOT NULL,
    [Scope] nvarchar(200) NOT NULL,
    [ExpiraEm] datetime2 NOT NULL,
    [UsadoEm] datetime2 NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_OAuthCodigos] PRIMARY KEY ([CodeHash])
);
GO


CREATE TABLE [OAuthRefreshTokens] (
    [TokenHash] nvarchar(64) NOT NULL,
    [ClientId] nvarchar(80) NOT NULL,
    [UsuarioId] uniqueidentifier NOT NULL,
    [Scope] nvarchar(200) NOT NULL,
    [ExpiraEm] datetime2 NOT NULL,
    [RevogadoEm] datetime2 NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_OAuthRefreshTokens] PRIMARY KEY ([TokenHash])
);
GO


CREATE TABLE [OrcamentosServicos] (
    [Id] uniqueidentifier NOT NULL,
    [OrcamentoOrigemId] uniqueidentifier NULL,
    [Revisao] int NOT NULL,
    [Titulo] nvarchar(200) NOT NULL,
    [ClienteCnpj] nvarchar(24) NULL,
    [ClienteNome] nvarchar(200) NULL,
    [SetorId] int NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [TotalServicos] decimal(18,4) NOT NULL,
    [TotalExtras] decimal(18,4) NOT NULL,
    [TotalProposta] decimal(18,4) NOT NULL,
    [AnoReferencia] int NOT NULL,
    [UnidadesViagem] int NOT NULL,
    [TotalViagem] decimal(18,4) NOT NULL,
    [RequerAprovacao] bit NOT NULL,
    [AprovadoPor] nvarchar(180) NULL,
    [AprovadoEm] datetime2 NULL,
    [CriadoPor] nvarchar(180) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    [RequestJson] nvarchar(max) NOT NULL,
    [ResponseJson] nvarchar(max) NOT NULL,
    [SnapshotParametrosJson] nvarchar(max) NOT NULL,
    [ViagemRequestJson] nvarchar(max) NULL,
    [ViagemResponseJson] nvarchar(max) NULL,
    CONSTRAINT [PK_OrcamentosServicos] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ParametrosComerciaisServicos] (
    [Id] int NOT NULL,
    [AdmComPercentual] decimal(18,4) NOT NULL,
    [ImpostoPatrimonio] decimal(18,4) NOT NULL,
    [ImpostoSolAdm] decimal(18,4) NOT NULL,
    [FatorPorteAte1000] decimal(18,4) NOT NULL,
    [FatorPorteAte3000] decimal(18,4) NOT NULL,
    [FatorPorteAcima3000] decimal(18,4) NOT NULL,
    [TetoDenominadorV1] decimal(18,4) NOT NULL,
    [MargemDesespero] decimal(18,4) NOT NULL,
    [MargemMinimo] decimal(18,4) NOT NULL,
    [MargemPadrao] decimal(18,4) NOT NULL,
    [MargemDesejavel] decimal(18,4) NOT NULL,
    [MargemAlta] decimal(18,4) NOT NULL,
    [MargemExcelente] decimal(18,4) NOT NULL,
    [MargemTop] decimal(18,4) NOT NULL,
    [Trimestre1] decimal(18,4) NOT NULL,
    [Trimestre2] decimal(18,4) NOT NULL,
    [Trimestre3] decimal(18,4) NOT NULL,
    [Trimestre4] decimal(18,4) NOT NULL,
    [AdicPremium] decimal(18,4) NOT NULL,
    [AdicPadrao] decimal(18,4) NOT NULL,
    [AdicLowCost] decimal(18,4) NOT NULL,
    [PrazoAte30] decimal(18,4) NOT NULL,
    [PrazoAte60] decimal(18,4) NOT NULL,
    [PrazoAte90] decimal(18,4) NOT NULL,
    [PrazoMais120] decimal(18,4) NOT NULL,
    [PisoInv] decimal(18,4) NOT NULL,
    [PisoCtb] decimal(18,4) NOT NULL,
    [PisoInvCtb] decimal(18,4) NOT NULL,
    [PisoAval] decimal(18,4) NOT NULL,
    [MinimoItensContabil] int NOT NULL,
    [LimiarConsultoriaItens] int NOT NULL,
    [AuxiliaresPorSupervisor] int NOT NULL,
    [PctCampoPleno] decimal(18,4) NOT NULL,
    [PctCampoJunior] decimal(18,4) NOT NULL,
    [HorasGerenteInvRemoto] decimal(18,4) NOT NULL,
    [HorasCoordInvRemoto] decimal(18,4) NOT NULL,
    [PctCtbSenior] decimal(18,4) NOT NULL,
    [PctCtbPleno] decimal(18,4) NOT NULL,
    [PctCtbJunior] decimal(18,4) NOT NULL,
    [PctCtbGestao] decimal(18,4) NOT NULL,
    [PctAvalEngenheiro] decimal(18,4) NOT NULL,
    [PctAvalAuxiliar] decimal(18,4) NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_ParametrosComerciaisServicos] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ParametrosGerais] (
    [Id] int NOT NULL,
    [ProdutividadePadrao] int NOT NULL,
    [PassageirosPorCarro] int NOT NULL,
    [SomaImpostos] bit NOT NULL,
    [AliquotaImpostos] decimal(18,4) NOT NULL,
    [FdsComoPlanilhaOriginal] bit NOT NULL,
    [UsarPassagemAntecedencia] bit NOT NULL,
    [DiasAntecedenciaPassagem] int NOT NULL,
    [CustoKmCarro] decimal(18,4) NOT NULL,
    [TarifaOnibusKm] decimal(18,4) NOT NULL,
    [CidadeOrigem] nvarchar(120) NOT NULL,
    [UfOrigem] nvarchar(4) NOT NULL,
    [BasesSemHospedagem] nvarchar(500) NOT NULL,
    [RaioSemHospedagemKm] int NOT NULL,
    [RaioProximidadeKm] int NOT NULL,
    [TempoTrocaLocalHoras] decimal(18,4) NOT NULL,
    [JornadaHoras] decimal(18,4) NOT NULL,
    [CustoTrocaLocal] decimal(18,4) NOT NULL,
    [SalarioTecnico] decimal(18,4) NOT NULL,
    [FatorEncargos] decimal(18,4) NOT NULL,
    [DiasUteisMes] int NOT NULL,
    [ImpostosVenda] decimal(18,4) NOT NULL,
    [AdmComVenda] decimal(18,4) NOT NULL,
    [LucroVenda] decimal(18,4) NOT NULL,
    [FonteParametros] nvarchar(200) NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_ParametrosGerais] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ParametrosRegionais] (
    [Id] int NOT NULL IDENTITY,
    [Codigo] nvarchar(60) NOT NULL,
    [Tipo] nvarchar(20) NOT NULL,
    [Regiao] nvarchar(40) NOT NULL,
    [Estado] nvarchar(60) NOT NULL,
    [Uf] nvarchar(4) NOT NULL,
    [HospedagemDiariaDuplo] decimal(18,4) NOT NULL,
    [AlimentacaoDiariaTecnico] decimal(18,4) NOT NULL,
    [LocacaoCarroDiaria] decimal(18,4) NOT NULL,
    [LocomocaoDiaria] decimal(18,4) NOT NULL,
    [LocomocaoUnico] decimal(18,4) NOT NULL,
    [UsaAereo] bit NOT NULL,
    [PassagemAerea] decimal(18,4) NOT NULL,
    [PassagemAereaAntecedencia] decimal(18,4) NOT NULL,
    [PercentualOutros] decimal(18,4) NOT NULL,
    [TrabalhaFimDeSemana] bit NOT NULL,
    CONSTRAINT [PK_ParametrosRegionais] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ParametrosViagemV2] (
    [Id] int NOT NULL,
    [BaseCidade] nvarchar(120) NOT NULL,
    [BaseUf] nvarchar(4) NOT NULL,
    [BaseLat] float NOT NULL,
    [BaseLon] float NOT NULL,
    [PassageirosPorCarro] int NOT NULL,
    [RaioBateVoltaKm] int NOT NULL,
    [RaioCarroBaseKm] int NOT NULL,
    [RaioPoloKm] int NOT NULL,
    [AlimentacaoBateVolta] decimal(18,4) NOT NULL,
    [AlimentacaoPernoite] decimal(18,4) NOT NULL,
    [CustoKmTaxaUnica] decimal(18,4) NOT NULL,
    [LocomocaoDiariaSemCarro] decimal(18,4) NOT NULL,
    [TarifaOnibusKm] decimal(18,4) NOT NULL,
    [PercentualOutros] decimal(18,4) NOT NULL,
    [HorasTrocaLocal] decimal(18,4) NOT NULL,
    [CustoTrocaLocalSemCarro] decimal(18,4) NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_ParametrosViagemV2] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [PesquisasCache] (
    [Id] int NOT NULL IDENTITY,
    [Chave] nvarchar(250) NOT NULL,
    [Json] nvarchar(max) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_PesquisasCache] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [ProjetosCompras] (
    [Id] uniqueidentifier NOT NULL,
    [OrcamentoServicoId] uniqueidentifier NULL,
    [CodigoProjeto] nvarchar(60) NULL,
    [CrmDealId] nvarchar(80) NULL,
    [Titulo] nvarchar(200) NOT NULL,
    [ClienteNome] nvarchar(200) NOT NULL,
    [ClienteCnpj] nvarchar(24) NULL,
    [Status] nvarchar(30) NOT NULL,
    [BudgetAereo] decimal(18,4) NOT NULL,
    [BudgetHospedagem] decimal(18,4) NOT NULL,
    [BudgetVeiculoCombustivel] decimal(18,4) NOT NULL,
    [BudgetAlimentacao] decimal(18,4) NOT NULL,
    [BudgetPlacasInsumos] decimal(18,4) NOT NULL,
    [BudgetOutros] decimal(18,4) NOT NULL,
    [CriadoPor] nvarchar(180) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_ProjetosCompras] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [RequisicoesCompraLogistica] (
    [Id] uniqueidentifier NOT NULL,
    [AlocacaoLogisticaId] uniqueidentifier NOT NULL,
    [ProjetoCompraId] uniqueidentifier NULL,
    [LancamentoCompraId] uniqueidentifier NULL,
    [Categoria] nvarchar(40) NOT NULL,
    [Descricao] nvarchar(260) NOT NULL,
    [Quantidade] int NOT NULL,
    [ValorEstimado] decimal(18,4) NOT NULL,
    [DataNecessidade] datetime2 NOT NULL,
    [Status] nvarchar(30) NOT NULL,
    [Observacao] nvarchar(400) NULL,
    [CriadoPor] nvarchar(180) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_RequisicoesCompraLogistica] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [TecnicosLogistica] (
    [Id] uniqueidentifier NOT NULL,
    [Nome] nvarchar(140) NOT NULL,
    [Cargo] nvarchar(80) NOT NULL,
    [Especialidade] nvarchar(100) NOT NULL,
    [BaseCidade] nvarchar(120) NOT NULL,
    [BaseUf] nvarchar(4) NOT NULL,
    [Ativo] bit NOT NULL,
    [CustoDiarioEstimado] decimal(18,4) NOT NULL,
    [Observacoes] nvarchar(400) NULL,
    [CriadoEm] datetime2 NOT NULL,
    [AtualizadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_TecnicosLogistica] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [UsosIa] (
    [Id] int NOT NULL IDENTITY,
    [Data] datetime2 NOT NULL,
    [Tipo] nvarchar(40) NOT NULL,
    [Descricao] nvarchar(max) NOT NULL,
    [Modelo] nvarchar(80) NOT NULL,
    [TokensEntrada] bigint NOT NULL,
    [TokensSaida] bigint NOT NULL,
    [BuscasWeb] bigint NOT NULL,
    [CustoUsd] decimal(18,4) NOT NULL,
    [Sucesso] bit NOT NULL,
    [Erro] nvarchar(max) NULL,
    CONSTRAINT [PK_UsosIa] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Usuarios] (
    [Id] uniqueidentifier NOT NULL,
    [Nome] nvarchar(120) NOT NULL,
    [Email] nvarchar(180) NOT NULL,
    [SenhaHash] nvarchar(400) NOT NULL,
    [Perfil] nvarchar(30) NOT NULL,
    [Ativo] bit NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    [UltimoAcessoEm] datetime2 NULL,
    CONSTRAINT [PK_Usuarios] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [AlocacoesLogisticaMembros] (
    [Id] uniqueidentifier NOT NULL,
    [AlocacaoLogisticaId] uniqueidentifier NOT NULL,
    [TecnicoLogisticaId] uniqueidentifier NOT NULL,
    [FuncaoNaEquipe] nvarchar(80) NULL,
    CONSTRAINT [PK_AlocacoesLogisticaMembros] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AlocacoesLogisticaMembros_AlocacoesLogistica_AlocacaoLogisticaId] FOREIGN KEY ([AlocacaoLogisticaId]) REFERENCES [AlocacoesLogistica] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [LancamentosCompras] (
    [Id] uniqueidentifier NOT NULL,
    [ProjetoCompraId] uniqueidentifier NOT NULL,
    [Categoria] nvarchar(40) NOT NULL,
    [DataDespesa] datetime2 NOT NULL,
    [Descricao] nvarchar(240) NOT NULL,
    [Fornecedor] nvarchar(160) NULL,
    [Valor] decimal(18,4) NOT NULL,
    [NumeroNfOuRecibo] nvarchar(80) NULL,
    [Observacao] nvarchar(400) NULL,
    [JustificativaEstouro] nvarchar(400) NULL,
    [Origem] nvarchar(40) NOT NULL,
    [IdExterno] nvarchar(120) NULL,
    [LancadoPor] nvarchar(180) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_LancamentosCompras] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_LancamentosCompras_ProjetosCompras_ProjetoCompraId] FOREIGN KEY ([ProjetoCompraId]) REFERENCES [ProjetosCompras] ([Id]) ON DELETE CASCADE
);
GO


CREATE INDEX [IX_AlocacoesLogistica_OrcamentoOrigemId] ON [AlocacoesLogistica] ([OrcamentoOrigemId]);
GO


CREATE INDEX [IX_AlocacoesLogistica_ProjetoCompraId] ON [AlocacoesLogistica] ([ProjetoCompraId]);
GO


CREATE INDEX [IX_AlocacoesLogistica_Status] ON [AlocacoesLogistica] ([Status]);
GO


CREATE UNIQUE INDEX [IX_AlocacoesLogisticaMembros_AlocacaoLogisticaId_TecnicoLogisticaId] ON [AlocacoesLogisticaMembros] ([AlocacaoLogisticaId], [TecnicoLogisticaId]);
GO


CREATE INDEX [IX_AuditoriaLogs_CriadoEm] ON [AuditoriaLogs] ([CriadoEm]);
GO


CREATE UNIQUE INDEX [IX_CargosMdo_Codigo] ON [CargosMdo] ([Codigo]);
GO


CREATE UNIQUE INDEX [IX_CatalogoCivil_Codigo] ON [CatalogoCivil] ([Codigo]);
GO


CREATE UNIQUE INDEX [IX_CatalogoPlacas_Codigo] ON [CatalogoPlacas] ([Codigo]);
GO


CREATE INDEX [IX_Estimativas_CriadoEm] ON [Estimativas] ([CriadoEm]);
GO


CREATE INDEX [IX_LancamentosCompras_DataDespesa] ON [LancamentosCompras] ([DataDespesa]);
GO


CREATE INDEX [IX_LancamentosCompras_ProjetoCompraId_IdExterno] ON [LancamentosCompras] ([ProjetoCompraId], [IdExterno]);
GO


CREATE UNIQUE INDEX [IX_MatrizesSetorPorte_SetorId_OrdemFaixa] ON [MatrizesSetorPorte] ([SetorId], [OrdemFaixa]);
GO


CREATE INDEX [IX_OAuthCodigos_ExpiraEm] ON [OAuthCodigos] ([ExpiraEm]);
GO


CREATE INDEX [IX_OAuthCodigos_UsuarioId] ON [OAuthCodigos] ([UsuarioId]);
GO


CREATE INDEX [IX_OAuthRefreshTokens_ExpiraEm] ON [OAuthRefreshTokens] ([ExpiraEm]);
GO


CREATE INDEX [IX_OAuthRefreshTokens_UsuarioId] ON [OAuthRefreshTokens] ([UsuarioId]);
GO


CREATE INDEX [IX_OrcamentosServicos_AnoReferencia] ON [OrcamentosServicos] ([AnoReferencia]);
GO


CREATE INDEX [IX_OrcamentosServicos_ClienteCnpj] ON [OrcamentosServicos] ([ClienteCnpj]);
GO


CREATE INDEX [IX_OrcamentosServicos_CriadoEm] ON [OrcamentosServicos] ([CriadoEm]);
GO


CREATE INDEX [IX_OrcamentosServicos_Status] ON [OrcamentosServicos] ([Status]);
GO


CREATE UNIQUE INDEX [IX_ParametrosRegionais_Codigo] ON [ParametrosRegionais] ([Codigo]);
GO


CREATE INDEX [IX_PesquisasCache_Chave] ON [PesquisasCache] ([Chave]);
GO


CREATE INDEX [IX_ProjetosCompras_CodigoProjeto] ON [ProjetosCompras] ([CodigoProjeto]);
GO


CREATE INDEX [IX_ProjetosCompras_CriadoEm] ON [ProjetosCompras] ([CriadoEm]);
GO


CREATE INDEX [IX_ProjetosCompras_OrcamentoServicoId] ON [ProjetosCompras] ([OrcamentoServicoId]);
GO


CREATE INDEX [IX_RequisicoesCompraLogistica_AlocacaoLogisticaId] ON [RequisicoesCompraLogistica] ([AlocacaoLogisticaId]);
GO


CREATE INDEX [IX_RequisicoesCompraLogistica_Status] ON [RequisicoesCompraLogistica] ([Status]);
GO


CREATE UNIQUE INDEX [IX_Usuarios_Email] ON [Usuarios] ([Email]);
GO


