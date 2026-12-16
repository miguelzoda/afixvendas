using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Domain.Operacoes;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;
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

    [Fact]
    public async Task Importar_venda_fechada_cria_alocacoes_independentes_por_cidade_e_vincula_compras()
    {
        using var db = CriarDb();
        var aud = new AuditoriaService(db);
        var comp = new ComprasService(db, new FakeIntegracaoApp(), aud);
        var svc = new LogisticaService(db, comp, aud);

        var jsonOpts = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() },
        };

        var viagemResp = new CalculoViagemV2Response(
            new ResumoCategoriasViagemDto(1000m, 500m, 0m, 400m, 0m, 190m, 2090m, 0m, 0m, 2090m),
            [
                new UnidadeViagemV2Resultado(0, "Planta Campinas", "Campinas", "SP", "Interior", 2000, 2, 4, 4, 3, 1, 1, 95, "VCP", "Viracopos", 18,
                    ModalViagemV2.CarroBase, "Independente", null, 600m, 300m, 0m, 200m, 0m, 0m, 110m, 1210m, 0m, 1210m, null, 2, []),
                new UnidadeViagemV2Resultado(1, "CD Curitiba", "Curitiba", "PR", "Sul", 1500, 2, 3, 3, 2, 1, 1, 410, "CWB", "Afonso Pena", 16,
                    ModalViagemV2.AviaoCarro, "Independente", null, 400m, 200m, 200m, 0m, 0m, 0m, 80m, 880m, 0m, 880m, null, 2, []),
            ],
            new MapaViagemDto("São Paulo", -23.6455, -46.6436, 120, [], [], []));

        var orc = new OrcamentoServico
        {
            Titulo = "Inventário Multi-Filiais",
            ClienteNome = "Indústria Modelo S.A.",
            Status = StatusOrcamentoServico.Aprovado,
            TotalProposta = 58000m,
            TotalViagem = 2090m,
            UnidadesViagem = 2,
            CriadoPor = "v@afix.com",
            RequestJson = JsonSerializer.Serialize(new CalculoServicosRequest { QtdInventario = 3500, QtdContabil = 3500 }, jsonOpts),
            ResponseJson = "{}",
            ViagemResponseJson = JsonSerializer.Serialize(viagemResp, jsonOpts),
        };
        db.OrcamentosServicos.Add(orc);
        await db.SaveChangesAsync();

        var pc = await comp.CriarProjetoAsync(new CriarProjetoCompraRequest(
            orc.Titulo, "Indústria Modelo S.A.", null, "OS-777", orc.Id, null,
            0m, 1000m, 400m, 500m, 0m, 190m), "c@afix.com", "Compras", CancellationToken.None);

        var res = await svc.ImportarVendaAsync(
            new ImportarVendaLogisticaRequest(orc.Id, null, new DateTime(2026, 12, 21), true),
            "op@afix.com",
            "Admin",
            CancellationToken.None);

        Assert.Equal(2, res.AlocacoesCriadas);
        Assert.All(res.Alocacoes, a =>
        {
            Assert.Equal(pc.Resumo.Id, a.ProjetoCompraId);
            Assert.Equal("OS-777", a.CodigoProjeto);
            Assert.Equal("Inventário Físico + Conciliação Contábil", a.Atividade);
            Assert.NotNull(a.Lat);
            Assert.NotNull(a.Lon);
        });

        var vendas = await svc.ListarVendasDisponiveisAsync(CancellationToken.None);
        var item = vendas.Single(v => v.OrcamentoServicoId == orc.Id);
        Assert.True(item.JaImportadaLogistica);
    }

    [Fact]
    public async Task Fluxo_completo_venda_logistica_requisicao_compras_e_dashboards_sincronizam()
    {
        using var db = CriarDb();
        var aud = new AuditoriaService(db);
        var comp = new ComprasService(db, new FakeIntegracaoApp(), aud);
        var svc = new LogisticaService(db, comp, aud);

        var orc = new OrcamentoServico
        {
            Titulo = "Projeto E2E Ponta a Ponta",
            ClienteNome = "Cliente E2E Ltda",
            Status = StatusOrcamentoServico.Aprovado,
            TotalProposta = 32000m,
            TotalViagem = 1200m,
            UnidadesViagem = 1,
            CriadoPor = "comercial@afix.com",
            RequestJson = "{}",
            ResponseJson = "{}",
        };
        db.OrcamentosServicos.Add(orc);
        await db.SaveChangesAsync();

        var pc = await comp.CriarProjetoAsync(new CriarProjetoCompraRequest(
            orc.Titulo, "Cliente E2E Ltda", null, "OS-E2E", orc.Id, null,
            0m, 800m, 200m, 200m, 0m, 0m), "compras@afix.com", "Compras", CancellationToken.None);

        var imp = await svc.ImportarVendaAsync(
            new ImportarVendaLogisticaRequest(orc.Id, null, DateTime.UtcNow.Date.AddDays(2), true),
            "op@afix.com", "Admin", CancellationToken.None);
        var aloc = Assert.Single(imp.Alocacoes);
        Assert.Equal(pc.Resumo.Id, aloc.ProjetoCompraId);

        var req = await svc.CriarRequisicaoAsync(new CriarRequisicaoLogisticaRequest(
            aloc.Id, CategoriaCompra.Hospedagem, "Hotel 3 diárias", 3, 650m, DateTime.UtcNow.Date.AddDays(1), null),
            "op@afix.com", CancellationToken.None);

        var enviada = await svc.EnviarRequisicaoParaComprasAsync(req.Id, "op@afix.com", "Admin", CancellationToken.None);
        Assert.NotNull(enviada);
        Assert.Equal(StatusRequisicaoLogistica.EnviadaCompras, enviada!.Status);
        Assert.Equal(pc.Resumo.Id, enviada.ProjetoCompraId);

        var detalheCompras = await comp.LancarDespesaAsync(pc.Resumo.Id, new CriarLancamentoCompraRequest(
            CategoriaCompra.Hospedagem, DateTime.UtcNow.Date, "Hotel 3 diárias", "Hotel Central", 650m, "NF-101", null, null),
            "compras@afix.com", CancellationToken.None);
        Assert.NotNull(detalheCompras);
        var lancId = detalheCompras!.Lancamentos[0].Id;

        var comprada = await svc.AtualizarStatusRequisicaoAsync(req.Id, StatusRequisicaoLogistica.Comprada, lancId, CancellationToken.None);
        Assert.Equal(StatusRequisicaoLogistica.Comprada, comprada!.Status);
        Assert.Equal(lancId, comprada.LancamentoCompraId);

        var dashCompras = await comp.ObterDashboardAsync(null, null, null, CancellationToken.None);
        Assert.Equal(650m, dashCompras.MontanteRealizado);

        var dashLog = await svc.ObterDashboardAsync(30, null, null, CancellationToken.None);
        Assert.Equal(0m, dashLog.ValorPendenteCompras);
        Assert.Equal(0, dashLog.RequisicoesPendentesCompras);

        await Assert.ThrowsAsync<ValidacaoLogisticaException>(() =>
            svc.EnviarRequisicaoParaComprasAsync(req.Id, "op@afix.com", "Admin", CancellationToken.None));
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
