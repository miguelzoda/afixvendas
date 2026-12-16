using System.Text.Json;
using CalculoDespesas.Domain.Mcp;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Infrastructure.Mcp;

public record OAuthClientRegistradoDto(
    string ClientId,
    string ClientName,
    List<string> RedirectUris,
    string TokenEndpointAuthMethod,
    DateTime CriadoEm);

public record OAuthTokenEmitidoDto(
    bool Sucesso,
    string? Erro,
    string? ErroDescricao,
    string? AccessToken,
    string? RefreshToken,
    int ExpiresIn,
    string? Scope);

public record McpStatusAdminDto(
    int ClientesRegistrados,
    int SessoesRefreshAtivas,
    List<OAuthClientRegistradoDto> Clientes);

public class OAuthMcpService(
    AppDbContext db,
    AuthService auth,
    AuthOptions authOptions,
    AuditoriaService auditoria)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<(bool Ok, string? Erro, OAuthClientRegistradoDto? Cliente)> RegistrarClienteAsync(
        string? clientName,
        List<string>? redirectUris,
        CancellationToken ct)
    {
        if (redirectUris is null || redirectUris.Count == 0)
            return (false, "redirect_uris é obrigatório (ao menos 1 URI).", null);

        var urisLimpas = new List<string>();
        foreach (var u in redirectUris)
        {
            if (!PkceOAuthHelper.RedirectUriPermitida(u))
                return (false, $"redirect_uri inválida ou insegura: {u}. Use HTTPS ou http://localhost.", null);
            urisLimpas.Add(u.Trim());
        }

        var nome = string.IsNullOrWhiteSpace(clientName) ? "Cliente MCP" : clientName.Trim();
        if (nome.Length > 150) nome = nome[..150];

        var cliente = new OAuthCliente
        {
            ClientId = "mcp_" + PkceOAuthHelper.GerarTokenSeguro(16),
            ClientName = nome,
            RedirectUrisJson = JsonSerializer.Serialize(urisLimpas, JsonOpts),
            TokenEndpointAuthMethod = "none",
            CriadoEm = DateTime.UtcNow,
        };

        db.OAuthClientes.Add(cliente);
        await db.SaveChangesAsync(ct);

        return (true, null, new OAuthClientRegistradoDto(
            cliente.ClientId,
            cliente.ClientName,
            urisLimpas,
            cliente.TokenEndpointAuthMethod,
            cliente.CriadoEm));
    }

    public async Task<(bool Ok, string? Erro, string? ClientName)> ValidarPedidoAutorizacaoAsync(
        string? clientId,
        string? redirectUri,
        string? responseType,
        string? codeChallenge,
        string? codeChallengeMethod,
        CancellationToken ct)
    {
        if (!string.Equals(responseType, "code", StringComparison.Ordinal))
            return (false, "response_type deve ser 'code'.", null);

        if (!string.Equals(codeChallengeMethod, "S256", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(codeChallenge))
            return (false, "OAuth 2.1 exige PKCE com code_challenge_method=S256.", null);

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(redirectUri))
            return (false, "client_id e redirect_uri são obrigatórios.", null);

        var cliente = await db.OAuthClientes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClientId == clientId.Trim(), ct);
        if (cliente is null)
            return (false, "client_id não registrado (use Dynamic Client Registration em /oauth/register).", null);

        var uris = JsonSerializer.Deserialize<List<string>>(cliente.RedirectUrisJson, JsonOpts) ?? [];
        if (!uris.Any(u => string.Equals(u, redirectUri.Trim(), StringComparison.Ordinal)))
            return (false, "redirect_uri não corresponde às URIs registradas para este cliente.", null);

        return (true, null, cliente.ClientName);
    }

    public async Task<(bool Ok, string? Erro, string? Code)> EmitirCodigoAutorizacaoAsync(
        string clientId,
        string redirectUri,
        string codeChallenge,
        string scope,
        string email,
        string senha,
        CancellationToken ct)
    {
        var login = await auth.LoginAsync(email, senha, ct);
        if (!login.Sucesso || login.Usuario is null)
            return (false, login.Erro ?? "Credenciais inválidas.", null);

        var rawCode = PkceOAuthHelper.GerarTokenSeguro(32);
        var escopoLimpo = string.IsNullOrWhiteSpace(scope) ? "mcp:tools" : scope.Trim();
        if (escopoLimpo.Length > 180) escopoLimpo = escopoLimpo[..180];

        db.OAuthCodigos.Add(new OAuthCodigoAutorizacao
        {
            CodeHash = PkceOAuthHelper.HashSha256Hex(rawCode),
            ClientId = clientId.Trim(),
            UsuarioId = login.Usuario.Id,
            RedirectUri = redirectUri.Trim(),
            CodeChallenge = codeChallenge.Trim(),
            Scope = escopoLimpo,
            ExpiraEm = DateTime.UtcNow.AddMinutes(5),
            CriadoEm = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            login.Usuario.Email,
            login.Usuario.Perfil,
            "OAuthAutorizarMcp",
            "OAuthCliente",
            new { clientId, scope = escopoLimpo },
            ct);

        return (true, null, rawCode);
    }

    public async Task<OAuthTokenEmitidoDto> TrocarCodigoPorTokenAsync(
        string? code,
        string? clientId,
        string? redirectUri,
        string? codeVerifier,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(clientId) ||
            string.IsNullOrWhiteSpace(redirectUri) || string.IsNullOrWhiteSpace(codeVerifier))
        {
            return new(false, "invalid_request", "code, client_id, redirect_uri e code_verifier são obrigatórios.", null, null, 0, null);
        }

        var hash = PkceOAuthHelper.HashSha256Hex(code.Trim());
        var reg = await db.OAuthCodigos.FirstOrDefaultAsync(c => c.CodeHash == hash, ct);
        if (reg is null || reg.UsadoEm.HasValue || reg.ExpiraEm <= DateTime.UtcNow)
            return new(false, "invalid_grant", "Código de autorização inválido, expirado ou já utilizado.", null, null, 0, null);

        if (!string.Equals(reg.ClientId, clientId.Trim(), StringComparison.Ordinal) ||
            !string.Equals(reg.RedirectUri, redirectUri.Trim(), StringComparison.Ordinal))
            return new(false, "invalid_grant", "client_id ou redirect_uri não confere com a autorização.", null, null, 0, null);

        if (!PkceOAuthHelper.ValidarPkceS256(codeVerifier, reg.CodeChallenge))
            return new(false, "invalid_grant", "Falha na verificação PKCE S256 (code_verifier inválido).", null, null, 0, null);

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == reg.UsuarioId, ct);
        if (usuario is null || !usuario.Ativo)
            return new(false, "invalid_grant", "Usuário não encontrado ou desativado.", null, null, 0, null);

        reg.UsadoEm = DateTime.UtcNow;

        var (jwt, _) = auth.GerarToken(usuario);
        var rawRefresh = PkceOAuthHelper.GerarTokenSeguro(36);
        db.OAuthRefreshTokens.Add(new OAuthRefreshToken
        {
            TokenHash = PkceOAuthHelper.HashSha256Hex(rawRefresh),
            ClientId = reg.ClientId,
            UsuarioId = usuario.Id,
            Scope = reg.Scope,
            ExpiraEm = DateTime.UtcNow.AddDays(30),
            CriadoEm = DateTime.UtcNow,
        });

        await db.SaveChangesAsync(ct);

        return new(true, null, null, jwt, rawRefresh, authOptions.TokenExpirationHours * 3600, reg.Scope);
    }

    public async Task<OAuthTokenEmitidoDto> RenovarRefreshTokenAsync(
        string? refreshToken,
        string? clientId,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return new(false, "invalid_request", "refresh_token é obrigatório.", null, null, 0, null);

        var hash = PkceOAuthHelper.HashSha256Hex(refreshToken.Trim());
        var reg = await db.OAuthRefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (reg is null || reg.RevogadoEm.HasValue || reg.ExpiraEm <= DateTime.UtcNow)
            return new(false, "invalid_grant", "Refresh token inválido, expirado ou revogado.", null, null, 0, null);

        if (!string.IsNullOrWhiteSpace(clientId) && !string.Equals(reg.ClientId, clientId.Trim(), StringComparison.Ordinal))
            return new(false, "invalid_grant", "client_id não corresponde ao refresh token.", null, null, 0, null);

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == reg.UsuarioId, ct);
        if (usuario is null || !usuario.Ativo)
            return new(false, "invalid_grant", "Usuário não encontrado ou desativado.", null, null, 0, null);

        // Rotação obrigatória OAuth 2.1
        reg.RevogadoEm = DateTime.UtcNow;

        var (jwt, _) = auth.GerarToken(usuario);
        var novoRefresh = PkceOAuthHelper.GerarTokenSeguro(36);
        db.OAuthRefreshTokens.Add(new OAuthRefreshToken
        {
            TokenHash = PkceOAuthHelper.HashSha256Hex(novoRefresh),
            ClientId = reg.ClientId,
            UsuarioId = usuario.Id,
            Scope = reg.Scope,
            ExpiraEm = DateTime.UtcNow.AddDays(30),
            CriadoEm = DateTime.UtcNow,
        });

        await db.SaveChangesAsync(ct);

        return new(true, null, null, jwt, novoRefresh, authOptions.TokenExpirationHours * 3600, reg.Scope);
    }

    public async Task<McpStatusAdminDto> ObterStatusAdminAsync(CancellationToken ct)
    {
        var clientes = await db.OAuthClientes.AsNoTracking()
            .OrderByDescending(c => c.CriadoEm)
            .Take(50)
            .ToListAsync(ct);

        var agora = DateTime.UtcNow;
        var ativas = await db.OAuthRefreshTokens.AsNoTracking()
            .CountAsync(t => t.RevogadoEm == null && t.ExpiraEm > agora, ct);

        var dtos = clientes.Select(c => new OAuthClientRegistradoDto(
            c.ClientId,
            c.ClientName,
            JsonSerializer.Deserialize<List<string>>(c.RedirectUrisJson, JsonOpts) ?? [],
            c.TokenEndpointAuthMethod,
            c.CriadoEm)).ToList();

        return new McpStatusAdminDto(dtos.Count, ativas, dtos);
    }

    public async Task<int> RevogarTodasSessoesAsync(string adminEmail, CancellationToken ct)
    {
        var agora = DateTime.UtcNow;
        var tokens = await db.OAuthRefreshTokens
            .Where(t => t.RevogadoEm == null && t.ExpiraEm > agora)
            .ToListAsync(ct);

        foreach (var t in tokens)
            t.RevogadoEm = agora;

        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            adminEmail,
            "Admin",
            "RevogarSessoesMcp",
            "OAuthRefreshToken",
            new { revogadas = tokens.Count },
            ct);

        return tokens.Count;
    }
}
