using System.Reflection;
using System.Text.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Domain.Operacoes;
using CalculoDespesas.Domain.Mcp;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CalculoDespesas.Infrastructure.Data;

public class EstimativaSalva
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Titulo { get; set; } = "";
    public ModoCalculo Modo { get; set; }
    public int QtdeUnidades { get; set; }
    public decimal? TotalPadrao { get; set; }
    public decimal? TotalOtimizado { get; set; }
    public string RequestJson { get; set; } = "";
    public string ResponseJson { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public class PesquisaCache
{
    public int Id { get; set; }
    public string Chave { get; set; } = "";
    public string Json { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public class ImportacaoPlanilha
{
    public int Id { get; set; }
    public string Arquivo { get; set; } = "";
    public int Regionais { get; set; }
    public string Resumo { get; set; } = "";
    public DateTime ImportadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Configurações do sistema guardadas no banco local (ex.: chave da pesquisa online).</summary>
public class Configuracao
{
    public string Chave { get; set; } = "";
    public string Valor { get; set; } = "";
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Uma chamada à IA (pesquisa de preços ou teste): tokens, buscas e custo estimado.</summary>
public class UsoIa
{
    public int Id { get; set; }
    public DateTime Data { get; set; } = DateTime.UtcNow;
    public string Tipo { get; set; } = "Pesquisa";
    public string Descricao { get; set; } = "";
    public string Modelo { get; set; } = "";
    public long TokensEntrada { get; set; }
    public long TokensSaida { get; set; }
    public long BuscasWeb { get; set; }
    public decimal CustoUsd { get; set; }
    public bool Sucesso { get; set; }
    public string? Erro { get; set; }
}

/// <summary>Projeto de inventário de estoque salvo (entrada + resultado em JSON).</summary>
public class InventarioSalvo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Titulo { get; set; } = "";
    public string Cliente { get; set; } = "";
    public int Skus { get; set; }
    public int Dias { get; set; }
    public int Inventariantes { get; set; }
    public decimal PrecoCliente { get; set; }
    public bool PendenteAnalise { get; set; }
    public string RequestJson { get; set; } = "";
    public string ResponseJson { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public enum StatusOrcamentoServico
{
    Rascunho,
    AguardandoAprovacao,
    Aprovado,
    EnviadoCompras,
}

/// <summary>Orçamento de Ativo Imobilizado (Serviços) com snapshot imutável dos parâmetros da data.</summary>
public class OrcamentoServico
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? OrcamentoOrigemId { get; set; }
    public int Revisao { get; set; } = 1;
    public string Titulo { get; set; } = "";
    public string? ClienteCnpj { get; set; }
    public string? ClienteNome { get; set; }
    public int SetorId { get; set; } = 3;
    public StatusOrcamentoServico Status { get; set; } = StatusOrcamentoServico.Rascunho;
    public decimal TotalServicos { get; set; }
    public decimal TotalExtras { get; set; }
    public decimal TotalProposta { get; set; }
    public int AnoReferencia { get; set; } = DateTime.UtcNow.Year;
    public int UnidadesViagem { get; set; }
    public decimal TotalViagem { get; set; }
    public bool RequerAprovacao { get; set; }
    public string? AprovadoPor { get; set; }
    public DateTime? AprovadoEm { get; set; }
    public string CriadoPor { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
    public string RequestJson { get; set; } = "";
    public string ResponseJson { get; set; } = "";
    public string SnapshotParametrosJson { get; set; } = "";
    public string? ViagemRequestJson { get; set; }
    public string? ViagemResponseJson { get; set; }
}

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ParametroRegional> ParametrosRegionais => Set<ParametroRegional>();
    public DbSet<ParametrosGerais> ParametrosGerais => Set<ParametrosGerais>();
    public DbSet<EstimativaSalva> Estimativas => Set<EstimativaSalva>();
    public DbSet<PesquisaCache> PesquisasCache => Set<PesquisaCache>();
    public DbSet<ImportacaoPlanilha> Importacoes => Set<ImportacaoPlanilha>();
    public DbSet<Configuracao> Configuracoes => Set<Configuracao>();
    public DbSet<InventarioSalvo> Inventarios => Set<InventarioSalvo>();
    public DbSet<UsoIa> UsosIa => Set<UsoIa>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<AuditoriaLog> AuditoriaLogs => Set<AuditoriaLog>();

    // Fase 1 — Ativo Imobilizado (Serviços)
    public DbSet<CargoMdo> CargosMdo => Set<CargoMdo>();
    public DbSet<MatrizSetorPorte> MatrizesSetorPorte => Set<MatrizSetorPorte>();
    public DbSet<ParametrosComerciaisServicos> ParametrosComerciaisServicos => Set<ParametrosComerciaisServicos>();
    public DbSet<ItemCatalogoPlaca> CatalogoPlacas => Set<ItemCatalogoPlaca>();
    public DbSet<ItemCatalogoCivil> CatalogoCivil => Set<ItemCatalogoCivil>();
    public DbSet<OrcamentoServico> OrcamentosServicos => Set<OrcamentoServico>();
    public DbSet<ParametrosViagemV2> ParametrosViagemV2 => Set<ParametrosViagemV2>();

    // Fase 4 — Central de Compras
    public DbSet<ProjetoCompra> ProjetosCompras => Set<ProjetoCompra>();
    public DbSet<LancamentoCompra> LancamentosCompras => Set<LancamentoCompra>();

    // Fase 5 — OAuth 2.1 / MCP Server
    public DbSet<OAuthCliente> OAuthClientes => Set<OAuthCliente>();
    public DbSet<OAuthCodigoAutorizacao> OAuthCodigos => Set<OAuthCodigoAutorizacao>();
    public DbSet<OAuthRefreshToken> OAuthRefreshTokens => Set<OAuthRefreshToken>();

    // Fase 6 — Logística & Operações
    public DbSet<TecnicoLogistica> TecnicosLogistica => Set<TecnicoLogistica>();
    public DbSet<AlocacaoLogistica> AlocacoesLogistica => Set<AlocacaoLogistica>();
    public DbSet<AlocacaoLogisticaMembro> AlocacoesLogisticaMembros => Set<AlocacaoLogisticaMembro>();
    public DbSet<RequisicaoCompraLogistica> RequisicoesCompraLogistica => Set<RequisicaoCompraLogistica>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Configuracao>(e =>
        {
            e.HasKey(c => c.Chave);
            e.Property(c => c.Chave).HasMaxLength(120);
        });

        b.Entity<ParametroRegional>(e =>
        {
            e.Property(p => p.Codigo).HasMaxLength(60);
            e.Property(p => p.Tipo).HasMaxLength(20);
            e.Property(p => p.Regiao).HasMaxLength(40);
            e.Property(p => p.Estado).HasMaxLength(60);
            e.Property(p => p.Uf).HasMaxLength(4);
            e.HasIndex(p => p.Codigo).IsUnique();
        });

        b.Entity<ParametrosGerais>(e =>
        {
            e.Property(p => p.Id).ValueGeneratedNever();
            e.Property(p => p.CidadeOrigem).HasMaxLength(120);
            e.Property(p => p.UfOrigem).HasMaxLength(4);
            e.Property(p => p.BasesSemHospedagem).HasMaxLength(500);
            e.Property(p => p.FonteParametros).HasMaxLength(200);
        });

        b.Entity<PesquisaCache>(e =>
        {
            e.Property(p => p.Chave).HasMaxLength(250);
            e.HasIndex(p => p.Chave);
        });

        b.Entity<EstimativaSalva>(e =>
        {
            e.Property(p => p.Titulo).HasMaxLength(200);
            e.HasIndex(p => p.CriadoEm);
        });

        b.Entity<ImportacaoPlanilha>(e => e.Property(p => p.Arquivo).HasMaxLength(260));
        b.Entity<UsoIa>(e =>
        {
            e.Property(u => u.Tipo).HasMaxLength(40);
            e.Property(u => u.Modelo).HasMaxLength(80);
        });
        b.Entity<InventarioSalvo>(e =>
        {
            e.Property(i => i.Titulo).HasMaxLength(200);
            e.Property(i => i.Cliente).HasMaxLength(200);
        });

        b.Entity<Usuario>(e =>
        {
            e.Property(u => u.Nome).HasMaxLength(120);
            e.Property(u => u.Email).HasMaxLength(180);
            e.Property(u => u.SenhaHash).HasMaxLength(400);
            e.Property(u => u.Perfil).HasConversion<string>().HasMaxLength(30);
            e.HasIndex(u => u.Email).IsUnique();
        });

        b.Entity<AuditoriaLog>(e =>
        {
            e.Property(a => a.UsuarioEmail).HasMaxLength(180);
            e.Property(a => a.Perfil).HasMaxLength(30);
            e.Property(a => a.Acao).HasMaxLength(80);
            e.Property(a => a.Entidade).HasMaxLength(80);
            e.HasIndex(a => a.CriadoEm);
        });

        b.Entity<CargoMdo>(e =>
        {
            e.Property(c => c.Codigo).HasMaxLength(40);
            e.Property(c => c.Nome).HasMaxLength(120);
            e.Property(c => c.Grupo).HasMaxLength(30);
            e.HasIndex(c => c.Codigo).IsUnique();
        });

        b.Entity<MatrizSetorPorte>(e =>
        {
            e.Property(m => m.SetorNome).HasMaxLength(120);
            e.Property(m => m.FaixaDescricao).HasMaxLength(80);
            e.HasIndex(m => new { m.SetorId, m.OrdemFaixa }).IsUnique();
        });

        b.Entity<ParametrosComerciaisServicos>(e => e.Property(p => p.Id).ValueGeneratedNever());
        b.Entity<ParametrosViagemV2>(e =>
        {
            e.Property(p => p.Id).ValueGeneratedNever();
            e.Property(p => p.BaseCidade).HasMaxLength(120);
            e.Property(p => p.BaseUf).HasMaxLength(4);
        });

        b.Entity<ItemCatalogoPlaca>(e =>
        {
            e.Property(p => p.Codigo).HasMaxLength(40);
            e.Property(p => p.Nome).HasMaxLength(160);
            e.Property(p => p.Fornecedor).HasMaxLength(80);
            e.Property(p => p.Unidade).HasMaxLength(20);
            e.HasIndex(p => p.Codigo).IsUnique();
        });

        b.Entity<ItemCatalogoCivil>(e =>
        {
            e.Property(c => c.Codigo).HasMaxLength(40);
            e.Property(c => c.Nome).HasMaxLength(160);
            e.Property(c => c.Categoria).HasMaxLength(60);
            e.HasIndex(c => c.Codigo).IsUnique();
        });

        b.Entity<OrcamentoServico>(e =>
        {
            e.Property(o => o.Titulo).HasMaxLength(200);
            e.Property(o => o.ClienteCnpj).HasMaxLength(24);
            e.Property(o => o.ClienteNome).HasMaxLength(200);
            e.Property(o => o.Status).HasConversion<string>().HasMaxLength(30);
            e.Property(o => o.AprovadoPor).HasMaxLength(180);
            e.Property(o => o.CriadoPor).HasMaxLength(180);
            e.HasIndex(o => o.CriadoEm);
            e.HasIndex(o => o.Status);
            e.HasIndex(o => o.ClienteCnpj);
            e.HasIndex(o => o.AnoReferencia);
        });

        b.Entity<ProjetoCompra>(e =>
        {
            e.Property(p => p.Titulo).HasMaxLength(200);
            e.Property(p => p.ClienteNome).HasMaxLength(200);
            e.Property(p => p.ClienteCnpj).HasMaxLength(24);
            e.Property(p => p.CodigoProjeto).HasMaxLength(60);
            e.Property(p => p.CrmDealId).HasMaxLength(80);
            e.Property(p => p.CriadoPor).HasMaxLength(180);
            e.Property(p => p.Status).HasConversion<string>().HasMaxLength(30);
            e.HasIndex(p => p.CodigoProjeto);
            e.HasIndex(p => p.OrcamentoServicoId);
            e.HasIndex(p => p.CriadoEm);
            e.HasMany(p => p.Lancamentos)
                .WithOne()
                .HasForeignKey(l => l.ProjetoCompraId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<LancamentoCompra>(e =>
        {
            e.Property(l => l.Categoria).HasConversion<string>().HasMaxLength(40);
            e.Property(l => l.Origem).HasConversion<string>().HasMaxLength(40);
            e.Property(l => l.Descricao).HasMaxLength(240);
            e.Property(l => l.Fornecedor).HasMaxLength(160);
            e.Property(l => l.NumeroNfOuRecibo).HasMaxLength(80);
            e.Property(l => l.Observacao).HasMaxLength(400);
            e.Property(l => l.JustificativaEstouro).HasMaxLength(400);
            e.Property(l => l.IdExterno).HasMaxLength(120);
            e.Property(l => l.LancadoPor).HasMaxLength(180);
            e.HasIndex(l => new { l.ProjetoCompraId, l.IdExterno });
            e.HasIndex(l => l.DataDespesa);
        });

        b.Entity<OAuthCliente>(e =>
        {
            e.HasKey(c => c.ClientId);
            e.Property(c => c.ClientId).HasMaxLength(80);
            e.Property(c => c.ClientName).HasMaxLength(160);
            e.Property(c => c.RedirectUrisJson).HasMaxLength(1000);
            e.Property(c => c.TokenEndpointAuthMethod).HasMaxLength(40);
        });

        b.Entity<OAuthCodigoAutorizacao>(e =>
        {
            e.HasKey(c => c.CodeHash);
            e.Property(c => c.CodeHash).HasMaxLength(64);
            e.Property(c => c.ClientId).HasMaxLength(80);
            e.Property(c => c.RedirectUri).HasMaxLength(500);
            e.Property(c => c.CodeChallenge).HasMaxLength(128);
            e.Property(c => c.Scope).HasMaxLength(200);
            e.HasIndex(c => c.UsuarioId);
            e.HasIndex(c => c.ExpiraEm);
        });

        b.Entity<OAuthRefreshToken>(e =>
        {
            e.HasKey(t => t.TokenHash);
            e.Property(t => t.TokenHash).HasMaxLength(64);
            e.Property(t => t.ClientId).HasMaxLength(80);
            e.Property(t => t.Scope).HasMaxLength(200);
            e.HasIndex(t => t.UsuarioId);
            e.HasIndex(t => t.ExpiraEm);
        });

        b.Entity<TecnicoLogistica>(e =>
        {
            e.Property(t => t.Nome).HasMaxLength(140);
            e.Property(t => t.Cargo).HasMaxLength(80);
            e.Property(t => t.Especialidade).HasMaxLength(100);
            e.Property(t => t.BaseCidade).HasMaxLength(120);
            e.Property(t => t.BaseUf).HasMaxLength(4);
            e.Property(t => t.Observacoes).HasMaxLength(400);
        });

        b.Entity<AlocacaoLogistica>(e =>
        {
            e.Property(a => a.CodigoProjeto).HasMaxLength(60);
            e.Property(a => a.TituloProjeto).HasMaxLength(200);
            e.Property(a => a.ClienteNome).HasMaxLength(200);
            e.Property(a => a.Atividade).HasMaxLength(100);
            e.Property(a => a.Cidade).HasMaxLength(120);
            e.Property(a => a.Uf).HasMaxLength(4);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(30);
            e.Property(a => a.Observacoes).HasMaxLength(500);
            e.Property(a => a.CriadoPor).HasMaxLength(180);
            e.HasIndex(a => a.OrcamentoOrigemId);
            e.HasIndex(a => a.ProjetoCompraId);
            e.HasIndex(a => a.Status);
            e.HasMany(a => a.Membros).WithOne().HasForeignKey(m => m.AlocacaoLogisticaId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AlocacaoLogisticaMembro>(e =>
        {
            e.Property(m => m.FuncaoNaEquipe).HasMaxLength(80);
            e.HasIndex(m => new { m.AlocacaoLogisticaId, m.TecnicoLogisticaId }).IsUnique();
        });

        b.Entity<RequisicaoCompraLogistica>(e =>
        {
            e.Property(r => r.Categoria).HasConversion<string>().HasMaxLength(40);
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(30);
            e.Property(r => r.Descricao).HasMaxLength(260);
            e.Property(r => r.Observacao).HasMaxLength(400);
            e.Property(r => r.CriadoPor).HasMaxLength(180);
            e.HasIndex(r => r.AlocacaoLogisticaId);
            e.HasIndex(r => r.Status);
        });

        var isSqlite = Database.IsSqlite();
        foreach (var entityType in b.Model.GetEntityTypes())
        {
            foreach (var prop in entityType.GetProperties())
            {
                if (prop.ClrType == typeof(decimal))
                {
                    if (isSqlite) prop.SetValueConverter(new ValueConverter<decimal, double>(v => (double)v, v => (decimal)v));
                    else
                    {
                        prop.SetPrecision(18);
                        prop.SetScale(4);
                    }
                }
                else if (prop.ClrType == typeof(decimal?))
                {
                    if (isSqlite) prop.SetValueConverter(new ValueConverter<decimal?, double?>(v => v.HasValue ? (double)v.Value : null, v => v.HasValue ? (decimal)v.Value : null));
                    else
                    {
                        prop.SetPrecision(18);
                        prop.SetScale(4);
                    }
                }
            }
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<DateTime>().HaveConversion<UtcConverter>();
    }

    private class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    public async Task GarantirSeedAsync(string? adminEmail = null, string? adminSenhaHash = null)
    {
        if (Database.IsSqlServer())
        {
            if ((await Database.GetPendingMigrationsAsync()).Any())
                await Database.MigrateAsync();
            else
                await Database.EnsureCreatedAsync();
        }
        else
        {
            await Database.EnsureCreatedAsync();
            if (Database.IsSqlite())
                await AtualizarEsquemaAsync();
        }

        if (!await ParametrosRegionais.AnyAsync())
        {
            var asm = Assembly.GetExecutingAssembly();
            var nome = asm.GetManifestResourceNames().Single(n => n.EndsWith("parametros-iniciais.json"));
            await using var s = asm.GetManifestResourceStream(nome)!;
            var seed = await JsonSerializer.DeserializeAsync<SeedFile>(s, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                       ?? throw new InvalidOperationException("Seed inválido");

            ParametrosRegionais.AddRange(seed.Regionais);
            seed.Gerais.Id = 1;
            ParametrosGerais.Add(seed.Gerais);
            await SaveChangesAsync();
        }

        if (!await Usuarios.AnyAsync() && !string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminSenhaHash))
        {
            Usuarios.Add(new Usuario
            {
                Nome = "Administrador AfixCode",
                Email = adminEmail.Trim().ToLowerInvariant(),
                SenhaHash = adminSenhaHash,
                Perfil = PerfilUsuario.Admin,
                Ativo = true,
                CriadoEm = DateTime.UtcNow,
            });
            await SaveChangesAsync();
        }

        // Seed Fase 1 (idempotente)
        if (!await ParametrosComerciaisServicos.AnyAsync())
        {
            ParametrosComerciaisServicos.Add(new ParametrosComerciaisServicos { Id = 1, AtualizadoEm = DateTime.UtcNow });
            await SaveChangesAsync();
        }
        if (!await CargosMdo.AnyAsync())
        {
            CargosMdo.AddRange(ServicosSeedData.Cargos());
            await SaveChangesAsync();
        }
        if (!await MatrizesSetorPorte.AnyAsync())
        {
            MatrizesSetorPorte.AddRange(ServicosSeedData.Matrizes());
            await SaveChangesAsync();
        }
        await ReconciliarCatalogoPlacasAsync();
        if (!await CatalogoCivil.AnyAsync())
        {
            CatalogoCivil.AddRange(ServicosSeedData.Civil());
            await SaveChangesAsync();
        }
        if (!await ParametrosViagemV2.AnyAsync())
        {
            ParametrosViagemV2.Add(new ParametrosViagemV2 { Id = 1, AtualizadoEm = DateTime.UtcNow });
            await SaveChangesAsync();
        }
    }

    /// <summary>Adiciona colunas/tabelas em bancos SQLite criados por versões anteriores.</summary>
    private async Task AtualizarEsquemaAsync()
    {
        var conn = Database.GetDbConnection();
        await conn.OpenAsync();
        var colunas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info('ParametrosGerais')";
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) colunas.Add(r.GetString(1));
        }
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS Configuracoes (Chave TEXT NOT NULL PRIMARY KEY, Valor TEXT NOT NULL, AtualizadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS Inventarios (Id TEXT NOT NULL PRIMARY KEY, Titulo TEXT NOT NULL, Cliente TEXT NOT NULL, " +
            "Skus INTEGER NOT NULL, Dias INTEGER NOT NULL, Inventariantes INTEGER NOT NULL, PrecoCliente REAL NOT NULL, " +
            "PendenteAnalise INTEGER NOT NULL, RequestJson TEXT NOT NULL, ResponseJson TEXT NOT NULL, CriadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS UsosIa (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Data TEXT NOT NULL, Tipo TEXT NOT NULL, " +
            "Descricao TEXT NOT NULL, Modelo TEXT NOT NULL, TokensEntrada INTEGER NOT NULL, TokensSaida INTEGER NOT NULL, " +
            "BuscasWeb INTEGER NOT NULL, CustoUsd REAL NOT NULL, Sucesso INTEGER NOT NULL, Erro TEXT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS Usuarios (Id TEXT NOT NULL PRIMARY KEY, Nome TEXT NOT NULL, Email TEXT NOT NULL UNIQUE, " +
            "SenhaHash TEXT NOT NULL, Perfil TEXT NOT NULL, Ativo INTEGER NOT NULL, CriadoEm TEXT NOT NULL, UltimoAcessoEm TEXT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS AuditoriaLogs (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, UsuarioEmail TEXT NOT NULL, " +
            "Perfil TEXT NOT NULL, Acao TEXT NOT NULL, Entidade TEXT NOT NULL, DetalhesJson TEXT NULL, CriadoEm TEXT NOT NULL);");

        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS CargosMdo (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Codigo TEXT NOT NULL UNIQUE, Nome TEXT NOT NULL, " +
            "Grupo TEXT NOT NULL, SalarioMensal REAL NOT NULL, HorasMes REAL NOT NULL, PercentualEncargos REAL NOT NULL, CustoHoraBaseOverride REAL NULL, Ativo INTEGER NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS MatrizesSetorPorte (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, SetorId INTEGER NOT NULL, SetorNome TEXT NOT NULL, " +
            "OrdemFaixa INTEGER NOT NULL, FaixaDescricao TEXT NOT NULL, ItensMin INTEGER NOT NULL, ItensMax INTEGER NULL, " +
            "ProdFisico INTEGER NOT NULL, ProdContabil INTEGER NOT NULL, ProdAvaliacao INTEGER NOT NULL, ProdReconstituicao INTEGER NOT NULL, " +
            "HorasSaneamento INTEGER NOT NULL, PrazoDias INTEGER NOT NULL, UNIQUE(SetorId, OrdemFaixa));");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS ParametrosComerciaisServicos (Id INTEGER NOT NULL PRIMARY KEY, AdmComPercentual REAL NOT NULL, " +
            "ImpostoPatrimonio REAL NOT NULL, ImpostoSolAdm REAL NOT NULL, FatorPorteAte1000 REAL NOT NULL, FatorPorteAte3000 REAL NOT NULL, " +
            "FatorPorteAcima3000 REAL NOT NULL, TetoDenominadorV1 REAL NOT NULL, MargemDesespero REAL NOT NULL, MargemMinimo REAL NOT NULL, " +
            "MargemPadrao REAL NOT NULL, MargemDesejavel REAL NOT NULL, MargemAlta REAL NOT NULL, MargemExcelente REAL NOT NULL, MargemTop REAL NOT NULL, " +
            "Trimestre1 REAL NOT NULL, Trimestre2 REAL NOT NULL, Trimestre3 REAL NOT NULL, Trimestre4 REAL NOT NULL, " +
            "AdicPremium REAL NOT NULL, AdicPadrao REAL NOT NULL, AdicLowCost REAL NOT NULL, " +
            "PrazoAte30 REAL NOT NULL, PrazoAte60 REAL NOT NULL, PrazoAte90 REAL NOT NULL, PrazoMais120 REAL NOT NULL, " +
            "PisoInv REAL NOT NULL, PisoCtb REAL NOT NULL, PisoInvCtb REAL NOT NULL, PisoAval REAL NOT NULL, " +
            "MinimoItensContabil INTEGER NOT NULL, LimiarConsultoriaItens INTEGER NOT NULL, AuxiliaresPorSupervisor INTEGER NOT NULL, " +
            "PctCampoPleno REAL NOT NULL, PctCampoJunior REAL NOT NULL, HorasGerenteInvRemoto REAL NOT NULL, HorasCoordInvRemoto REAL NOT NULL, " +
            "PctCtbSenior REAL NOT NULL, PctCtbPleno REAL NOT NULL, PctCtbJunior REAL NOT NULL, PctCtbGestao REAL NOT NULL, " +
            "PctAvalEngenheiro REAL NOT NULL, PctAvalAuxiliar REAL NOT NULL, AtualizadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS CatalogoPlacas (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Codigo TEXT NOT NULL UNIQUE, Nome TEXT NOT NULL, " +
            "Fornecedor TEXT NOT NULL, Unidade TEXT NOT NULL, QtdMinima INTEGER NOT NULL, PrecoMinimo REAL NOT NULL, PrecoSugerido REAL NOT NULL, Ativo INTEGER NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS CatalogoCivil (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Codigo TEXT NOT NULL UNIQUE, Nome TEXT NOT NULL, " +
            "Categoria TEXT NOT NULL, ValorCompleta REAL NOT NULL, ValorSomenteVu REAL NOT NULL, ValorSeguros REAL NOT NULL, AcrescimoDistanciaPct REAL NOT NULL, Ativo INTEGER NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS OrcamentosServicos (Id TEXT NOT NULL PRIMARY KEY, OrcamentoOrigemId TEXT NULL, Revisao INTEGER NOT NULL, " +
            "Titulo TEXT NOT NULL, ClienteCnpj TEXT NULL, ClienteNome TEXT NULL, SetorId INTEGER NOT NULL, Status TEXT NOT NULL, " +
            "TotalServicos REAL NOT NULL, TotalExtras REAL NOT NULL, TotalProposta REAL NOT NULL, " +
            "AnoReferencia INTEGER NOT NULL DEFAULT 2026, UnidadesViagem INTEGER NOT NULL DEFAULT 0, TotalViagem REAL NOT NULL DEFAULT 0, " +
            "RequerAprovacao INTEGER NOT NULL, AprovadoPor TEXT NULL, AprovadoEm TEXT NULL, CriadoPor TEXT NOT NULL, CriadoEm TEXT NOT NULL, AtualizadoEm TEXT NOT NULL, " +
            "RequestJson TEXT NOT NULL, ResponseJson TEXT NOT NULL, SnapshotParametrosJson TEXT NOT NULL, " +
            "ViagemRequestJson TEXT NULL, ViagemResponseJson TEXT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS ParametrosViagemV2 (Id INTEGER NOT NULL PRIMARY KEY, BaseCidade TEXT NOT NULL, BaseUf TEXT NOT NULL, " +
            "BaseLat REAL NOT NULL, BaseLon REAL NOT NULL, PassageirosPorCarro INTEGER NOT NULL, RaioBateVoltaKm INTEGER NOT NULL, " +
            "RaioCarroBaseKm INTEGER NOT NULL, RaioPoloKm INTEGER NOT NULL, AlimentacaoBateVolta REAL NOT NULL, AlimentacaoPernoite REAL NOT NULL, " +
            "CustoKmTaxaUnica REAL NOT NULL, LocomocaoDiariaSemCarro REAL NOT NULL, TarifaOnibusKm REAL NOT NULL, PercentualOutros REAL NOT NULL, " +
            "HorasTrocaLocal REAL NOT NULL, CustoTrocaLocalSemCarro REAL NOT NULL, AtualizadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS ProjetosCompras (Id TEXT NOT NULL PRIMARY KEY, OrcamentoServicoId TEXT NULL, CodigoProjeto TEXT NULL, " +
            "CrmDealId TEXT NULL, Titulo TEXT NOT NULL, ClienteNome TEXT NOT NULL, ClienteCnpj TEXT NULL, Status TEXT NOT NULL, " +
            "BudgetAereo REAL NOT NULL, BudgetHospedagem REAL NOT NULL, BudgetVeiculoCombustivel REAL NOT NULL, BudgetAlimentacao REAL NOT NULL, " +
            "BudgetPlacasInsumos REAL NOT NULL, BudgetOutros REAL NOT NULL, CriadoPor TEXT NOT NULL, CriadoEm TEXT NOT NULL, AtualizadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS LancamentosCompras (Id TEXT NOT NULL PRIMARY KEY, ProjetoCompraId TEXT NOT NULL, Categoria TEXT NOT NULL, " +
            "DataDespesa TEXT NOT NULL, Descricao TEXT NOT NULL, Fornecedor TEXT NULL, Valor REAL NOT NULL, NumeroNfOuRecibo TEXT NULL, " +
            "Observacao TEXT NULL, JustificativaEstouro TEXT NULL, Origem TEXT NOT NULL, IdExterno TEXT NULL, LancadoPor TEXT NOT NULL, CriadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS OAuthClientes (ClientId TEXT NOT NULL PRIMARY KEY, ClientName TEXT NOT NULL, " +
            "RedirectUrisJson TEXT NOT NULL, TokenEndpointAuthMethod TEXT NOT NULL, CriadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS OAuthCodigos (CodeHash TEXT NOT NULL PRIMARY KEY, ClientId TEXT NOT NULL, UsuarioId TEXT NOT NULL, " +
            "RedirectUri TEXT NOT NULL, CodeChallenge TEXT NOT NULL, Scope TEXT NOT NULL, ExpiraEm TEXT NOT NULL, UsadoEm TEXT NULL, CriadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS OAuthRefreshTokens (TokenHash TEXT NOT NULL PRIMARY KEY, ClientId TEXT NOT NULL, UsuarioId TEXT NOT NULL, " +
            "Scope TEXT NOT NULL, ExpiraEm TEXT NOT NULL, RevogadoEm TEXT NULL, CriadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS TecnicosLogistica (Id TEXT NOT NULL PRIMARY KEY, Nome TEXT NOT NULL, Cargo TEXT NOT NULL, " +
            "Especialidade TEXT NOT NULL, BaseCidade TEXT NOT NULL, BaseUf TEXT NOT NULL, Ativo INTEGER NOT NULL, CustoDiarioEstimado REAL NOT NULL, " +
            "Observacoes TEXT NULL, CriadoEm TEXT NOT NULL, AtualizadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS AlocacoesLogistica (Id TEXT NOT NULL PRIMARY KEY, OrcamentoOrigemId TEXT NULL, ProjetoCompraId TEXT NULL, CodigoProjeto TEXT NULL, " +
            "TituloProjeto TEXT NOT NULL, ClienteNome TEXT NOT NULL, Atividade TEXT NOT NULL, Cidade TEXT NOT NULL, Uf TEXT NOT NULL, " +
            "Lat REAL NULL, Lon REAL NULL, DataInicio TEXT NOT NULL, DataFim TEXT NOT NULL, Status TEXT NOT NULL, Observacoes TEXT NULL, " +
            "CriadoPor TEXT NOT NULL, CriadoEm TEXT NOT NULL, AtualizadoEm TEXT NOT NULL);");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS AlocacoesLogisticaMembros (Id TEXT NOT NULL PRIMARY KEY, AlocacaoLogisticaId TEXT NOT NULL, " +
            "TecnicoLogisticaId TEXT NOT NULL, FuncaoNaEquipe TEXT NULL, UNIQUE(AlocacaoLogisticaId, TecnicoLogisticaId));");
        await Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS RequisicoesCompraLogistica (Id TEXT NOT NULL PRIMARY KEY, AlocacaoLogisticaId TEXT NOT NULL, " +
            "ProjetoCompraId TEXT NULL, LancamentoCompraId TEXT NULL, Categoria TEXT NOT NULL, Descricao TEXT NOT NULL, " +
            "Quantidade INTEGER NOT NULL, ValorEstimado REAL NOT NULL, DataNecessidade TEXT NOT NULL, Status TEXT NOT NULL, " +
            "Observacao TEXT NULL, CriadoPor TEXT NOT NULL, CriadoEm TEXT NOT NULL, AtualizadoEm TEXT NOT NULL);");

        if (colunas.Count > 0 && !colunas.Contains(nameof(Domain.ParametrosGerais.CustoKmCarro)))
            await Database.ExecuteSqlRawAsync(
                "ALTER TABLE ParametrosGerais ADD COLUMN CustoKmCarro REAL NOT NULL DEFAULT 0.8;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN TarifaOnibusKm REAL NOT NULL DEFAULT 0.25;");
        if (colunas.Count > 0 && !colunas.Contains(nameof(Domain.ParametrosGerais.LucroVenda)))
            await Database.ExecuteSqlRawAsync(
                "ALTER TABLE ParametrosGerais ADD COLUMN TempoTrocaLocalHoras REAL NOT NULL DEFAULT 1;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN JornadaHoras REAL NOT NULL DEFAULT 8;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN CustoTrocaLocal REAL NOT NULL DEFAULT 25;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN SalarioTecnico REAL NOT NULL DEFAULT 2500;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN FatorEncargos REAL NOT NULL DEFAULT 1.6;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN DiasUteisMes INTEGER NOT NULL DEFAULT 20;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN ImpostosVenda REAL NOT NULL DEFAULT 0.256;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN AdmComVenda REAL NOT NULL DEFAULT 0.2;" +
                "ALTER TABLE ParametrosGerais ADD COLUMN LucroVenda REAL NOT NULL DEFAULT 0.17;");
        if (colunas.Count > 0 && !colunas.Contains(nameof(Domain.ParametrosGerais.RaioSemHospedagemKm)))
            await Database.ExecuteSqlRawAsync(
                "ALTER TABLE ParametrosGerais ADD COLUMN BasesSemHospedagem TEXT NOT NULL DEFAULT 'São Paulo/SP; Rio de Janeiro/RJ';" +
                "ALTER TABLE ParametrosGerais ADD COLUMN RaioSemHospedagemKm INTEGER NOT NULL DEFAULT 60;");
        if (colunas.Count > 0 && !colunas.Contains(nameof(Domain.ParametrosGerais.RaioProximidadeKm)))
            await Database.ExecuteSqlRawAsync("ALTER TABLE ParametrosGerais ADD COLUMN RaioProximidadeKm INTEGER NOT NULL DEFAULT 40;");
        if (colunas.Count > 0 && !colunas.Contains(nameof(Domain.ParametrosGerais.UsarPassagemAntecedencia)))
        {
            await Database.ExecuteSqlRawAsync(
                "ALTER TABLE ParametrosGerais ADD COLUMN UsarPassagemAntecedencia INTEGER NOT NULL DEFAULT 0;" +
                "UPDATE ParametrosGerais SET FdsComoPlanilhaOriginal = 1;");
        }

        var colunasOrc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = Database.GetDbConnection().CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info('OrcamentosServicos')";
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) colunasOrc.Add(r.GetString(1));
        }
        if (colunasOrc.Count > 0)
        {
            if (!colunasOrc.Contains(nameof(OrcamentoServico.AnoReferencia)))
            {
                await Database.ExecuteSqlRawAsync(
                    "ALTER TABLE OrcamentosServicos ADD COLUMN AnoReferencia INTEGER NOT NULL DEFAULT 0;" +
                    "UPDATE OrcamentosServicos SET AnoReferencia = CAST(strftime('%Y', CriadoEm) AS INTEGER) WHERE AnoReferencia = 0;");
            }
            if (!colunasOrc.Contains(nameof(OrcamentoServico.UnidadesViagem)))
                await Database.ExecuteSqlRawAsync("ALTER TABLE OrcamentosServicos ADD COLUMN UnidadesViagem INTEGER NOT NULL DEFAULT 0;");
            if (!colunasOrc.Contains(nameof(OrcamentoServico.TotalViagem)))
                await Database.ExecuteSqlRawAsync("ALTER TABLE OrcamentosServicos ADD COLUMN TotalViagem REAL NOT NULL DEFAULT 0;");
            if (!colunasOrc.Contains(nameof(OrcamentoServico.ViagemRequestJson)))
                await Database.ExecuteSqlRawAsync("ALTER TABLE OrcamentosServicos ADD COLUMN ViagemRequestJson TEXT NULL;");
            if (!colunasOrc.Contains(nameof(OrcamentoServico.ViagemResponseJson)))
                await Database.ExecuteSqlRawAsync("ALTER TABLE OrcamentosServicos ADD COLUMN ViagemResponseJson TEXT NULL;");
        }

        var colunasAlocLog = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = Database.GetDbConnection().CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info('AlocacoesLogistica')";
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) colunasAlocLog.Add(r.GetString(1));
        }
        if (colunasAlocLog.Count > 0 && !colunasAlocLog.Contains(nameof(AlocacaoLogistica.OrcamentoOrigemId)))
            await Database.ExecuteSqlRawAsync("ALTER TABLE AlocacoesLogistica ADD COLUMN OrcamentoOrigemId TEXT NULL;");

        await Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS IX_AlocacoesLogistica_OrcamentoOrigemId ON AlocacoesLogistica (OrcamentoOrigemId);" +
            "CREATE INDEX IF NOT EXISTS IX_AlocacoesLogistica_ProjetoCompraId ON AlocacoesLogistica (ProjetoCompraId);" +
            "CREATE INDEX IF NOT EXISTS IX_AlocacoesLogistica_Status ON AlocacoesLogistica (Status);");
    }

    private static readonly HashSet<string> CodigosPlacasLegado = new(StringComparer.OrdinalIgnoreCase)
    {
        "PLAQ_ALUM_GRF",
        "PLAQ_ALUM_AFIXGRAF",
        "ETIQ_VINIL",
        "ETIQ_POLIESTER",
        "RFID_5515M",
        "RFID_5020NM",
        "RFID_5312",
        "COLA_3M",
    };

    private async Task ReconciliarCatalogoPlacasAsync()
    {
        var existentes = await CatalogoPlacas.ToListAsync();
        var oficiais = ServicosSeedData.Placas();
        var codigosOficiaisExact = oficiais.Select(o => o.Codigo).ToHashSet(StringComparer.Ordinal);

        var gruposPorCodigo = existentes
            .GroupBy(p => p.Codigo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        bool alterou = false;

        foreach (var oficial in oficiais)
        {
            if (!gruposPorCodigo.TryGetValue(oficial.Codigo, out var candidatos) || candidatos.Count == 0)
            {
                CatalogoPlacas.Add(oficial);
                alterou = true;
                continue;
            }

            var atual = candidatos
                .OrderByDescending(p => codigosOficiaisExact.Contains(p.Codigo))
                .ThenByDescending(p => p.Ativo)
                .ThenBy(p => p.Id)
                .First();

            if (!string.Equals(atual.Codigo, oficial.Codigo, StringComparison.Ordinal))
            {
                atual.Codigo = oficial.Codigo;
                atual.Nome = oficial.Nome;
                atual.Fornecedor = oficial.Fornecedor;
                atual.Unidade = oficial.Unidade;
                atual.QtdMinima = oficial.QtdMinima;
                atual.PrecoMinimo = oficial.PrecoMinimo;
                atual.PrecoSugerido = oficial.PrecoSugerido;
                atual.Ativo = true;
                alterou = true;
            }

            foreach (var dup in candidatos.Where(c => c.Id != atual.Id && c.Ativo))
            {
                dup.Ativo = false;
                alterou = true;
            }
        }

        foreach (var item in existentes)
        {
            if (CodigosPlacasLegado.Contains(item.Codigo) && item.Ativo)
            {
                item.Ativo = false;
                alterou = true;
            }
        }

        if (alterou)
            await SaveChangesAsync();
    }

    private record SeedFile(List<ParametroRegional> Regionais, ParametrosGerais Gerais);
}
