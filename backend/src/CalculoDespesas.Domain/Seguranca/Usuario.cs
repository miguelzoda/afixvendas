namespace CalculoDespesas.Domain.Seguranca;

public enum PerfilUsuario
{
    Admin,
    Comercial,
    Compras,
}

public class Usuario
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    public string SenhaHash { get; set; } = "";
    public PerfilUsuario Perfil { get; set; } = PerfilUsuario.Comercial;
    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? UltimoAcessoEm { get; set; }
}

public class AuditoriaLog
{
    public long Id { get; set; }
    public string UsuarioEmail { get; set; } = "";
    public string Perfil { get; set; } = "";
    public string Acao { get; set; } = "";
    public string Entidade { get; set; } = "";
    public string? DetalhesJson { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
