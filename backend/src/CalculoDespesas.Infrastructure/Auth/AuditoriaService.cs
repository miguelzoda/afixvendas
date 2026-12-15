using System.Text.Json;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Infrastructure.Data;

namespace CalculoDespesas.Infrastructure.Auth;

public class AuditoriaService(AppDbContext db)
{
    public async Task RegistrarAsync(string usuarioEmail, string perfil, string acao, string entidade, object? detalhes = null, CancellationToken ct = default)
    {
        db.AuditoriaLogs.Add(new AuditoriaLog
        {
            UsuarioEmail = usuarioEmail,
            Perfil = perfil,
            Acao = acao,
            Entidade = entidade,
            DetalhesJson = detalhes is null ? null : JsonSerializer.Serialize(detalhes),
            CriadoEm = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }
}
