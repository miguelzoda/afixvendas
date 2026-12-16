-- Script incremental idempotente para bases SQL Server já existentes antes da entrega de Logística & Operações.
-- Seguro para reexecução em bancos que já possuem parte ou todas as tabelas/índices.

IF OBJECT_ID(N'[dbo].[TecnicosLogistica]', N'U') IS NULL
BEGIN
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
END;
GO

IF OBJECT_ID(N'[dbo].[AlocacoesLogistica]', N'U') IS NULL
BEGIN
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
END;
GO

IF COL_LENGTH(N'dbo.AlocacoesLogistica', N'OrcamentoOrigemId') IS NULL
BEGIN
    ALTER TABLE [AlocacoesLogistica] ADD [OrcamentoOrigemId] uniqueidentifier NULL;
END;
GO

IF OBJECT_ID(N'[dbo].[AlocacoesLogisticaMembros]', N'U') IS NULL
BEGIN
    CREATE TABLE [AlocacoesLogisticaMembros] (
        [Id] uniqueidentifier NOT NULL,
        [AlocacaoLogisticaId] uniqueidentifier NOT NULL,
        [TecnicoLogisticaId] uniqueidentifier NOT NULL,
        [FuncaoNaEquipe] nvarchar(80) NULL,
        CONSTRAINT [PK_AlocacoesLogisticaMembros] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AlocacoesLogisticaMembros_AlocacoesLogistica_AlocacaoLogisticaId] FOREIGN KEY ([AlocacaoLogisticaId]) REFERENCES [AlocacoesLogistica] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF OBJECT_ID(N'[dbo].[RequisicoesCompraLogistica]', N'U') IS NULL
BEGIN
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
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AlocacoesLogistica_OrcamentoOrigemId' AND object_id = OBJECT_ID(N'dbo.AlocacoesLogistica'))
    CREATE INDEX [IX_AlocacoesLogistica_OrcamentoOrigemId] ON [AlocacoesLogistica] ([OrcamentoOrigemId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AlocacoesLogistica_ProjetoCompraId' AND object_id = OBJECT_ID(N'dbo.AlocacoesLogistica'))
    CREATE INDEX [IX_AlocacoesLogistica_ProjetoCompraId] ON [AlocacoesLogistica] ([ProjetoCompraId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AlocacoesLogistica_Status' AND object_id = OBJECT_ID(N'dbo.AlocacoesLogistica'))
    CREATE INDEX [IX_AlocacoesLogistica_Status] ON [AlocacoesLogistica] ([Status]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AlocacoesLogisticaMembros_AlocacaoLogisticaId_TecnicoLogisticaId' AND object_id = OBJECT_ID(N'dbo.AlocacoesLogisticaMembros'))
    CREATE UNIQUE INDEX [IX_AlocacoesLogisticaMembros_AlocacaoLogisticaId_TecnicoLogisticaId] ON [AlocacoesLogisticaMembros] ([AlocacaoLogisticaId], [TecnicoLogisticaId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RequisicoesCompraLogistica_AlocacaoLogisticaId' AND object_id = OBJECT_ID(N'dbo.RequisicoesCompraLogistica'))
    CREATE INDEX [IX_RequisicoesCompraLogistica_AlocacaoLogisticaId] ON [RequisicoesCompraLogistica] ([AlocacaoLogisticaId]);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RequisicoesCompraLogistica_Status' AND object_id = OBJECT_ID(N'dbo.RequisicoesCompraLogistica'))
    CREATE INDEX [IX_RequisicoesCompraLogistica_Status] ON [RequisicoesCompraLogistica] ([Status]);
GO
