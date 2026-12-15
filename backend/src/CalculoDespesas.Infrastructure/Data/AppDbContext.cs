using System.Reflection;
using System.Text.Json;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Seguranca;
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
    public string Tipo { get; set; } = "Pesquisa";       // Pesquisa | Teste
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
            // No SQL Server, inserir Id = 1 em coluna IDENTITY falha sem ValueGeneratedNever.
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

        b.Entity<ImportacaoPlanilha>(e =>
        {
            e.Property(p => p.Arquivo).HasMaxLength(260);
        });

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

        var isSqlite = Database.IsSqlite();
        foreach (var entityType in b.Model.GetEntityTypes())
        {
            foreach (var prop in entityType.GetProperties())
            {
                if (prop.ClrType == typeof(decimal))
                {
                    if (isSqlite) prop.SetValueConverter(new ValueConverter<decimal, double>(v => (double)v, v => (decimal)v));
                    else prop.SetPrecision(18);
                    if (!isSqlite) prop.SetScale(4);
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
        // Datas gravadas em UTC; ao ler, marca como UTC para o JSON sair com "Z".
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
    }

    /// <summary>Adiciona colunas novas em bancos SQLite criados por versões anteriores (sem migrations).</summary>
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
    }

    private record SeedFile(List<ParametroRegional> Regionais, ParametrosGerais Gerais);
}
