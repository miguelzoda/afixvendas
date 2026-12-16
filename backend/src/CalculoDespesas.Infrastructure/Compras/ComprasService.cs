using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Infrastructure.Compras;

public class ComprasService(
    AppDbContext db,
    IIntegracaoDespesasTecnicos integracaoApp,
    AuditoriaService auditoria)
{
    public async Task<List<ProjetoCompraResumoDto>> ListarProjetosAsync(
        string? busca,
        StatusProjetoCompra? status,
        CancellationToken ct)
    {
        var query = db.ProjetosCompras.AsNoTracking()
            .Include(p => p.Lancamentos)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var t = busca.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Titulo.ToLower().Contains(t) ||
                p.ClienteNome.ToLower().Contains(t) ||
                (p.CodigoProjeto != null && p.CodigoProjeto.ToLower().Contains(t)));
        }

        var projetos = await query.OrderByDescending(p => p.AtualizadoEm).Take(200).ToListAsync(ct);
        return projetos.Select(p => MapResumo(p, p.Lancamentos)).ToList();
    }

    public async Task<ProjetoCompraDetalheDto?> ObterDetalheAsync(Guid id, CancellationToken ct)
    {
        var p = await db.ProjetosCompras.AsNoTracking()
            .Include(x => x.Lancamentos)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        return p is null ? null : MapDetalhe(p);
    }

    public async Task<ProjetoCompraDetalheDto> CriarProjetoAsync(
        CriarProjetoCompraRequest req,
        string usuarioEmail,
        string perfil,
        CancellationToken ct)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(req.Titulo)) erros.Add("Título do projeto é obrigatório.");
        if (string.IsNullOrWhiteSpace(req.ClienteNome)) erros.Add("Nome do cliente é obrigatório.");
        if (req.BudgetAereo < 0 || req.BudgetHospedagem < 0 || req.BudgetVeiculoCombustivel < 0 ||
            req.BudgetAlimentacao < 0 || req.BudgetPlacasInsumos < 0 || req.BudgetOutros < 0)
            erros.Add("Os budgets das caixinhas não podem ser negativos.");

        if (erros.Count > 0) throw new ValidacaoComprasException(erros);

        var agora = DateTime.UtcNow;
        var projeto = new ProjetoCompra
        {
            OrcamentoServicoId = req.OrcamentoServicoId,
            CodigoProjeto = string.IsNullOrWhiteSpace(req.CodigoProjeto) ? null : req.CodigoProjeto.Trim(),
            CrmDealId = string.IsNullOrWhiteSpace(req.CrmDealId) ? null : req.CrmDealId.Trim(),
            Titulo = req.Titulo.Trim(),
            ClienteNome = req.ClienteNome.Trim(),
            ClienteCnpj = string.IsNullOrWhiteSpace(req.ClienteCnpj) ? null : req.ClienteCnpj.Trim(),
            Status = StatusProjetoCompra.Aberto,
            BudgetAereo = Math.Round(req.BudgetAereo, 2, MidpointRounding.AwayFromZero),
            BudgetHospedagem = Math.Round(req.BudgetHospedagem, 2, MidpointRounding.AwayFromZero),
            BudgetVeiculoCombustivel = Math.Round(req.BudgetVeiculoCombustivel, 2, MidpointRounding.AwayFromZero),
            BudgetAlimentacao = Math.Round(req.BudgetAlimentacao, 2, MidpointRounding.AwayFromZero),
            BudgetPlacasInsumos = Math.Round(req.BudgetPlacasInsumos, 2, MidpointRounding.AwayFromZero),
            BudgetOutros = Math.Round(req.BudgetOutros, 2, MidpointRounding.AwayFromZero),
            CriadoPor = usuarioEmail,
            CriadoEm = agora,
            AtualizadoEm = agora,
        };

        db.ProjetosCompras.Add(projeto);

        if (req.OrcamentoServicoId.HasValue)
        {
            var orc = await db.OrcamentosServicos.FirstOrDefaultAsync(o => o.Id == req.OrcamentoServicoId.Value, ct);
            if (orc is not null)
            {
                orc.Status = StatusOrcamentoServico.EnviadoCompras;
                orc.AtualizadoEm = agora;
            }
        }

        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            usuarioEmail,
            perfil,
            "CriarProjetoCompra",
            "ProjetoCompra",
            new { projeto.Id, projeto.Titulo, projeto.CodigoProjeto, projeto.OrcamentoServicoId },
            ct);

        return MapDetalhe(projeto);
    }

    public async Task<ProjetoCompraDetalheDto?> AtualizarProjetoAsync(
        Guid id,
        AtualizarProjetoCompraRequest req,
        string usuarioEmail,
        string perfil,
        bool ehAdmin,
        CancellationToken ct)
    {
        var projeto = await db.ProjetosCompras.Include(p => p.Lancamentos).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (projeto is null) return null;

        bool querAlterarBudget = req.BudgetAereo.HasValue || req.BudgetHospedagem.HasValue ||
                                 req.BudgetVeiculoCombustivel.HasValue || req.BudgetAlimentacao.HasValue ||
                                 req.BudgetPlacasInsumos.HasValue || req.BudgetOutros.HasValue;

        if (querAlterarBudget && !ehAdmin)
            throw new ValidacaoComprasException(["Somente o administrador (Glauco) pode alterar o teto das caixinhas congeladas."]);

        if (req.CodigoProjeto is not null)
            projeto.CodigoProjeto = string.IsNullOrWhiteSpace(req.CodigoProjeto) ? null : req.CodigoProjeto.Trim();

        if (req.Status.HasValue)
            projeto.Status = req.Status.Value;

        if (req.BudgetAereo.HasValue) projeto.BudgetAereo = Math.Max(0m, Math.Round(req.BudgetAereo.Value, 2));
        if (req.BudgetHospedagem.HasValue) projeto.BudgetHospedagem = Math.Max(0m, Math.Round(req.BudgetHospedagem.Value, 2));
        if (req.BudgetVeiculoCombustivel.HasValue) projeto.BudgetVeiculoCombustivel = Math.Max(0m, Math.Round(req.BudgetVeiculoCombustivel.Value, 2));
        if (req.BudgetAlimentacao.HasValue) projeto.BudgetAlimentacao = Math.Max(0m, Math.Round(req.BudgetAlimentacao.Value, 2));
        if (req.BudgetPlacasInsumos.HasValue) projeto.BudgetPlacasInsumos = Math.Max(0m, Math.Round(req.BudgetPlacasInsumos.Value, 2));
        if (req.BudgetOutros.HasValue) projeto.BudgetOutros = Math.Max(0m, Math.Round(req.BudgetOutros.Value, 2));

        projeto.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            usuarioEmail,
            perfil,
            "AtualizarProjetoCompra",
            "ProjetoCompra",
            new { projeto.Id, projeto.CodigoProjeto, projeto.Status, querAlterarBudget },
            ct);

        return MapDetalhe(projeto);
    }

    public async Task<ProjetoCompraDetalheDto?> LancarDespesaAsync(
        Guid projetoId,
        CriarLancamentoCompraRequest req,
        string usuarioEmail,
        CancellationToken ct)
    {
        var projeto = await db.ProjetosCompras.Include(p => p.Lancamentos).FirstOrDefaultAsync(p => p.Id == projetoId, ct);
        if (projeto is null) return null;

        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(req.Descricao)) erros.Add("Descrição do lançamento é obrigatória.");
        if (req.Valor <= 0m) erros.Add("Valor do lançamento deve ser maior que zero.");
        if (erros.Count > 0) throw new ValidacaoComprasException(erros);

        var valorArred = Math.Round(req.Valor, 2, MidpointRounding.AwayFromZero);
        var (estoura, orcadoCat, aposCat, saldoApos) = CalculadoraCompras.VerificarEstouro(
            projeto, projeto.Lancamentos, req.Categoria, valorArred);

        if (estoura && string.IsNullOrWhiteSpace(req.JustificativaEstouro))
        {
            throw new ValidacaoComprasException([
                $"Este lançamento ultrapassa a caixinha \"{CalculadoraCompras.Rotulo(req.Categoria)}\" " +
                $"(Orçado R$ {orcadoCat:N2} · Total ficará R$ {aposCat:N2} · Saldo R$ {saldoApos:N2}). Informe a justificativa do estouro."
            ]);
        }

        var lancamento = new LancamentoCompra
        {
            ProjetoCompraId = projeto.Id,
            Categoria = req.Categoria,
            DataDespesa = req.DataDespesa == default ? DateTime.UtcNow : req.DataDespesa.ToUniversalTime(),
            Descricao = req.Descricao.Trim(),
            Fornecedor = string.IsNullOrWhiteSpace(req.Fornecedor) ? null : req.Fornecedor.Trim(),
            Valor = valorArred,
            NumeroNfOuRecibo = string.IsNullOrWhiteSpace(req.NumeroNfOuRecibo) ? null : req.NumeroNfOuRecibo.Trim(),
            Observacao = string.IsNullOrWhiteSpace(req.Observacao) ? null : req.Observacao.Trim(),
            JustificativaEstouro = string.IsNullOrWhiteSpace(req.JustificativaEstouro) ? null : req.JustificativaEstouro.Trim(),
            Origem = OrigemLancamentoCompra.Compras,
            LancadoPor = usuarioEmail,
            CriadoEm = DateTime.UtcNow,
        };

        db.LancamentosCompras.Add(lancamento);
        if (projeto.Status == StatusProjetoCompra.Aberto)
            projeto.Status = StatusProjetoCompra.EmExecucao;
        projeto.AtualizadoEm = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return MapDetalhe(projeto);
    }

    public async Task<ProjetoCompraDetalheDto?> ExcluirLancamentoAsync(
        Guid projetoId,
        Guid lancamentoId,
        bool ehAdmin,
        CancellationToken ct)
    {
        var projeto = await db.ProjetosCompras.Include(p => p.Lancamentos).FirstOrDefaultAsync(p => p.Id == projetoId, ct);
        if (projeto is null) return null;

        var item = projeto.Lancamentos.FirstOrDefault(l => l.Id == lancamentoId);
        if (item is null) return null;

        if (item.Origem == OrigemLancamentoCompra.AppTecnicos && !ehAdmin)
            throw new ValidacaoComprasException(["Lançamentos importados do App dos Técnicos não podem ser excluídos pelo perfil Compras."]);

        db.LancamentosCompras.Remove(item);
        projeto.Lancamentos.Remove(item);
        projeto.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return MapDetalhe(projeto);
    }

    public async Task<ResultadoSyncAppTecnicosDto?> SincronizarAppTecnicosAsync(
        Guid projetoId,
        string usuarioEmail,
        string perfil,
        CancellationToken ct)
    {
        var projeto = await db.ProjetosCompras.Include(p => p.Lancamentos).FirstOrDefaultAsync(p => p.Id == projetoId, ct);
        if (projeto is null) return null;

        if (string.IsNullOrWhiteSpace(projeto.CodigoProjeto))
            throw new ValidacaoComprasException(["Informe o Código do Projeto (ex.: OS/Projeto do ERP) antes de sincronizar com o App AFIX Despesas."]);

        if (!integracaoApp.Configurada)
        {
            return new ResultadoSyncAppTecnicosDto(
                false,
                0,
                0,
                0,
                "Conexão somente-leitura ConnectionStrings:AfixDespesasReadOnly não configurada no servidor.",
                MapDetalhe(projeto));
        }

        var externas = await integracaoApp.BuscarPorProjetoAsync(projeto.CodigoProjeto, ct);
        int importados = 0;
        int atualizados = 0;
        int ignorados = 0;

        foreach (var ext in externas)
        {
            if (ext.Valor <= 0m || string.IsNullOrWhiteSpace(ext.IdExterno))
            {
                ignorados++;
                continue;
            }

            var chaveExt = $"app:{ext.IdExterno.Trim()}";
            var categoria = MapeadorCategoriaDespesaApp.Classificar(ext.CodigoDespesa, ext.TipoDescricao);
            var valorArred = Math.Round(ext.Valor, 2, MidpointRounding.AwayFromZero);
            var existente = projeto.Lancamentos.FirstOrDefault(l => l.IdExterno == chaveExt);

            if (existente is null)
            {
                var novo = new LancamentoCompra
                {
                    ProjetoCompraId = projeto.Id,
                    Categoria = categoria,
                    DataDespesa = ext.DataDespesa.ToUniversalTime(),
                    Descricao = ext.Descricao.Trim(),
                    Fornecedor = string.IsNullOrWhiteSpace(ext.Funcionario) ? "Técnico Campo" : $"Téc. {ext.Funcionario.Trim()}",
                    Valor = valorArred,
                    NumeroNfOuRecibo = string.IsNullOrWhiteSpace(ext.NumeroRelatorio) ? null : $"Rel. {ext.NumeroRelatorio.Trim()}",
                    Observacao = $"Importado do App AFIX Despesas ({ext.TipoDescricao})",
                    Origem = OrigemLancamentoCompra.AppTecnicos,
                    IdExterno = chaveExt,
                    LancadoPor = usuarioEmail,
                    CriadoEm = DateTime.UtcNow,
                };
                db.LancamentosCompras.Add(novo);
                importados++;
            }
            else if (existente.Valor != valorArred || existente.Categoria != categoria || existente.Descricao != ext.Descricao.Trim())
            {
                existente.Valor = valorArred;
                existente.Categoria = categoria;
                existente.Descricao = ext.Descricao.Trim();
                existente.DataDespesa = ext.DataDespesa.ToUniversalTime();
                atualizados++;
            }
            else
            {
                ignorados++;
            }
        }

        if (importados > 0 || atualizados > 0)
        {
            if (projeto.Status == StatusProjetoCompra.Aberto)
                projeto.Status = StatusProjetoCompra.EmExecucao;
            projeto.AtualizadoEm = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            usuarioEmail,
            perfil,
            "SincronizarAppTecnicos",
            "ProjetoCompra",
            new { projeto.Id, projeto.CodigoProjeto, importados, atualizados, ignorados },
            ct);

        return new ResultadoSyncAppTecnicosDto(
            true,
            importados,
            atualizados,
            ignorados,
            $"Sincronização concluída: {importados} novo(s), {atualizados} atualizado(s), {ignorados} sem alteração.",
            MapDetalhe(projeto));
    }

    private static ProjetoCompraResumoDto MapResumo(ProjetoCompra p, IReadOnlyList<LancamentoCompra> lancamentos)
    {
        decimal orcado = Math.Round(
            p.BudgetAereo + p.BudgetHospedagem + p.BudgetVeiculoCombustivel +
            p.BudgetAlimentacao + p.BudgetPlacasInsumos + p.BudgetOutros,
            2,
            MidpointRounding.AwayFromZero);

        decimal realizado = Math.Round(lancamentos.Sum(l => l.Valor), 2, MidpointRounding.AwayFromZero);
        decimal saldo = Math.Round(orcado - realizado, 2, MidpointRounding.AwayFromZero);
        decimal pct = orcado > 0m
            ? Math.Round((realizado / orcado) * 100m, 1, MidpointRounding.AwayFromZero)
            : (realizado > 0m ? 100m : 0m);

        return new ProjetoCompraResumoDto(
            p.Id,
            p.OrcamentoServicoId,
            p.CodigoProjeto,
            p.CrmDealId,
            p.Titulo,
            p.ClienteNome,
            p.ClienteCnpj,
            p.Status,
            orcado,
            realizado,
            saldo,
            pct,
            lancamentos.Count,
            p.AtualizadoEm);
    }

    private static ProjetoCompraDetalheDto MapDetalhe(ProjetoCompra p)
    {
        var lancs = p.Lancamentos
            .OrderByDescending(l => l.DataDespesa)
            .ThenByDescending(l => l.CriadoEm)
            .Select(l => new LancamentoCompraDto(
                l.Id,
                l.Categoria,
                CalculadoraCompras.Rotulo(l.Categoria),
                l.DataDespesa,
                l.Descricao,
                l.Fornecedor,
                l.Valor,
                l.NumeroNfOuRecibo,
                l.Observacao,
                l.JustificativaEstouro,
                l.Origem,
                l.IdExterno,
                l.LancadoPor,
                l.CriadoEm))
            .ToList();

        return new ProjetoCompraDetalheDto(
            MapResumo(p, p.Lancamentos),
            CalculadoraCompras.CalcularCaixinhas(p, p.Lancamentos),
            lancs);
    }
}
