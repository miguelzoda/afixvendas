using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Domain.Operacoes;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Compras;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Operacoes;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Tests;

public class LogisticaTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_log_unit_" + Guid.NewGuid().ToString("N"));

    public LogisticaTests() => Directory.CreateDirectory(_tempDir);

    private AppDbContext CriarDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_tempDir, "logistica.db")}")
            .Options;
        var db = new AppDbContext(opts);
        db.GarantirSeedAsync().GetAwaiter().GetResult();
        return db;
    }

    private sealed class FakeIntegracaoApp : IIntegracaoDespesasTecnicos
    {
        public bool Configurada => true;
        public Task<(bool Ok, string Mensagem)> TestarConexaoAsync(CancellationToken ct) => Task.FromResult((true, "OK"));
        public Task<List<DespesaTecnicoExternaDto>> BuscarPorProjetoAsync(string codigoProjeto, CancellationToken ct) =>
            Task.FromResult(new List<DespesaTecnicoExternaDto>());
    }

    private static LogisticaService CriarService(AppDbContext db)
    {
        var aud = new AuditoriaService(db);
        var comp = new ComprasService(db, new FakeIntegracaoApp(), aud);
        return new LogisticaService(db, comp, aud);
    }

    [Fact]
    public async Task Dashboard_calcula_presente_vs_futuro_capacidade_e_detecta_conflito_de_tecnico()
    {
        using var db = CriarDb();
        var svc = CriarService(db);

        var t1 = await svc.SalvarTecnicoAsync(null, new SalvarTecnicoLogisticaRequest(
            "Carlos Silva", "Supervisor", "Inventário", "São Paulo", "SP", true, 320m, null),
            "admin@afix.com", "Admin", CancellationToken.None);
        var t2 = await svc.SalvarTecnicoAsync(null, new SalvarTecnicoLogisticaRequest(
            "Ana Souza", "Técnica Plena", "RFID", "São Paulo", "SP", true, 260m, null),
            "admin@afix.com", "Admin", CancellationToken.None);

        var hoje = DateTime.UtcNow.Date;
        await svc.SalvarAlocacaoAsync(null, new SalvarAlocacaoLogisticaRequest(
            "Planta Campinas", "Cliente A", "OS-10", "Inventário Físico", "Campinas", "SP",
            hoje.AddDays(-1), hoje.AddDays(3), StatusAlocacaoLogistica.EmCampo, null, null, [t1!.Id]),
            "admin@afix.com", "Admin", CancellationToken.None);

        // Conflito intencional: mesmo t1 alocado em datas sobrepostas
        await svc.SalvarAlocacaoAsync(null, new SalvarAlocacaoLogisticaRequest(
            "Filial Curitiba", "Cliente B", "OS-11", "Avaliação", "Curitiba", "PR",
            hoje.AddDays(1), hoje.AddDays(5), StatusAlocacaoLogistica.Planejado, null, null, [t1.Id]),
            "admin@afix.com", "Admin", CancellationToken.None);

        var dash = await svc.ObterDashboardAsync(30, null, null, CancellationToken.None);
        Assert.Equal(2, dash.TotalTecnicosAtivos);
        Assert.Equal(1, dash.TecnicosEmCampoHoje);
        Assert.Equal(1, dash.TecnicosDisponiveisHoje);
        Assert.Equal(1, dash.ConflitosCount);
        Assert.Equal("Carlos Silva", dash.Conflitos[0].TecnicoNome);
        Assert.Equal(8, dash.CapacidadeSemanal.Count);
        Assert.Equal(2, dash.PinosMapa.Count);
        Assert.Equal(50m, dash.TaxaOcupacaoAtualPct);
    }

    [Fact]
    public async Task Alocacao_resolve_geolocalizacao_ibge_e_permite_mover_cronograma_e_equipe()
    {
        using var db = CriarDb();
        var svc = CriarService(db);

        var t1 = await svc.SalvarTecnicoAsync(null, new SalvarTecnicoLogisticaRequest(
            "Lucas Lima", "Técnico", "Inventário", "São Paulo", "SP", true, 240m, null),
            "admin@afix.com", "Admin", CancellationToken.None);
        var t2 = await svc.SalvarTecnicoAsync(null, new SalvarTecnicoLogisticaRequest(
            "Mariana Costa", "Técnica", "Inventário", "São Paulo", "SP", true, 240m, null),
            "admin@afix.com", "Admin", CancellationToken.None);

        var hoje = DateTime.UtcNow.Date;
        var aloc = await svc.SalvarAlocacaoAsync(null, new SalvarAlocacaoLogisticaRequest(
            "CD Joinville", "Empresa Sul", "OS-22", "Emplaquetamento", "Joinville", "SC",
            hoje.AddDays(2), hoje.AddDays(6), StatusAlocacaoLogistica.Planejado, null, null, [t1!.Id]),
            "admin@afix.com", "Admin", CancellationToken.None);

        Assert.NotNull(aloc!.Lat);
        Assert.NotNull(aloc.Lon);
        Assert.Single(aloc.Membros);

        var movida = await svc.MoverAlocacaoAsync(aloc.Id, new MoverAlocacaoLogisticaRequest(
            hoje.AddDays(9), hoje.AddDays(13), StatusAlocacaoLogistica.EmCampo, [t2!.Id]),
            "admin@afix.com", "Admin", CancellationToken.None);

        Assert.Equal(StatusAlocacaoLogistica.EmCampo, movida!.Status);
        Assert.Single(movida.Membros);
        Assert.Equal(t2.Id, movida.Membros[0].TecnicoId);
    }

    [Fact]
    public async Task Requisicao_logistica_envia_para_compras_criando_projeto_e_vinculando_caixinha()
    {
        using var db = CriarDb();
        var svc = CriarService(db);

        var hoje = DateTime.UtcNow.Date;
        var aloc = await svc.SalvarAlocacaoAsync(null, new SalvarAlocacaoLogisticaRequest(
            "Operação Recife", "Cliente Nordeste", "OS-99", "Inventário Físico", "Recife", "PE",
            hoje.AddDays(3), hoje.AddDays(8), StatusAlocacaoLogistica.Planejado, null, null, []),
            "admin@afix.com", "Admin", CancellationToken.None);

        var req = await svc.CriarRequisicaoAsync(new CriarRequisicaoLogisticaRequest(
            aloc!.Id, CategoriaCompra.Aereo, "2 passagens GRU-REC", 2, 2400m, hoje.AddDays(1), "Urgente"),
            "logistica@afix.com", CancellationToken.None);

        Assert.Equal(StatusRequisicaoLogistica.Pendente, req.Status);

        var enviada = await svc.EnviarRequisicaoParaComprasAsync(req.Id, "logistica@afix.com", "Comercial", CancellationToken.None);
        Assert.Equal(StatusRequisicaoLogistica.EnviadaCompras, enviada!.Status);
        Assert.NotNull(enviada.ProjetoCompraId);

        var proj = await db.ProjetosCompras.FirstOrDefaultAsync(p => p.Id == enviada.ProjetoCompraId);
        Assert.NotNull(proj);
        Assert.Equal(2400m, proj!.BudgetAereo);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
