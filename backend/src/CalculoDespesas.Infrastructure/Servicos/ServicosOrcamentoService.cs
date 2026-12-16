using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Infrastructure.Servicos;

public record SnapshotParametrosServicos(
    ParametrosComerciaisServicos Comercial,
    List<CargoMdo> Cargos,
    List<MatrizSetorPorte> Matrizes,
    List<ItemCatalogoPlaca> Placas,
    List<ItemCatalogoCivil> Civil);

public record OrcamentoServicoResumoDto(
    Guid Id,
    Guid? OrcamentoOrigemId,
    int Revisao,
    string Titulo,
    string? ClienteCnpj,
    string? ClienteNome,
    int SetorId,
    string SetorNome,
    string Status,
    decimal TotalServicos,
    decimal TotalExtras,
    decimal TotalProposta,
    bool RequerAprovacao,
    string? AprovadoPor,
    DateTime? AprovadoEm,
    string CriadoPor,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public record OrcamentoServicoDetalheDto(
    OrcamentoServicoResumoDto Resumo,
    CalculoServicosRequest Request,
    CalculoServicosResponse Response);

public class ServicosOrcamentoService(AppDbContext db, AuditoriaService auditoria)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<SnapshotParametrosServicos> ObterReferenciasAsync(CancellationToken ct)
    {
        var comercial = await db.ParametrosComerciaisServicos.AsNoTracking().FirstAsync(ct);
        var cargos = await db.CargosMdo.AsNoTracking().Where(c => c.Ativo).OrderBy(c => c.Id).ToListAsync(ct);
        var matrizes = await db.MatrizesSetorPorte.AsNoTracking().OrderBy(m => m.SetorId).ThenBy(m => m.OrdemFaixa).ToListAsync(ct);
        var placas = await db.CatalogoPlacas.AsNoTracking().Where(p => p.Ativo).OrderBy(p => p.Id).ToListAsync(ct);
        var civil = await db.CatalogoCivil.AsNoTracking().Where(c => c.Ativo).OrderBy(c => c.Id).ToListAsync(ct);
        return new(comercial, cargos, matrizes, placas, civil);
    }

    public async Task<CalculoServicosResponse> CalcularAsync(CalculoServicosRequest req, CancellationToken ct)
    {
        var refs = await ObterReferenciasAsync(ct);
        return CalculadoraServicos.Calcular(req, refs.Comercial, refs.Cargos, refs.Matrizes, refs.Placas, refs.Civil);
    }

    public async Task<List<OrcamentoServicoResumoDto>> ListarAsync(CancellationToken ct)
    {
        var lista = await db.OrcamentosServicos.AsNoTracking()
            .OrderByDescending(o => o.AtualizadoEm)
            .Take(200)
            .ToListAsync(ct);

        return lista.Select(ParaResumo).ToList();
    }

    public async Task<OrcamentoServicoDetalheDto?> ObterDetalheAsync(Guid id, CancellationToken ct)
    {
        var entity = await db.OrcamentosServicos.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, ct);
        if (entity is null) return null;

        var req = JsonSerializer.Deserialize<CalculoServicosRequest>(entity.RequestJson, JsonOpts)!;
        var resp = JsonSerializer.Deserialize<CalculoServicosResponse>(entity.ResponseJson, JsonOpts)!;
        return new(ParaResumo(entity), req, resp);
    }

    public async Task<OrcamentoServicoDetalheDto> SalvarAsync(
        CalculoServicosRequest req,
        Guid? id,
        string usuarioEmail,
        CancellationToken ct)
    {
        var refs = await ObterReferenciasAsync(ct);
        var resp = CalculadoraServicos.Calcular(req, refs.Comercial, refs.Cargos, refs.Matrizes, refs.Placas, refs.Civil);
        var agora = DateTime.UtcNow;

        OrcamentoServico entity;
        if (id.HasValue && await db.OrcamentosServicos.FirstOrDefaultAsync(o => o.Id == id.Value, ct) is { } existente)
        {
            if (existente.Status is StatusOrcamentoServico.Aprovado or StatusOrcamentoServico.EnviadoCompras)
                throw new InvalidOperationException("Orçamento já aprovado/enviado não pode ser sobrescrito. Crie uma nova revisão.");

            entity = existente;
            entity.AtualizadoEm = agora;
        }
        else
        {
            entity = new OrcamentoServico
            {
                Id = id ?? Guid.NewGuid(),
                Revisao = 1,
                CriadoPor = usuarioEmail,
                CriadoEm = agora,
                AtualizadoEm = agora,
            };
            db.OrcamentosServicos.Add(entity);
        }

        entity.Titulo = string.IsNullOrWhiteSpace(req.Titulo)
            ? (!string.IsNullOrWhiteSpace(req.RazaoSocial) ? req.RazaoSocial.Trim() : "Orçamento de Serviços")
            : req.Titulo.Trim();
        entity.ClienteCnpj = req.Cnpj;
        entity.ClienteNome = req.RazaoSocial;
        entity.SetorId = req.SetorId;
        entity.TotalServicos = resp.ResumoComercial.SubtotalServicosArredondado;
        entity.TotalExtras = resp.ResumoComercial.SubtotalExtras;
        entity.TotalProposta = resp.ResumoComercial.TotalProposta;
        entity.RequerAprovacao = resp.RequerAprovacaoGlauco;
        entity.RequestJson = JsonSerializer.Serialize(req, JsonOpts);
        entity.ResponseJson = JsonSerializer.Serialize(resp, JsonOpts);
        entity.SnapshotParametrosJson = JsonSerializer.Serialize(refs, JsonOpts);

        await db.SaveChangesAsync(ct);
        return new(ParaResumo(entity), req, resp);
    }

    public async Task<OrcamentoServicoDetalheDto?> DuplicarRevisaoAsync(Guid origemId, string usuarioEmail, CancellationToken ct)
    {
        var orig = await db.OrcamentosServicos.AsNoTracking().FirstOrDefaultAsync(o => o.Id == origemId, ct);
        if (orig is null) return null;

        var rootId = orig.OrcamentoOrigemId ?? orig.Id;
        var maxRev = await db.OrcamentosServicos
            .Where(o => o.Id == rootId || o.OrcamentoOrigemId == rootId)
            .MaxAsync(o => o.Revisao, ct);

        var req = JsonSerializer.Deserialize<CalculoServicosRequest>(orig.RequestJson, JsonOpts)!;
        var refs = await ObterReferenciasAsync(ct);
        var resp = CalculadoraServicos.Calcular(req, refs.Comercial, refs.Cargos, refs.Matrizes, refs.Placas, refs.Civil);
        var agora = DateTime.UtcNow;

        var nova = new OrcamentoServico
        {
            Id = Guid.NewGuid(),
            OrcamentoOrigemId = rootId,
            Revisao = maxRev + 1,
            Titulo = orig.Titulo,
            ClienteCnpj = orig.ClienteCnpj,
            ClienteNome = orig.ClienteNome,
            SetorId = orig.SetorId,
            Status = StatusOrcamentoServico.Rascunho,
            TotalServicos = resp.ResumoComercial.SubtotalServicosArredondado,
            TotalExtras = resp.ResumoComercial.SubtotalExtras,
            TotalProposta = resp.ResumoComercial.TotalProposta,
            RequerAprovacao = resp.RequerAprovacaoGlauco,
            CriadoPor = usuarioEmail,
            CriadoEm = agora,
            AtualizadoEm = agora,
            RequestJson = JsonSerializer.Serialize(req, JsonOpts),
            ResponseJson = JsonSerializer.Serialize(resp, JsonOpts),
            SnapshotParametrosJson = JsonSerializer.Serialize(refs, JsonOpts),
        };
        db.OrcamentosServicos.Add(nova);
        await db.SaveChangesAsync(ct);
        return new(ParaResumo(nova), req, resp);
    }

    public async Task<OrcamentoServicoResumoDto?> SolicitarAprovacaoAsync(Guid id, string usuarioEmail, string perfil, CancellationToken ct)
    {
        var entity = await db.OrcamentosServicos.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (entity is null) return null;

        entity.Status = StatusOrcamentoServico.AguardandoAprovacao;
        entity.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(usuarioEmail, perfil, "SolicitarAprovacaoServico", "OrcamentoServico", new { entity.Id, entity.TotalProposta }, ct);
        return ParaResumo(entity);
    }

    public async Task<OrcamentoServicoResumoDto?> AprovarAsync(Guid id, string adminEmail, CancellationToken ct)
    {
        var entity = await db.OrcamentosServicos.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (entity is null) return null;

        entity.Status = StatusOrcamentoServico.Aprovado;
        entity.AprovadoPor = adminEmail;
        entity.AprovadoEm = DateTime.UtcNow;
        entity.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(adminEmail, "Admin", "AprovarOrcamentoServico", "OrcamentoServico", new { entity.Id, entity.TotalProposta }, ct);
        return ParaResumo(entity);
    }

    private static OrcamentoServicoResumoDto ParaResumo(OrcamentoServico o) => new(
        o.Id,
        o.OrcamentoOrigemId,
        o.Revisao,
        o.Titulo,
        o.ClienteCnpj,
        o.ClienteNome,
        o.SetorId,
        CnaeSetorMapper.NomeSetor(o.SetorId),
        o.Status.ToString(),
        o.TotalServicos,
        o.TotalExtras,
        o.TotalProposta,
        o.RequerAprovacao,
        o.AprovadoPor,
        o.AprovadoEm,
        o.CriadoPor,
        o.CriadoEm,
        o.AtualizadoEm);
}
