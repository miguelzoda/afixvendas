using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace CalculoDespesas.Infrastructure.Auth;

public record LoginResultado(bool Sucesso, string? Erro, string? Token, DateTime? ExpiraEm, UsuarioResumoDto? Usuario);

public record UsuarioResumoDto(Guid Id, string Nome, string Email, string Perfil, bool Ativo, DateTime CriadoEm, DateTime? UltimoAcessoEm);

public class AuthOptions
{
    public const string DevFallbackSecret = "AfixVendas-DevOnly-JwtSecret-ChangeInProduction-32CharsMin!";
    public string JwtSecret { get; }
    public int TokenExpirationHours { get; }
    public string InitialAdminEmail { get; }
    public string InitialAdminPassword { get; }

    public AuthOptions(IConfiguration config, bool isProduction)
    {
        var configuredSecret = config["Auth:JwtSecret"] ?? Environment.GetEnvironmentVariable("Auth__JwtSecret");
        if (isProduction)
        {
            if (string.IsNullOrWhiteSpace(configuredSecret) || configuredSecret.Trim().Length < 32)
                throw new InvalidOperationException("Auth:JwtSecret deve estar configurado com pelo menos 32 caracteres em ambiente de produção.");
            JwtSecret = configuredSecret.Trim();
        }
        else
        {
            JwtSecret = !string.IsNullOrWhiteSpace(configuredSecret) && configuredSecret.Trim().Length >= 32
                ? configuredSecret.Trim()
                : DevFallbackSecret;
        }

        TokenExpirationHours = int.TryParse(config["Auth:TokenExpirationHours"], out var h) && h > 0 ? h : 12;
        InitialAdminEmail = (config["Auth:InitialAdminEmail"] ?? "admin@afixcode.com.br").Trim().ToLowerInvariant();
        var pwd = config["Auth:InitialAdminPassword"] ?? Environment.GetEnvironmentVariable("Auth__InitialAdminPassword");
        InitialAdminPassword = !string.IsNullOrWhiteSpace(pwd)
            ? pwd
            : isProduction ? "" : "Afix@2026!";
    }
}

public class AuthService
{
    private readonly AppDbContext _db;
    private readonly AuthOptions _options;
    private readonly PasswordHasher<Usuario> _hasher = new();

    public AuthService(AppDbContext db, AuthOptions options)
    {
        _db = db;
        _options = options;
    }

    public string HashSenha(Usuario usuario, string senha) => _hasher.HashPassword(usuario, senha);

    public bool VerificarSenha(Usuario usuario, string senha)
    {
        if (string.IsNullOrEmpty(usuario.SenhaHash) || string.IsNullOrEmpty(senha))
            return false;
        var res = _hasher.VerifyHashedPassword(usuario, usuario.SenhaHash, senha);
        return res is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }

    public (string token, DateTime expiraEm) GerarToken(Usuario usuario)
    {
        var expiraEm = DateTime.UtcNow.AddHours(_options.TokenExpirationHours);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.JwtSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, usuario.Email),
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Email, usuario.Email),
            new(ClaimTypes.Name, usuario.Nome),
            new(ClaimTypes.Role, usuario.Perfil.ToString()),
        };

        var jwt = new JwtSecurityToken(
            issuer: "AfixVendas",
            audience: "AfixVendas",
            claims: claims,
            expires: expiraEm,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(jwt), expiraEm);
    }

    public async Task<LoginResultado> LoginAsync(string email, string senha, CancellationToken ct)
    {
        var emailNorm = (email ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(emailNorm) || string.IsNullOrWhiteSpace(senha))
            return new(false, "Informe e-mail e senha.", null, null, null);

        var usuario = await _db.Usuarios.FirstOrDefaultAsync(u => u.Email == emailNorm, ct);
        if (usuario is null || !VerificarSenha(usuario, senha))
            return new(false, "E-mail ou senha inválidos.", null, null, null);

        if (!usuario.Ativo)
            return new(false, "Usuário desativado. Contate o administrador.", null, null, null);

        usuario.UltimoAcessoEm = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var (token, expiraEm) = GerarToken(usuario);
        return new(true, null, token, expiraEm, ParaDto(usuario));
    }

    public static UsuarioResumoDto ParaDto(Usuario u) =>
        new(u.Id, u.Nome, u.Email, u.Perfil.ToString(), u.Ativo, u.CriadoEm, u.UltimoAcessoEm);
}
