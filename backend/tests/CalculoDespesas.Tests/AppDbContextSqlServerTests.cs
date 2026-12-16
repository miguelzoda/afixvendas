using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;

namespace CalculoDespesas.Tests;

public class AppDbContextSqlServerTests
{
    [Fact]
    public async Task Seed_sqlite_popula_regionais_gerais_e_admin()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        await using var db = new AppDbContext(opts);
        await db.Database.OpenConnectionAsync();

        var cfg = new ConfigurationBuilder().Build();
        var auth = new AuthService(db, new AuthOptions(cfg, isProduction: false));
        var hash = auth.HashSenha(new Usuario { Email = "admin@afixcode.com.br" }, "Afix@2026!");

        await db.GarantirSeedAsync("admin@afixcode.com.br", hash);

        Assert.Equal(54, await db.ParametrosRegionais.CountAsync());
        Assert.Equal(1, await db.ParametrosGerais.CountAsync());
        Assert.Equal(17, await db.CargosMdo.CountAsync());
        Assert.Equal(72, await db.MatrizesSetorPorte.CountAsync());
        Assert.Equal(1, await db.ParametrosComerciaisServicos.CountAsync());
        Assert.Equal(6, await db.CatalogoPlacas.CountAsync());
        Assert.Equal(6, await db.CatalogoPlacas.CountAsync(p => p.Ativo));
        Assert.Equal(10, await db.CatalogoCivil.CountAsync());
        Assert.Equal(1, await db.ParametrosViagemV2.CountAsync());
        var admin = await db.Usuarios.SingleAsync();
        Assert.Equal(PerfilUsuario.Admin, admin.Perfil);
        Assert.Equal("admin@afixcode.com.br", admin.Email);
    }

    [Fact]
    public async Task Seed_reconcilia_placas_legado_de_forma_idempotente_preservando_edicoes_admin()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        await using var db = new AppDbContext(opts);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();

        // Simula base antiga com códigos legado e um item customizado
        db.CatalogoPlacas.AddRange(
            new ItemCatalogoPlaca { Codigo = "PLAQ_ALUM_GRF", Nome = "Legado GRF", Fornecedor = "GRF", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.50m, PrecoSugerido = 0.60m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "COLA_3M", Nome = "Legado Cola", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 100, PrecoMinimo = 0.18m, PrecoSugerido = 0.35m, Ativo = true },
            new ItemCatalogoPlaca { Codigo = "custom_admin", Nome = "Placa Custom Admin", Fornecedor = "Afixcode", Unidade = "un", QtdMinima = 100, PrecoMinimo = 1.00m, PrecoSugerido = 1.50m, Ativo = true });
        await db.SaveChangesAsync();

        await db.GarantirSeedAsync();

        var todas = await db.CatalogoPlacas.AsNoTracking().ToListAsync();
        Assert.Equal(9, todas.Count);
        Assert.False(todas.Single(p => p.Codigo == "PLAQ_ALUM_GRF").Ativo);
        Assert.False(todas.Single(p => p.Codigo == "COLA_3M").Ativo);
        Assert.True(todas.Single(p => p.Codigo == "custom_admin").Ativo);
        Assert.True(todas.Single(p => p.Codigo == "plaq_alum").Ativo);
        Assert.Equal(7, todas.Count(p => p.Ativo));

        // Simula edição Admin em item oficial e executa GarantirSeedAsync novamente
        var alum = await db.CatalogoPlacas.SingleAsync(p => p.Codigo == "plaq_alum");
        alum.PrecoSugerido = 0.77m;
        await db.SaveChangesAsync();

        await db.GarantirSeedAsync();

        var alumRecarregado = await db.CatalogoPlacas.AsNoTracking().SingleAsync(p => p.Codigo == "plaq_alum");
        Assert.Equal(0.77m, alumRecarregado.PrecoSugerido);
    }

    [Fact]
    public void Modelo_sqlserver_compila_com_decimal_preciso_e_gera_ddl_limpo()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=AFIX_VENDAS;Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;

        using var db = new AppDbContext(opts);

        var idGerais = db.Model.FindEntityType(typeof(ParametrosGerais))!
            .FindProperty(nameof(ParametrosGerais.Id))!;
        Assert.Equal(ValueGenerated.Never, idGerais.ValueGenerated);

        var propDecimal = db.Model.FindEntityType(typeof(ParametroRegional))!
            .FindProperty(nameof(ParametroRegional.HospedagemDiariaDuplo))!;
        Assert.Equal(18, propDecimal.GetPrecision());
        Assert.Equal(4, propDecimal.GetScale());

        var ddl = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE [Usuarios]", ddl);
        Assert.Contains("CREATE TABLE [AuditoriaLogs]", ddl);
        Assert.Contains("CREATE TABLE [CargosMdo]", ddl);
        Assert.Contains("CREATE TABLE [MatrizesSetorPorte]", ddl);
        Assert.Contains("CREATE TABLE [ParametrosComerciaisServicos]", ddl);
        Assert.Contains("CREATE TABLE [CatalogoPlacas]", ddl);
        Assert.Contains("CREATE TABLE [CatalogoCivil]", ddl);
        Assert.Contains("CREATE TABLE [OrcamentosServicos]", ddl);
        Assert.Contains("CREATE TABLE [ParametrosViagemV2]", ddl);
        Assert.Contains("CREATE TABLE [ProjetosCompras]", ddl);
        Assert.Contains("CREATE TABLE [LancamentosCompras]", ddl);
        Assert.Contains("CREATE TABLE [OAuthClientes]", ddl);
        Assert.Contains("CREATE TABLE [OAuthCodigos]", ddl);
        Assert.Contains("CREATE TABLE [OAuthRefreshTokens]", ddl);
        Assert.Contains("CREATE TABLE [TecnicosLogistica]", ddl);
        Assert.Contains("CREATE TABLE [AlocacoesLogistica]", ddl);
        Assert.Contains("CREATE TABLE [AlocacoesLogisticaMembros]", ddl);
        Assert.Contains("CREATE TABLE [RequisicoesCompraLogistica]", ddl);
        Assert.Contains("[OrcamentoOrigemId]", ddl);
        Assert.Contains("IX_AlocacoesLogistica_OrcamentoOrigemId", ddl);
        Assert.Contains("decimal(18,4)", ddl);
        Assert.DoesNotContain("AUTOINCREMENT", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PRAGMA", ddl, StringComparison.OrdinalIgnoreCase);

        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
        var sqlDir = Path.Combine(root, "docs", "sql");
        if (Directory.Exists(Path.Combine(root, "docs")))
        {
            Directory.CreateDirectory(sqlDir);
            File.WriteAllText(Path.Combine(sqlDir, "001_initial_sqlserver.sql"), ddl);
        }
    }
}
