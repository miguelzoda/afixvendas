using System.Security.Claims;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Api.Controllers;

public record LoginRequest(string Email, string Senha);
public record CriarUsuarioRequest(string Nome, string Email, string Senha, PerfilUsuario Perfil);
public record AtualizarUsuarioRequest(string Nome, PerfilUsuario Perfil, bool Ativo, string? NovaSenha);
public record AlterarSenhaRequest(string SenhaAtual, string NovaSenha);

[ApiController]
[Route("api/v1/auth")]
public class AuthController(AuthService auth, AuditoriaService auditoria, AppDbContext db) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req, CancellationToken ct)
    {
        var res = await auth.LoginAsync(req.Email, req.Senha, ct);
        if (!res.Sucesso)
            return Unauthorized(new { erro = res.Erro });

        return Ok(new { token = res.Token, expiraEm = res.ExpiraEm, usuario = res.Usuario });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UsuarioResumoDto>> Me(CancellationToken ct)
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(idStr, out var id)) return Unauthorized();
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return u is null ? Unauthorized() : Ok(AuthService.ParaDto(u));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("usuarios")]
    public async Task<List<UsuarioResumoDto>> ListarUsuarios(CancellationToken ct) =>
        await db.Usuarios.AsNoTracking()
            .OrderBy(u => u.Nome)
            .Select(u => new UsuarioResumoDto(u.Id, u.Nome, u.Email, u.Perfil.ToString(), u.Ativo, u.CriadoEm, u.UltimoAcessoEm))
            .ToListAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPost("usuarios")]
    public async Task<ActionResult<UsuarioResumoDto>> CriarUsuario([FromBody] CriarUsuarioRequest req, CancellationToken ct)
    {
        var nome = (req.Nome ?? "").Trim();
        var email = (req.Email ?? "").Trim().ToLowerInvariant();
        if (nome.Length < 2) return BadRequest(new { erro = "Informe o nome completo." });
        if (email.Length < 3 || email.Any(char.IsWhiteSpace))
            return BadRequest(new { erro = "Informe um login ou e-mail válido (mínimo 3 caracteres, sem espaços)." });
        if (string.IsNullOrWhiteSpace(req.Senha) || req.Senha.Length < 8)
            return BadRequest(new { erro = "A senha deve ter pelo menos 8 caracteres." });

        if (await db.Usuarios.AnyAsync(u => u.Email == email, ct))
            return Conflict(new { erro = "Já existe um usuário com este e-mail." });

        var usuario = new Usuario
        {
            Nome = nome,
            Email = email,
            Perfil = req.Perfil,
            Ativo = true,
            CriadoEm = DateTime.UtcNow,
        };
        usuario.SenhaHash = auth.HashSenha(usuario, req.Senha);
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "CriarUsuario",
            "Usuario",
            new { usuario.Id, usuario.Email, Perfil = usuario.Perfil.ToString() },
            ct);

        return CreatedAtAction(nameof(ListarUsuarios), AuthService.ParaDto(usuario));
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("usuarios/{id:guid}")]
    public async Task<ActionResult<UsuarioResumoDto>> AtualizarUsuario(Guid id, [FromBody] AtualizarUsuarioRequest req, CancellationToken ct)
    {
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null) return NotFound(new { erro = "Usuário não encontrado." });

        var nome = (req.Nome ?? "").Trim();
        if (nome.Length < 2) return BadRequest(new { erro = "Informe o nome completo." });

        if (!string.IsNullOrWhiteSpace(req.NovaSenha))
        {
            if (req.NovaSenha.Length < 8)
                return BadRequest(new { erro = "A nova senha deve ter pelo menos 8 caracteres." });
            usuario.SenhaHash = auth.HashSenha(usuario, req.NovaSenha);
        }

        usuario.Nome = nome;
        usuario.Perfil = req.Perfil;
        usuario.Ativo = req.Ativo;
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            User.FindFirstValue(ClaimTypes.Email) ?? "sistema",
            User.FindFirstValue(ClaimTypes.Role) ?? "Admin",
            "AtualizarUsuario",
            "Usuario",
            new { usuario.Id, usuario.Email, Perfil = usuario.Perfil.ToString(), usuario.Ativo },
            ct);

        return Ok(AuthService.ParaDto(usuario));
    }

    [Authorize]
    [HttpPut("alterar-senha")]
    public async Task<IActionResult> AlterarSenha([FromBody] AlterarSenhaRequest req, CancellationToken ct)
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(idStr, out var id)) return Unauthorized();

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null) return Unauthorized();

        if (!auth.VerificarSenha(usuario, req.SenhaAtual))
            return BadRequest(new { erro = "Senha atual incorreta." });

        if (string.IsNullOrWhiteSpace(req.NovaSenha) || req.NovaSenha.Length < 8)
            return BadRequest(new { erro = "A nova senha deve ter pelo menos 8 caracteres." });

        usuario.SenhaHash = auth.HashSenha(usuario, req.NovaSenha);
        await db.SaveChangesAsync(ct);

        return Ok(new { mensagem = "Senha alterada com sucesso." });
    }
}
