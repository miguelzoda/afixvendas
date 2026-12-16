using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Domain.Operacoes;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Compras;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Infrastructure.Operacoes;

public class LogisticaService(
    AppDbContext db,
    ComprasService compras,
    AuditoriaService auditoria)
{
    public async Task<List<TecnicoCapacidadeDto>> ListarEquipeAsync(CancellationToken ct)
    {
        var tecnicos = await db.TecnicosLogistica.AsNoTracking()
            .OrderByDescending(t => t.Ativo)
            .ThenBy(t => t.Nome)
            .ToListAsync(ct);

        var alocacoes = await db.AlocacoesLogistica.AsNoTracking()
            .Include(a => a.Membros)
            .Where(a => a.Status != StatusAlocacaoLogistica.Cancelado && a.Status != StatusAlocacaoLogistica.Concluido)
            .ToListAsync(ct);

        var hoje = DateTime.UtcNow.Date;
        var fim30d = hoje.AddDays(29);
        int diasUteisJanela = ContarDiasUteis(hoje, fim30d);

        return tecnicos.Select(t =>
        {
            var minhas = alocacoes
                .Where(a => a.Membros.Any(m => m.TecnicoLogisticaId == t.Id))
                .OrderBy(a => a.DataInicio)
                .ToList();

            var atual = minhas.FirstOrDefault(a =>
                a.Status == StatusAlocacaoLogistica.EmCampo ||
                (a.DataInicio.Date <= hoje && a.DataFim.Date >= hoje));

            var proxima = minhas.FirstOrDefault(a => a.DataInicio.Date > hoje && a.Id != atual?.Id);

            int dias30d = ContarDiasUteisAlocados(minhas, hoje, fim30d);
            decimal ocupPct = diasUteisJanela > 0
                ? Math.Min(100m, Math.Round((dias30d / (decimal)diasUteisJanela) * 100m, 1, MidpointRounding.AwayFromZero))
                : 0m;

            string situacao = !t.Ativo
                ? "Inativo"
                : atual is not null
                    ? "Em Campo"
                    : "Disponível";

            return new TecnicoCapacidadeDto(
                t.Id,
                t.Nome,
                t.Cargo,
                t.Especialidade,
                t.BaseCidade,
                t.BaseUf,
                t.Ativo,
                t.CustoDiarioEstimado,
                t.Observacoes,
                situacao,
                atual?.TituloProjeto,
                atual is not null ? $"{atual.Cidade}/{atual.Uf}" : null,
                atual?.Atividade,
                proxima?.TituloProjeto,
                proxima?.DataInicio,
                dias30d,
                ocupPct);
        }).ToList();
    }

    public async Task<TecnicoCapacidadeDto?> SalvarTecnicoAsync(
        Guid? id,
        SalvarTecnicoLogisticaRequest req,
        string usuarioEmail,
        string perfil,
        CancellationToken ct)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(req.Nome)) erros.Add("Nome do técnico é obrigatório.");
        if (string.IsNullOrWhiteSpace(req.Cargo)) erros.Add("Cargo é obrigatório.");
        if (req.CustoDiarioEstimado < 0m) erros.Add("Custo diário não pode ser negativo.");
        if (erros.Count > 0) throw new ValidacaoLogisticaException(erros);

        var agora = DateTime.UtcNow;
        TecnicoLogistica entidade;
        if (id.HasValue)
        {
            var existente = await db.TecnicosLogistica.FirstOrDefaultAsync(t => t.Id == id.Value, ct);
            if (existente is null) return null;
            entidade = existente;
        }
        else
        {
            entidade = new TecnicoLogistica { CriadoEm = agora };
            db.TecnicosLogistica.Add(entidade);
        }

        entidade.Nome = req.Nome.Trim();
        entidade.Cargo = req.Cargo.Trim();
        entidade.Especialidade = string.IsNullOrWhiteSpace(req.Especialidade) ? "Inventário" : req.Especialidade.Trim();
        entidade.BaseCidade = string.IsNullOrWhiteSpace(req.BaseCidade) ? "São Paulo" : req.BaseCidade.Trim();
        entidade.BaseUf = string.IsNullOrWhiteSpace(req.BaseUf) ? "SP" : req.BaseUf.Trim().ToUpperInvariant();
        entidade.Ativo = req.Ativo;
        entidade.CustoDiarioEstimado = Math.Round(req.CustoDiarioEstimado, 2, MidpointRounding.AwayFromZero);
        entidade.Observacoes = string.IsNullOrWhiteSpace(req.Observacoes) ? null : req.Observacoes.Trim();
        entidade.AtualizadoEm = agora;

        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            usuarioEmail,
            perfil,
            id.HasValue ? "AtualizarTecnicoLogistica" : "CriarTecnicoLogistica",
            "TecnicoLogistica",
            new { entidade.Id, entidade.Nome, entidade.Cargo, entidade.Ativo },
            ct);

        var lista = await ListarEquipeAsync(ct);
        return lista.FirstOrDefault(x => x.Id == entidade.Id);
    }

    public async Task<bool> ExcluirTecnicoAsync(Guid id, CancellationToken ct)
    {
        var t = await db.TecnicosLogistica.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return false;

        var vinculos = await db.AlocacoesLogisticaMembros.Where(m => m.TecnicoLogisticaId == id).ToListAsync(ct);
        if (vinculos.Count > 0)
            db.AlocacoesLogisticaMembros.RemoveRange(vinculos);

        db.TecnicosLogistica.Remove(t);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<List<AlocacaoLogisticaDto>> ListarAlocacoesAsync(
        StatusAlocacaoLogistica? status,
        string? busca,
        CancellationToken ct)
    {
        var query = db.AlocacoesLogistica.AsNoTracking()
            .Include(a => a.Membros)
            .AsQueryable();

        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var t = busca.Trim().ToLowerInvariant();
            query = query.Where(a =>
                a.TituloProjeto.ToLower().Contains(t) ||
                a.ClienteNome.ToLower().Contains(t) ||
                a.Cidade.ToLower().Contains(t) ||
                a.Atividade.ToLower().Contains(t) ||
                (a.CodigoProjeto != null && a.CodigoProjeto.ToLower().Contains(t)));
        }

        var lista = await query.OrderBy(a => a.DataInicio).ToListAsync(ct);
        return await MapAlocacoesAsync(lista, ct);
    }

    public async Task<AlocacaoLogisticaDto?> SalvarAlocacaoAsync(
        Guid? id,
        SalvarAlocacaoLogisticaRequest req,
        string usuarioEmail,
        string perfil,
        CancellationToken ct)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(req.TituloProjeto)) erros.Add("Título do projeto é obrigatório.");
        if (string.IsNullOrWhiteSpace(req.ClienteNome)) erros.Add("Cliente é obrigatório.");
        if (string.IsNullOrWhiteSpace(req.Cidade)) erros.Add("Cidade é obrigatória.");
        if (req.DataFim.Date < req.DataInicio.Date) erros.Add("Data final deve ser maior ou igual à data inicial.");
        if (erros.Count > 0) throw new ValidacaoLogisticaException(erros);

        var uf = string.IsNullOrWhiteSpace(req.Uf) ? "SP" : req.Uf.Trim().ToUpperInvariant();
        var mun = BaseIbgeOffline.Buscar(req.Cidade, uf);

        var agora = DateTime.UtcNow;
        AlocacaoLogistica entidade;
        if (id.HasValue)
        {
            var existente = await db.AlocacoesLogistica.Include(a => a.Membros).FirstOrDefaultAsync(a => a.Id == id.Value, ct);
            if (existente is null) return null;
            entidade = existente;
            db.AlocacoesLogisticaMembros.RemoveRange(entidade.Membros);
            entidade.Membros.Clear();
        }
        else
        {
            entidade = new AlocacaoLogistica { CriadoPor = usuarioEmail, CriadoEm = agora };
            db.AlocacoesLogistica.Add(entidade);
        }

        entidade.ProjetoCompraId = req.ProjetoCompraId;
        entidade.CodigoProjeto = string.IsNullOrWhiteSpace(req.CodigoProjeto) ? null : req.CodigoProjeto.Trim();
        entidade.TituloProjeto = req.TituloProjeto.Trim();
        entidade.ClienteNome = req.ClienteNome.Trim();
        entidade.Atividade = string.IsNullOrWhiteSpace(req.Atividade) ? "Inventário Físico" : req.Atividade.Trim();
        entidade.Cidade = mun?.Nome ?? req.Cidade.Trim();
        entidade.Uf = mun?.Uf ?? uf;
        entidade.Lat = mun?.Lat;
        entidade.Lon = mun?.Lon;
        entidade.DataInicio = req.DataInicio.Date.ToUniversalTime();
        entidade.DataFim = req.DataFim.Date.ToUniversalTime();
        entidade.Status = req.Status;
        entidade.Observacoes = string.IsNullOrWhiteSpace(req.Observacoes) ? null : req.Observacoes.Trim();
        entidade.AtualizadoEm = agora;

        foreach (var tecId in (req.TecnicosIds ?? []).Distinct())
        {
            var membro = new AlocacaoLogisticaMembro
            {
                AlocacaoLogisticaId = entidade.Id,
                TecnicoLogisticaId = tecId,
            };
            entidade.Membros.Add(membro);
            db.AlocacoesLogisticaMembros.Add(membro);
        }

        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            usuarioEmail,
            perfil,
            id.HasValue ? "AtualizarAlocacaoLogistica" : "CriarAlocacaoLogistica",
            "AlocacaoLogistica",
            new { entidade.Id, entidade.TituloProjeto, entidade.Cidade, entidade.Uf, Membros = entidade.Membros.Count },
            ct);

        return (await MapAlocacoesAsync([entidade], ct)).First();
    }

    public async Task<AlocacaoLogisticaDto?> MoverAlocacaoAsync(
        Guid id,
        MoverAlocacaoLogisticaRequest req,
        string usuarioEmail,
        string perfil,
        CancellationToken ct)
    {
        var entidade = await db.AlocacoesLogistica.Include(a => a.Membros).FirstOrDefaultAsync(a => a.Id == id, ct);
        if (entidade is null) return null;

        var inicio = req.DataInicio?.Date.ToUniversalTime() ?? entidade.DataInicio;
        var fim = req.DataFim?.Date.ToUniversalTime() ?? entidade.DataFim;
        if (fim.Date < inicio.Date)
            throw new ValidacaoLogisticaException(["Data final não pode ser anterior à data inicial."]);

        entidade.DataInicio = inicio;
        entidade.DataFim = fim;
        if (req.Status.HasValue)
            entidade.Status = req.Status.Value;

        if (req.TecnicosIds is not null)
        {
            db.AlocacoesLogisticaMembros.RemoveRange(entidade.Membros);
            entidade.Membros.Clear();
            foreach (var tecId in req.TecnicosIds.Distinct())
            {
                var membro = new AlocacaoLogisticaMembro
                {
                    AlocacaoLogisticaId = entidade.Id,
                    TecnicoLogisticaId = tecId,
                };
                entidade.Membros.Add(membro);
                db.AlocacoesLogisticaMembros.Add(membro);
            }
        }

        entidade.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            usuarioEmail,
            perfil,
            "MoverAlocacaoLogistica",
            "AlocacaoLogistica",
            new { entidade.Id, entidade.DataInicio, entidade.DataFim, entidade.Status, Membros = entidade.Membros.Count },
            ct);

        return (await MapAlocacoesAsync([entidade], ct)).First();
    }

    public async Task<bool> ExcluirAlocacaoAsync(Guid id, CancellationToken ct)
    {
        var entidade = await db.AlocacoesLogistica.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (entidade is null) return false;

        var reqs = await db.RequisicoesCompraLogistica.Where(r => r.AlocacaoLogisticaId == id).ToListAsync(ct);
        if (reqs.Count > 0) db.RequisicoesCompraLogistica.RemoveRange(reqs);

        db.AlocacoesLogistica.Remove(entidade);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<List<RequisicaoCompraLogisticaDto>> ListarRequisicoesAsync(
        StatusRequisicaoLogistica? status,
        Guid? alocacaoId,
        CancellationToken ct)
    {
        var query = db.RequisicoesCompraLogistica.AsNoTracking().AsQueryable();
        if (status.HasValue) query = query.Where(r => r.Status == status.Value);
        if (alocacaoId.HasValue) query = query.Where(r => r.AlocacaoLogisticaId == alocacaoId.Value);

        var reqs = await query.OrderByDescending(r => r.CriadoEm).ToListAsync(ct);
        return await MapRequisicoesAsync(reqs, ct);
    }

    public async Task<RequisicaoCompraLogisticaDto> CriarRequisicaoAsync(
        CriarRequisicaoLogisticaRequest req,
        string usuarioEmail,
        CancellationToken ct)
    {
        var aloc = await db.AlocacoesLogistica.FirstOrDefaultAsync(a => a.Id == req.AlocacaoLogisticaId, ct)
            ?? throw new ValidacaoLogisticaException(["Alocação de logística não encontrada."]);

        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(req.Descricao)) erros.Add("Descrição da solicitação é obrigatória.");
        if (req.Quantidade <= 0) erros.Add("Quantidade deve ser maior que zero.");
        if (req.ValorEstimado < 0m) erros.Add("Valor estimado não pode ser negativo.");
        if (erros.Count > 0) throw new ValidacaoLogisticaException(erros);

        var agora = DateTime.UtcNow;
        var entidade = new RequisicaoCompraLogistica
        {
            AlocacaoLogisticaId = aloc.Id,
            ProjetoCompraId = aloc.ProjetoCompraId,
            Categoria = req.Categoria,
            Descricao = req.Descricao.Trim(),
            Quantidade = req.Quantidade,
            ValorEstimado = Math.Round(req.ValorEstimado, 2, MidpointRounding.AwayFromZero),
            DataNecessidade = req.DataNecessidade == default ? aloc.DataInicio : req.DataNecessidade.Date.ToUniversalTime(),
            Status = StatusRequisicaoLogistica.Pendente,
            Observacao = string.IsNullOrWhiteSpace(req.Observacao) ? null : req.Observacao.Trim(),
            CriadoPor = usuarioEmail,
            CriadoEm = agora,
            AtualizadoEm = agora,
        };

        db.RequisicoesCompraLogistica.Add(entidade);
        await db.SaveChangesAsync(ct);
        return (await MapRequisicoesAsync([entidade], ct)).First();
    }

    public async Task<RequisicaoCompraLogisticaDto?> EnviarRequisicaoParaComprasAsync(
        Guid id,
        string usuarioEmail,
        string perfil,
        CancellationToken ct)
    {
        var req = await db.RequisicoesCompraLogistica.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (req is null) return null;

        var aloc = await db.AlocacoesLogistica.FirstOrDefaultAsync(a => a.Id == req.AlocacaoLogisticaId, ct)
            ?? throw new ValidacaoLogisticaException(["Alocação vinculada não encontrada."]);

        Guid projetoCompraId;
        if (aloc.ProjetoCompraId.HasValue)
        {
            projetoCompraId = aloc.ProjetoCompraId.Value;
        }
        else
        {
            var criado = await compras.CriarProjetoAsync(new CriarProjetoCompraRequest(
                aloc.TituloProjeto,
                aloc.ClienteNome,
                null,
                aloc.CodigoProjeto,
                null,
                null,
                req.Categoria == CategoriaCompra.Aereo ? req.ValorEstimado : 0m,
                req.Categoria == CategoriaCompra.Hospedagem ? req.ValorEstimado : 0m,
                req.Categoria == CategoriaCompra.VeiculoCombustivel ? req.ValorEstimado : 0m,
                req.Categoria == CategoriaCompra.Alimentacao ? req.ValorEstimado : 0m,
                req.Categoria == CategoriaCompra.PlacasInsumos ? req.ValorEstimado : 0m,
                req.Categoria == CategoriaCompra.Outros ? req.ValorEstimado : 0m),
                usuarioEmail,
                perfil,
                ct);
            projetoCompraId = criado.Resumo.Id;
            aloc.ProjetoCompraId = projetoCompraId;
            aloc.AtualizadoEm = DateTime.UtcNow;
        }

        req.ProjetoCompraId = projetoCompraId;
        req.Status = StatusRequisicaoLogistica.EnviadaCompras;
        req.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        await auditoria.RegistrarAsync(
            usuarioEmail,
            perfil,
            "EnviarRequisicaoLogisticaCompras",
            "RequisicaoCompraLogistica",
            new { req.Id, req.ProjetoCompraId, req.Categoria, req.ValorEstimado },
            ct);

        return (await MapRequisicoesAsync([req], ct)).First();
    }

    public async Task<RequisicaoCompraLogisticaDto?> AtualizarStatusRequisicaoAsync(
        Guid id,
        StatusRequisicaoLogistica status,
        Guid? lancamentoCompraId,
        CancellationToken ct)
    {
        var req = await db.RequisicoesCompraLogistica.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (req is null) return null;

        req.Status = status;
        if (lancamentoCompraId.HasValue) req.LancamentoCompraId = lancamentoCompraId.Value;
        req.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await MapRequisicoesAsync([req], ct)).First();
    }

    public async Task<bool> ExcluirRequisicaoAsync(Guid id, CancellationToken ct)
    {
        var req = await db.RequisicoesCompraLogistica.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (req is null) return false;
        db.RequisicoesCompraLogistica.Remove(req);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<DashboardLogisticaDto> ObterDashboardAsync(
        int horizonteDias,
        string? uf,
        StatusAlocacaoLogistica? status,
        CancellationToken ct)
    {
        var tecnicos = await db.TecnicosLogistica.AsNoTracking().ToListAsync(ct);
        var tecnicosAtivos = tecnicos.Where(t => t.Ativo).ToList();
        var tecPorId = tecnicos.ToDictionary(t => t.Id);

        var alocacoes = await db.AlocacoesLogistica.AsNoTracking()
            .Include(a => a.Membros)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(uf))
        {
            var ufNorm = uf.Trim().ToUpperInvariant();
            alocacoes = alocacoes.Where(a => string.Equals(a.Uf, ufNorm, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (status.HasValue)
        {
            alocacoes = alocacoes.Where(a => a.Status == status.Value).ToList();
        }

        var requisicoes = await db.RequisicoesCompraLogistica.AsNoTracking().ToListAsync(ct);

        var hoje = DateTime.UtcNow.Date;
        var janelaFutura = hoje.AddDays(Math.Clamp(horizonteDias <= 0 ? 30 : horizonteDias, 7, 180));

        var ativas = alocacoes
            .Where(a => a.Status != StatusAlocacaoLogistica.Cancelado && a.Status != StatusAlocacaoLogistica.Concluido)
            .ToList();

        var emCampoHoje = ativas
            .Where(a => a.Status == StatusAlocacaoLogistica.EmCampo || (a.DataInicio.Date <= hoje && a.DataFim.Date >= hoje))
            .ToList();

        var tecsEmCampoIds = emCampoHoje
            .SelectMany(a => a.Membros.Select(m => m.TecnicoLogisticaId))
            .Distinct()
            .Where(id => tecnicosAtivos.Any(t => t.Id == id))
            .ToHashSet();

        int totalAtivos = tecnicosAtivos.Count;
        int qtdEmCampo = tecsEmCampoIds.Count;
        int qtdDisponiveis = Math.Max(0, totalAtivos - qtdEmCampo);
        decimal ocupAtual = totalAtivos > 0
            ? Math.Round((qtdEmCampo / (decimal)totalAtivos) * 100m, 1, MidpointRounding.AwayFromZero)
            : 0m;

        int diasJanela = ContarDiasUteis(hoje, janelaFutura);
        int capacidadePessoaDias = Math.Max(1, totalAtivos * Math.Max(1, diasJanela));
        int alocadoPessoaDias = 0;
        foreach (var t in tecnicosAtivos)
        {
            var minhas = ativas.Where(a => a.Membros.Any(m => m.TecnicoLogisticaId == t.Id)).ToList();
            alocadoPessoaDias += ContarDiasUteisAlocados(minhas, hoje, janelaFutura);
        }
        decimal ocupFutura = totalAtivos > 0
            ? Math.Min(100m, Math.Round((alocadoPessoaDias / (decimal)capacidadePessoaDias) * 100m, 1, MidpointRounding.AwayFromZero))
            : 0m;

        // Capacidade semanal: 2 semanas anteriores/atual + 6 semanas futuras
        var inicioSemanaAtual = InicioDaSemana(hoje);
        var capacidadeSemanal = new List<CapacidadeSemanalDto>(8);
        for (int w = -2; w <= 5; w++)
        {
            var ini = inicioSemanaAtual.AddDays(w * 7);
            var fim = ini.AddDays(6);
            var tecIdsSem = ativas
                .Where(a => a.DataInicio.Date <= fim && a.DataFim.Date >= ini)
                .SelectMany(a => a.Membros.Select(m => m.TecnicoLogisticaId))
                .Distinct()
                .Count(id => tecnicosAtivos.Any(t => t.Id == id));

            decimal pctSem = totalAtivos > 0
                ? Math.Min(100m, Math.Round((tecIdsSem / (decimal)totalAtivos) * 100m, 1, MidpointRounding.AwayFromZero))
                : 0m;

            capacidadeSemanal.Add(new CapacidadeSemanalDto(
                $"{ini:dd/MM}",
                ini,
                fim,
                tecIdsSem,
                totalAtivos,
                pctSem,
                w == 0,
                w < 0));
        }

        var porAtividade = ativas
            .GroupBy(a => string.IsNullOrWhiteSpace(a.Atividade) ? "Outros" : a.Atividade.Trim())
            .Select(g => new AtividadeResumoDto(
                g.Key,
                g.Count(),
                g.Sum(a => Math.Max(1, (int)(a.DataFim.Date - a.DataInicio.Date).TotalDays + 1) * Math.Max(1, a.Membros.Count))))
            .OrderByDescending(x => x.Projetos)
            .ThenByDescending(x => x.DiasEquipe)
            .ToList();

        var porUf = ativas
            .GroupBy(a => string.IsNullOrWhiteSpace(a.Uf) ? "SP" : a.Uf.Trim().ToUpperInvariant())
            .Select(g => new UfResumoDto(
                g.Key,
                g.Count(),
                g.SelectMany(a => a.Membros.Select(m => m.TecnicoLogisticaId)).Distinct().Count()))
            .OrderByDescending(x => x.Projetos)
            .ToList();

        var pinosMapa = new List<PinoMapaLogisticaDto>();
        foreach (var a in ativas)
        {
            double? lat = a.Lat;
            double? lon = a.Lon;
            if (!lat.HasValue || !lon.HasValue)
            {
                var mun = BaseIbgeOffline.Buscar(a.Cidade, a.Uf);
                lat = mun?.Lat;
                lon = mun?.Lon;
            }
            if (!lat.HasValue || !lon.HasValue) continue;

            var nomes = a.Membros
                .Select(m => tecPorId.TryGetValue(m.TecnicoLogisticaId, out var t) ? t.Nome : "Técnico")
                .ToList();

            pinosMapa.Add(new PinoMapaLogisticaDto(
                a.Id,
                a.TituloProjeto,
                a.ClienteNome,
                a.Atividade,
                $"{a.Cidade}/{a.Uf}",
                lat.Value,
                lon.Value,
                a.Status,
                a.DataInicio,
                a.DataFim,
                nomes));
        }

        // Detecção automática de conflitos de agenda por técnico
        var conflitos = new List<ConflitoAgendaDto>();
        foreach (var t in tecnicosAtivos)
        {
            var minhas = ativas
                .Where(a => a.Membros.Any(m => m.TecnicoLogisticaId == t.Id))
                .OrderBy(a => a.DataInicio)
                .ToList();

            for (int i = 0; i < minhas.Count; i++)
            {
                for (int j = i + 1; j < minhas.Count; j++)
                {
                    var a = minhas[i];
                    var b = minhas[j];
                    if (a.DataInicio.Date <= b.DataFim.Date && b.DataInicio.Date <= a.DataFim.Date)
                    {
                        var iniConf = a.DataInicio.Date > b.DataInicio.Date ? a.DataInicio.Date : b.DataInicio.Date;
                        var fimConf = a.DataFim.Date < b.DataFim.Date ? a.DataFim.Date : b.DataFim.Date;
                        conflitos.Add(new ConflitoAgendaDto(
                            t.Id,
                            t.Nome,
                            a.Id,
                            a.TituloProjeto,
                            b.Id,
                            b.TituloProjeto,
                            iniConf,
                            fimConf));
                    }
                }
            }
        }

        var pendentesCompras = requisicoes
            .Where(r => r.Status == StatusRequisicaoLogistica.Pendente || r.Status == StatusRequisicaoLogistica.EnviadaCompras)
            .ToList();

        return new DashboardLogisticaDto(
            totalAtivos,
            qtdEmCampo,
            qtdDisponiveis,
            ocupAtual,
            ocupFutura,
            emCampoHoje.Count,
            ativas.Count(a => a.DataInicio.Date > hoje),
            alocacoes.Count(a => a.Status == StatusAlocacaoLogistica.Concluido),
            pendentesCompras.Count,
            Math.Round(pendentesCompras.Sum(r => r.ValorEstimado), 2, MidpointRounding.AwayFromZero),
            conflitos.Count,
            capacidadeSemanal,
            porAtividade,
            porUf,
            pinosMapa,
            conflitos);
    }

    private async Task<List<AlocacaoLogisticaDto>> MapAlocacoesAsync(List<AlocacaoLogistica> lista, CancellationToken ct)
    {
        if (lista.Count == 0) return [];
        var tecs = await db.TecnicosLogistica.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);
        var ids = lista.Select(a => a.Id).ToList();
        var reqPend = await db.RequisicoesCompraLogistica.AsNoTracking()
            .Where(r => ids.Contains(r.AlocacaoLogisticaId) &&
                        (r.Status == StatusRequisicaoLogistica.Pendente || r.Status == StatusRequisicaoLogistica.EnviadaCompras))
            .GroupBy(r => r.AlocacaoLogisticaId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return lista.Select(a => new AlocacaoLogisticaDto(
            a.Id,
            a.ProjetoCompraId,
            a.CodigoProjeto,
            a.TituloProjeto,
            a.ClienteNome,
            a.Atividade,
            a.Cidade,
            a.Uf,
            a.Lat,
            a.Lon,
            a.DataInicio,
            a.DataFim,
            a.Status,
            a.Observacoes,
            a.Membros.Select(m => tecs.TryGetValue(m.TecnicoLogisticaId, out var t)
                ? new MembroAlocacaoDto(t.Id, t.Nome, t.Cargo)
                : new MembroAlocacaoDto(m.TecnicoLogisticaId, "Técnico", "")).ToList(),
            reqPend.TryGetValue(a.Id, out var cnt) ? cnt : 0)).ToList();
    }

    private async Task<List<RequisicaoCompraLogisticaDto>> MapRequisicoesAsync(List<RequisicaoCompraLogistica> reqs, CancellationToken ct)
    {
        if (reqs.Count == 0) return [];
        var alocIds = reqs.Select(r => r.AlocacaoLogisticaId).Distinct().ToList();
        var alocs = await db.AlocacoesLogistica.AsNoTracking()
            .Where(a => alocIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, ct);

        return reqs.Select(r =>
        {
            alocs.TryGetValue(r.AlocacaoLogisticaId, out var aloc);
            return new RequisicaoCompraLogisticaDto(
                r.Id,
                r.AlocacaoLogisticaId,
                aloc?.TituloProjeto ?? "Projeto Logística",
                aloc?.ClienteNome ?? "Cliente",
                aloc is not null ? $"{aloc.Cidade}/{aloc.Uf}" : "—",
                r.ProjetoCompraId,
                r.LancamentoCompraId,
                r.Categoria,
                CalculadoraCompras.Rotulo(r.Categoria),
                r.Descricao,
                r.Quantidade,
                r.ValorEstimado,
                r.DataNecessidade,
                r.Status,
                r.Observacao,
                r.CriadoPor,
                r.CriadoEm);
        }).ToList();
    }

    private static DateTime InicioDaSemana(DateTime d)
    {
        int diff = (7 + (d.DayOfWeek - DayOfWeek.Monday)) % 7;
        return d.Date.AddDays(-diff);
    }

    private static int ContarDiasUteis(DateTime inicio, DateTime fim)
    {
        if (fim < inicio) return 0;
        int count = 0;
        for (var d = inicio.Date; d <= fim.Date; d = d.AddDays(1))
        {
            if (d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday)
                count++;
        }
        return count;
    }

    private static int ContarDiasUteisAlocados(List<AlocacaoLogistica> alocacoes, DateTime inicio, DateTime fim)
    {
        if (alocacoes.Count == 0) return 0;
        int count = 0;
        for (var d = inicio.Date; d <= fim.Date; d = d.AddDays(1))
        {
            if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) continue;
            if (alocacoes.Any(a => a.DataInicio.Date <= d && a.DataFim.Date >= d))
                count++;
        }
        return count;
    }
}
