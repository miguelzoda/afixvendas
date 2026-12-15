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


CREATE TABLE [PesquisasCache] (
    [Id] int NOT NULL IDENTITY,
    [Chave] nvarchar(250) NOT NULL,
    [Json] nvarchar(max) NOT NULL,
    [CriadoEm] datetime2 NOT NULL,
    CONSTRAINT [PK_PesquisasCache] PRIMARY KEY ([Id])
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


CREATE INDEX [IX_AuditoriaLogs_CriadoEm] ON [AuditoriaLogs] ([CriadoEm]);
GO


CREATE INDEX [IX_Estimativas_CriadoEm] ON [Estimativas] ([CriadoEm]);
GO


CREATE UNIQUE INDEX [IX_ParametrosRegionais_Codigo] ON [ParametrosRegionais] ([Codigo]);
GO


CREATE INDEX [IX_PesquisasCache_Chave] ON [PesquisasCache] ([Chave]);
GO


CREATE UNIQUE INDEX [IX_Usuarios_Email] ON [Usuarios] ([Email]);
GO


