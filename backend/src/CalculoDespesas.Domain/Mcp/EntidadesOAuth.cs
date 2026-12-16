namespace CalculoDespesas.Domain.Mcp;

public class OAuthCliente
{
    public string ClientId { get; set; } = "";
    public string ClientName { get; set; } = "";
    public string RedirectUrisJson { get; set; } = "[]";
    public string TokenEndpointAuthMethod { get; set; } = "none";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public class OAuthCodigoAutorizacao
{
    public string CodeHash { get; set; } = "";
    public string ClientId { get; set; } = "";
    public Guid UsuarioId { get; set; }
    public string RedirectUri { get; set; } = "";
    public string CodeChallenge { get; set; } = "";
    public string Scope { get; set; } = "mcp:tools";
    public DateTime ExpiraEm { get; set; }
    public DateTime? UsadoEm { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public class OAuthRefreshToken
{
    public string TokenHash { get; set; } = "";
    public string ClientId { get; set; } = "";
    public Guid UsuarioId { get; set; }
    public string Scope { get; set; } = "mcp:tools";
    public DateTime ExpiraEm { get; set; }
    public DateTime? RevogadoEm { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
