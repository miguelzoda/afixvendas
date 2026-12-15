using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CalculoDespesas.Tests;

public class AuthServiceTests
{
    private static AppDbContext CriarDbEmMemoria()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        var db = new AppDbContext(opts);
        db.Database.OpenConnection();
        return db;
    }

    private static AuthOptions CriarOpcoes(bool isProd = false, string? secret = null)
    {
        var dict = new Dictionary<string, string?>();
        if (secret is not null) dict["Auth:JwtSecret"] = secret;
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
        return new AuthOptions(cfg, isProd);
    }

    [Fact]
    public void Producao_rejeita_jwt_secret_ausente_ou_curto()
    {
        Assert.Throws<InvalidOperationException>(() => CriarOpcoes(isProd: true, secret: null));
        Assert.Throws<InvalidOperationException>(() => CriarOpcoes(isProd: true, secret: "curto"));
        var ok = CriarOpcoes(isProd: true, secret: "ChaveSuperSeguraProducaoAfixVendas2026!");
        Assert.Equal("ChaveSuperSeguraProducaoAfixVendas2026!", ok.JwtSecret);
    }

    [Fact]
    public async Task Login_valido_invalido_e_usuario_inativo()
    {
        await using var db = CriarDbEmMemoria();
        var opts = CriarOpcoes();
        var svc = new AuthService(db, opts);

        var temp = new Usuario { Email = "vendedor@afixcode.com.br" };
        await db.GarantirSeedAsync("admin@afixcode.com.br", svc.HashSenha(temp, "Admin@2026"));

        var uComercial = new Usuario
        {
            Nome = "Vendedor Teste",
            Email = "vendedor@afixcode.com.br",
            Perfil = PerfilUsuario.Comercial,
            Ativo = true,
        };
        uComercial.SenhaHash = svc.HashSenha(uComercial, "SenhaForte123");
        db.Usuarios.Add(uComercial);

        var uInativo = new Usuario
        {
            Nome = "Inativo",
            Email = "inativo@afixcode.com.br",
            Perfil = PerfilUsuario.Compras,
            Ativo = false,
        };
        uInativo.SenhaHash = svc.HashSenha(uInativo, "SenhaForte123");
        db.Usuarios.Add(uInativo);
        await db.SaveChangesAsync();

        var ok = await svc.LoginAsync("VENDEDOR@afixcode.com.br", "SenhaForte123", CancellationToken.None);
        Assert.True(ok.Sucesso);
        Assert.NotNull(ok.Token);
        Assert.Equal("Comercial", ok.Usuario?.Perfil);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(ok.Token!);
        Assert.Contains(jwt.Claims, c => c.Type == ClaimTypes.Role && c.Value == "Comercial");

        var errSenha = await svc.LoginAsync("vendedor@afixcode.com.br", "Errada", CancellationToken.None);
        Assert.False(errSenha.Sucesso);
        Assert.Null(errSenha.Token);

        var errInativo = await svc.LoginAsync("inativo@afixcode.com.br", "SenhaForte123", CancellationToken.None);
        Assert.False(errInativo.Sucesso);
        Assert.Contains("desativado", errInativo.Erro!, StringComparison.OrdinalIgnoreCase);
    }
}
