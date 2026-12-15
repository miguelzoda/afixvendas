using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Planilha;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Infrastructure.Servicos;

public record AlteracaoParametro(string Codigo, string Campo, string Anterior, string Novo);

public record ResultadoImportacao(
    string Arquivo, string Aba, int Regionais, int Novos, List<AlteracaoParametro> Alteracoes,
    ParametrosGerais Gerais, List<string> Avisos);

public class ParametrosService(AppDbContext db)
{
    public Task<ParametrosGerais> GeraisAsync(CancellationToken ct) => db.ParametrosGerais.AsNoTracking().FirstAsync(ct);

    public Task<List<ParametroRegional>> RegionaisAsync(CancellationToken ct) =>
        db.ParametrosRegionais.AsNoTracking().OrderBy(r => r.Uf).ThenBy(r => r.Tipo).ToListAsync(ct);

    public async Task<ParametrosGerais> AtualizarGeraisAsync(ParametrosGerais novo, CancellationToken ct)
    {
        var g = await db.ParametrosGerais.FirstAsync(ct);
        g.ProdutividadePadrao = Math.Max(1, novo.ProdutividadePadrao);
        g.PassageirosPorCarro = Math.Max(1, novo.PassageirosPorCarro);
        g.SomaImpostos = novo.SomaImpostos;
        g.AliquotaImpostos = Math.Clamp(novo.AliquotaImpostos, 0, 0.99m);
        g.FdsComoPlanilhaOriginal = novo.FdsComoPlanilhaOriginal;
        g.UsarPassagemAntecedencia = novo.UsarPassagemAntecedencia;
        g.CustoKmCarro = Math.Max(0, novo.CustoKmCarro);
        g.TarifaOnibusKm = Math.Max(0, novo.TarifaOnibusKm);
        g.DiasAntecedenciaPassagem = Math.Max(0, novo.DiasAntecedenciaPassagem);
        g.CidadeOrigem = novo.CidadeOrigem.Trim();
        g.BasesSemHospedagem = (novo.BasesSemHospedagem ?? "").Trim();
        g.RaioSemHospedagemKm = Math.Max(0, novo.RaioSemHospedagemKm);
        g.RaioProximidadeKm = Math.Max(0, novo.RaioProximidadeKm);
        g.TempoTrocaLocalHoras = Math.Max(0, novo.TempoTrocaLocalHoras);
        g.JornadaHoras = novo.JornadaHoras > 0 ? novo.JornadaHoras : 8;
        g.CustoTrocaLocal = Math.Max(0, novo.CustoTrocaLocal);
        g.SalarioTecnico = Math.Max(0, novo.SalarioTecnico);
        g.FatorEncargos = novo.FatorEncargos > 0 ? novo.FatorEncargos : 1;
        g.DiasUteisMes = novo.DiasUteisMes > 0 ? novo.DiasUteisMes : 20;
        if (novo.ImpostosVenda + novo.AdmComVenda + novo.LucroVenda >= 1)
            throw new InvalidOperationException("Impostos + ADM/COM + lucro precisam somar menos de 100%.");
        g.ImpostosVenda = Math.Max(0, novo.ImpostosVenda);
        g.AdmComVenda = Math.Max(0, novo.AdmComVenda);
        g.LucroVenda = Math.Max(0, novo.LucroVenda);
        g.UfOrigem = novo.UfOrigem.Trim().ToUpperInvariant();
        g.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return g;
    }

    public async Task<ParametroRegional?> AtualizarRegionalAsync(int id, ParametroRegional novo, CancellationToken ct)
    {
        var r = await db.ParametrosRegionais.FindAsync([id], ct);
        if (r is null) return null;
        r.HospedagemDiariaDuplo = novo.HospedagemDiariaDuplo;
        r.AlimentacaoDiariaTecnico = novo.AlimentacaoDiariaTecnico;
        r.LocacaoCarroDiaria = novo.LocacaoCarroDiaria;
        r.LocomocaoDiaria = novo.LocomocaoDiaria;
        r.LocomocaoUnico = novo.LocomocaoUnico;
        r.UsaAereo = novo.UsaAereo;
        r.PassagemAerea = novo.PassagemAerea;
        r.PassagemAereaAntecedencia = novo.PassagemAereaAntecedencia;
        r.PercentualOutros = novo.PercentualOutros;
        r.TrabalhaFimDeSemana = novo.TrabalhaFimDeSemana;
        await db.SaveChangesAsync(ct);
        return r;
    }

