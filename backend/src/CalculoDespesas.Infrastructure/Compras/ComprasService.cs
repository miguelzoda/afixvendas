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

    public async Task<DashboardComprasDto> ObterDashboardAsync(
        StatusProjetoCompra? status,
        string? cliente,
        int? meses,
        CancellationToken ct)
    {
        var query = db.ProjetosCompras.AsNoTracking()
            .Include(p => p.Lancamentos)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(cliente))
        {
            var termo = cliente.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.ClienteNome.ToLower().Contains(termo) ||
                (p.ClienteCnpj != null && p.ClienteCnpj.ToLower().Contains(termo)) ||
                p.Titulo.ToLower().Contains(termo) ||
                (p.CodigoProjeto != null && p.CodigoProjeto.ToLower().Contains(termo)));
        }

        DateTime? cutoff = meses is > 0 ? DateTime.UtcNow.AddMonths(-meses.Value) : null;
        var projetos = await query.ToListAsync(ct);

        if (cutoff.HasValue)
        {
            projetos = projetos
                .Where(p => p.AtualizadoEm >= cutoff.Value || p.Lancamentos.Any(l => l.DataDespesa >= cutoff.Value))
                .ToList();
        }

        decimal montanteOrcado = 0m;
        decimal realComprasGeral = 0m;
        decimal realAppGeral = 0m;
        decimal totalEconomias = 0m;
        decimal totalPerdas = 0m;
        int projetosEstouro = 0;
        int qtdCompras = 0;
        int qtdApp = 0;

        var desempenho = new List<DesempenhoProjetoCompraDto>(projetos.Count);
        var todosLancs = new List<(ProjetoCompra Projeto, LancamentoCompra Lanc)>();

        foreach (var p in projetos)
        {
            var lancsPeriodo = cutoff.HasValue
                ? p.Lancamentos.Where(l => l.DataDespesa >= cutoff.Value).ToList()
                : p.Lancamentos;

            decimal orcado = Math.Round(
                p.BudgetAereo + p.BudgetHospedagem + p.BudgetVeiculoCombustivel +
                p.BudgetAlimentacao + p.BudgetPlacasInsumos + p.BudgetOutros,
                2,
                MidpointRounding.AwayFromZero);

            decimal rCompras = Math.Round(
                lancsPeriodo.Where(l => l.Origem == OrigemLancamentoCompra.Compras).Sum(l => l.Valor),
                2,
                MidpointRounding.AwayFromZero);
            decimal rApp = Math.Round(
                lancsPeriodo.Where(l => l.Origem == OrigemLancamentoCompra.AppTecnicos).Sum(l => l.Valor),
                2,
                MidpointRounding.AwayFromZero);
            decimal rTotal = rCompras + rApp;
            decimal saldo = Math.Round(orcado - rTotal, 2, MidpointRounding.AwayFromZero);
            decimal pct = orcado > 0m
                ? Math.Round((rTotal / orcado) * 100m, 1, MidpointRounding.AwayFromZero)
                : (rTotal > 0m ? 100m : 0m);

            montanteOrcado += orcado;
            realComprasGeral += rCompras;
            realAppGeral += rApp;

            if (saldo < 0m)
            {
                projetosEstouro++;
                totalPerdas += Math.Abs(saldo);
            }
            else if (saldo > 0m && (p.Status == StatusProjetoCompra.Encerrado || rTotal > 0m))
            {
                totalEconomias += saldo;
            }

            qtdCompras += lancsPeriodo.Count(l => l.Origem == OrigemLancamentoCompra.Compras);
            qtdApp += lancsPeriodo.Count(l => l.Origem == OrigemLancamentoCompra.AppTecnicos);

            desempenho.Add(new DesempenhoProjetoCompraDto(
                p.Id,
                p.Titulo,
                p.ClienteNome,
                p.ClienteCnpj,
                p.CodigoProjeto,
                p.Status,
                orcado,
                rCompras,
                rApp,
                rTotal,
                saldo,
                pct,
                lancsPeriodo.Count,
                p.AtualizadoEm));

            foreach (var l in lancsPeriodo)
                todosLancs.Add((p, l));
        }

        decimal montanteRealizado = Math.Round(realComprasGeral + realAppGeral, 2, MidpointRounding.AwayFromZero);
        decimal saldoLiquidoGeral = Math.Round(montanteOrcado - montanteRealizado, 2, MidpointRounding.AwayFromZero);
        decimal pctGeral = montanteOrcado > 0m
            ? Math.Round((montanteRealizado / montanteOrcado) * 100m, 1, MidpointRounding.AwayFromZero)
            : (montanteRealizado > 0m ? 100m : 0m);

        var porCategoria = CalculadoraCompras.OrdemCaixinhas.Select(item =>
        {
            decimal orcadoCat = Math.Round(
                projetos.Sum(p => CalculadoraCompras.BudgetDaCategoria(p, item.Categoria)),
                2,
                MidpointRounding.AwayFromZero);
            var itensCat = todosLancs.Where(x => x.Lanc.Categoria == item.Categoria).Select(x => x.Lanc).ToList();
            decimal rc = Math.Round(itensCat.Where(l => l.Origem == OrigemLancamentoCompra.Compras).Sum(l => l.Valor), 2, MidpointRounding.AwayFromZero);
            decimal ra = Math.Round(itensCat.Where(l => l.Origem == OrigemLancamentoCompra.AppTecnicos).Sum(l => l.Valor), 2, MidpointRounding.AwayFromZero);
            decimal rt = rc + ra;
            decimal saldoCat = Math.Round(orcadoCat - rt, 2, MidpointRounding.AwayFromZero);
            decimal pctCat = orcadoCat > 0m
                ? Math.Round((rt / orcadoCat) * 100m, 1, MidpointRounding.AwayFromZero)
                : (rt > 0m ? 100m : 0m);
            return new ResumoCategoriaDashboardDto(item.Categoria, item.Rotulo, orcadoCat, rc, ra, rt, saldoCat, pctCat);
        }).ToList();

        var evolucaoMensal = todosLancs
            .GroupBy(x => new { x.Lanc.DataDespesa.Year, x.Lanc.DataDespesa.Month })
            .OrderBy(g => g.Key.Year)
            .ThenBy(g => g.Key.Month)
            .TakeLast(12)
            .Select(g =>
            {
                decimal rc = Math.Round(g.Where(x => x.Lanc.Origem == OrigemLancamentoCompra.Compras).Sum(x => x.Lanc.Valor), 2, MidpointRounding.AwayFromZero);
                decimal ra = Math.Round(g.Where(x => x.Lanc.Origem == OrigemLancamentoCompra.AppTecnicos).Sum(x => x.Lanc.Valor), 2, MidpointRounding.AwayFromZero);
                return new EvolucaoMensalCompraDto(
                    $"{g.Key.Year:D4}-{g.Key.Month:D2}",
                    $"{g.Key.Month:D2}/{g.Key.Year % 100:D2}",
                    rc,
                    ra,
                    rc + ra,
                    g.Count());
            })
            .ToList();

        var porTecnicoApp = todosLancs
            .Where(x => x.Lanc.Origem == OrigemLancamentoCompra.AppTecnicos)
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Lanc.Fornecedor) ? "Técnico Campo" : x.Lanc.Fornecedor.Trim())
            .Select(g =>
            {
                var catPrincipal = g
                    .GroupBy(x => x.Lanc.Categoria)
                    .OrderByDescending(cg => cg.Sum(x => x.Lanc.Valor))
                    .Select(cg => CalculadoraCompras.Rotulo(cg.Key))
                    .FirstOrDefault() ?? "Outros";
                return new DespesaPorTecnicoAppDto(
                    g.Key,
                    Math.Round(g.Sum(x => x.Lanc.Valor), 2, MidpointRounding.AwayFromZero),
                    g.Count(),
                    catPrincipal);
            })
            .OrderByDescending(t => t.Total)
            .ToList();

        var lancamentosCampoRecentes = todosLancs
            .Where(x => x.Lanc.Origem == OrigemLancamentoCompra.AppTecnicos)
            .OrderByDescending(x => x.Lanc.DataDespesa)
            .ThenByDescending(x => x.Lanc.CriadoEm)
            .Take(15)
            .Select(x => new LancamentoCampoRecenteDto(
                x.Lanc.Id,
                x.Projeto.Id,
                x.Projeto.Titulo,
                x.Projeto.ClienteNome,
                x.Lanc.DataDespesa,
                CalculadoraCompras.Rotulo(x.Lanc.Categoria),
                x.Lanc.Descricao,
                x.Lanc.Fornecedor,
                x.Lanc.NumeroNfOuRecibo,
                x.Lanc.Valor))
            .ToList();

        return new DashboardComprasDto(
            projetos.Count,
            projetos.Count(p => p.Status == StatusProjetoCompra.Aberto),
            projetos.Count(p => p.Status == StatusProjetoCompra.EmExecucao),
            projetos.Count(p => p.Status == StatusProjetoCompra.Encerrado),
            projetosEstouro,
            Math.Round(montanteOrcado, 2, MidpointRounding.AwayFromZero),
            montanteRealizado,
            Math.Round(realComprasGeral, 2, MidpointRounding.AwayFromZero),
            Math.Round(realAppGeral, 2, MidpointRounding.AwayFromZero),
            saldoLiquidoGeral,
            Math.Round(totalEconomias, 2, MidpointRounding.AwayFromZero),
            Math.Round(totalPerdas, 2, MidpointRounding.AwayFromZero),
            pctGeral,
            qtdCompras,
            qtdApp,
            integracaoApp.Configurada,
            porCategoria,
            evolucaoMensal,
            desempenho.OrderByDescending(d => d.Saldo).ToList(),
            porTecnicoApp,
            lancamentosCampoRecentes);
    }

    public async Task<HistoricoClienteComprasDto?> ObterHistoricoClienteAsync(Guid projetoId, CancellationToken ct)
    {
        var atual = await db.ProjetosCompras.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projetoId, ct);
        if (atual is null) return null;

        string cnpjDigitos = SomenteDigitos(atual.ClienteCnpj);
        string nomeNorm = (atual.ClienteNome ?? "").Trim().ToLowerInvariant();

        var todosProjetos = await db.ProjetosCompras.AsNoTracking()
            .Include(p => p.Lancamentos)
            .Where(p => p.Id != projetoId)
            .OrderByDescending(p => p.AtualizadoEm)
            .ToListAsync(ct);

        var projetosAnteriores = todosProjetos
            .Where(p => MesmoCliente(p.ClienteCnpj, p.ClienteNome, cnpjDigitos, nomeNorm))
            .Select(p => MapResumo(p, p.Lancamentos))
            .ToList();

        var todosOrcamentos = await db.OrcamentosServicos.AsNoTracking()
            .OrderByDescending(o => o.AnoReferencia)
            .ThenByDescending(o => o.AtualizadoEm)
            .Take(250)
            .ToListAsync(ct);

        var orcamentosPassados = todosOrcamentos
            .Where(o =>
                (atual.OrcamentoServicoId.HasValue && o.Id == atual.OrcamentoServicoId.Value) ||
                MesmoCliente(o.ClienteCnpj, o.ClienteNome, cnpjDigitos, nomeNorm))
            .Take(25)
            .Select(o => new OrcamentoPassadoClienteDto(
                o.Id,
                o.Revisao,
                o.AnoReferencia,
                o.Titulo,
                o.ClienteNome,
                o.ClienteCnpj,
                o.Status.ToString(),
                o.TotalProposta,
                o.TotalViagem,
                o.UnidadesViagem,
                o.AtualizadoEm))
            .ToList();

        return new HistoricoClienteComprasDto(
            atual.ClienteNome ?? "",
            atual.ClienteCnpj,
            projetosAnteriores,
            orcamentosPassados);
    }

    private static string SomenteDigitos(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? "" : new string(valor.Where(char.IsDigit).ToArray());

    private static bool MesmoCliente(string? cnpj, string? nome, string cnpjAlvo, string nomeAlvo)
    {
        if (cnpjAlvo.Length == 14 && SomenteDigitos(cnpj) == cnpjAlvo)
            return true;
        return !string.IsNullOrWhiteSpace(nomeAlvo) &&
               string.Equals((nome ?? "").Trim().ToLowerInvariant(), nomeAlvo, StringComparison.Ordinal);
    }
}