    /// <summary>Importa a planilha. Com <paramref name="aplicar"/> = false apenas mostra o que mudaria.</summary>
    public async Task<ResultadoImportacao> ImportarAsync(Stream arquivo, string nomeArquivo, bool aplicar, CancellationToken ct)
    {
        var lido = ImportadorPlanilha.Ler(arquivo);
        var atuais = await db.ParametrosRegionais.ToDictionaryAsync(r => r.Codigo, ct);
        var gerais = await db.ParametrosGerais.FirstAsync(ct);
        var alteracoes = new List<AlteracaoParametro>();
        int novos = 0;

        foreach (var n in lido.Regionais)
        {
            if (!atuais.TryGetValue(n.Codigo, out var a))
            {
                novos++;
                if (aplicar) db.ParametrosRegionais.Add(n);
                continue;
            }
            void Cmp<T>(string campo, T antes, T depois, Action<ParametroRegional> set)
            {
                if (Equals(antes, depois)) return;
                alteracoes.Add(new(n.Codigo, campo, $"{antes}", $"{depois}"));
                if (aplicar) set(a);
            }
            Cmp("Hospedagem", a.HospedagemDiariaDuplo, n.HospedagemDiariaDuplo, x => x.HospedagemDiariaDuplo = n.HospedagemDiariaDuplo);
            Cmp("Alimentação", a.AlimentacaoDiariaTecnico, n.AlimentacaoDiariaTecnico, x => x.AlimentacaoDiariaTecnico = n.AlimentacaoDiariaTecnico);
            Cmp("Locação carro", a.LocacaoCarroDiaria, n.LocacaoCarroDiaria, x => x.LocacaoCarroDiaria = n.LocacaoCarroDiaria);
            Cmp("Locomoção diária", a.LocomocaoDiaria, n.LocomocaoDiaria, x => x.LocomocaoDiaria = n.LocomocaoDiaria);
            Cmp("Locomoção único", a.LocomocaoUnico, n.LocomocaoUnico, x => x.LocomocaoUnico = n.LocomocaoUnico);
            Cmp("Usa aéreo", a.UsaAereo, n.UsaAereo, x => x.UsaAereo = n.UsaAereo);
            Cmp("Passagem aérea", a.PassagemAerea, n.PassagemAerea, x => x.PassagemAerea = n.PassagemAerea);
            Cmp("Passagem antecedência", a.PassagemAereaAntecedencia, n.PassagemAereaAntecedencia, x => x.PassagemAereaAntecedencia = n.PassagemAereaAntecedencia);
            Cmp("% Outros", a.PercentualOutros, n.PercentualOutros, x => x.PercentualOutros = n.PercentualOutros);
            Cmp("Trabalha FDS", a.TrabalhaFimDeSemana, n.TrabalhaFimDeSemana, x => x.TrabalhaFimDeSemana = n.TrabalhaFimDeSemana);
            if (aplicar) { a.Tipo = n.Tipo; a.Regiao = n.Regiao; a.Estado = n.Estado; a.Uf = n.Uf; }
        }

        void G<T>(string campo, T antes, T? depois, Action<T> set) where T : struct
        {
            if (depois is null || Equals(antes, depois.Value)) return;
            alteracoes.Add(new("Gerais", campo, $"{antes}", $"{depois}"));
            if (aplicar) set(depois.Value);
        }
        G("Produtividade", gerais.ProdutividadePadrao, lido.Produtividade, v => gerais.ProdutividadePadrao = v);
        G("Passageiros/carro", gerais.PassageirosPorCarro, lido.PassageirosPorCarro, v => gerais.PassageirosPorCarro = v);
        G("Soma impostos", gerais.SomaImpostos, lido.SomaImpostos, v => gerais.SomaImpostos = v);
        G("Alíquota", gerais.AliquotaImpostos, lido.Aliquota, v => gerais.AliquotaImpostos = v);

        if (aplicar)
        {
            gerais.FonteParametros = nomeArquivo;
            gerais.AtualizadoEm = DateTime.UtcNow;
            db.Importacoes.Add(new ImportacaoPlanilha
            {
                Arquivo = nomeArquivo, Regionais = lido.Regionais.Count,
                Resumo = $"{alteracoes.Count} alteração(ões), {novos} nova(s) classificação(ões)",
            });
            await db.SaveChangesAsync(ct);
        }

        return new ResultadoImportacao(nomeArquivo, lido.Aba, lido.Regionais.Count, novos, alteracoes, gerais, lido.Avisos);
    }

    public Task<List<ImportacaoPlanilha>> HistoricoImportacoesAsync(CancellationToken ct) =>
        db.Importacoes.AsNoTracking().OrderByDescending(i => i.ImportadoEm).Take(50).ToListAsync(ct);
}
