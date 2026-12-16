using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Compras;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Tests;

public class ComprasTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_comp_unit_" + Guid.NewGuid().ToString("N"));

    public ComprasTests() => Directory.CreateDirectory(_tempDir);

    private AppDbContext CriarDb()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_tempDir, "compras.db")}")
            .Options;
        var db = new AppDbContext(opts);
        db.GarantirSeedAsync().GetAwaiter().GetResult();
        return db;
    }

    private sealed class FakeIntegracaoApp(List<DespesaTecnicoExternaDto> despesas) : IIntegracaoDespesasTecnicos
    {
        public bool Configurada => true;
        public Task<(bool Ok, string Mensagem)> TestarConexaoAsync(CancellationToken ct) => Task.FromResult((true, "OK"));
        public Task<List<DespesaTecnicoExternaDto>> BuscarPorProjetoAsync(string codigoProjeto, CancellationToken ct) =>
            Task.FromResult(despesas);
    }

    [Fact]
    public void Mapeador_classifica_cddespesa_6_e_descricoes_do_app()
    {
        Assert.Equal(CategoriaCompra.VeiculoCombustivel, MapeadorCategoriaDespesaApp.Classificar(6, "Qualquer"));
        Assert.Equal(CategoriaCompra.Hospedagem, MapeadorCategoriaDespesaApp.Classificar(1, "Diária de Hotel"));
        Assert.Equal(CategoriaCompra.Aereo, MapeadorCategoriaDespesaApp.Classificar(2, "Passagem Aérea"));
        Assert.Equal(CategoriaCompra.Alimentacao, MapeadorCategoriaDespesaApp.Classificar(3, "Almoço / Refeição"));
        Assert.Equal(CategoriaCompra.PlacasInsumos, MapeadorCategoriaDespesaApp.Classificar(4, "Etiqueta Patrimonial"));
        Assert.Equal(CategoriaCompra.Outros, MapeadorCategoriaDespesaApp.Classificar(99, "Taxa Diversa"));
    }

    [Fact]
    public void Calculadora_calcula_6_caixinhas_e_semaforos()
    {
        var p = new ProjetoCompra
        {
            BudgetAereo = 2000m,
            BudgetHospedagem = 1000m,
            BudgetVeiculoCombustivel = 500m,
        };
        var lancs = new List<LancamentoCompra>
        {
            new() { Categoria = CategoriaCompra.Aereo, Valor = 1000m, Origem = OrigemLancamentoCompra.Compras },
            new() { Categoria = CategoriaCompra.Hospedagem, Valor = 850m, Origem = OrigemLancamentoCompra.Compras },
            new() { Categoria = CategoriaCompra.VeiculoCombustivel, Valor = 600m, Origem = OrigemLancamentoCompra.AppTecnicos },
        };

        var caixas = CalculadoraCompras.CalcularCaixinhas(p, lancs);
        Assert.Equal(6, caixas.Count);
        Assert.Equal("Verde", caixas.Single(c => c.Categoria == CategoriaCompra.Aereo).Semaforo);
        Assert.Equal("Amarelo", caixas.Single(c => c.Categoria == CategoriaCompra.Hospedagem).Semaforo);
        var veic = caixas.Single(c => c.Categoria == CategoriaCompra.VeiculoCombustivel);
        Assert.Equal("Vermelho", veic.Semaforo);
        Assert.Equal(-100m, veic.Saldo);
    }

    [Fact]
    public async Task Lancamento_estouro_exige_justificativa_e_sync_app_eh_idempotente()
    {
        using var db = CriarDb();
        var orc = new OrcamentoServico { Titulo = "Orcamento Teste", Status = StatusOrcamentoServico.Aprovado, CriadoPor = "v@afix.com" };
        db.OrcamentosServicos.Add(orc);
        await db.SaveChangesAsync();

        var despesasApp = new List<DespesaTecnicoExternaDto>
        {
            new("101-1", DateTime.UtcNow, 6, "Quilometragem", "Deslocamento Campinas", 180m, "João", "101"),
            new("101-2", DateTime.UtcNow, 3, "Refeição", "Jantar equipe", 95m, "João", "101"),
        };

        var svc = new ComprasService(db, new FakeIntegracaoApp(despesasApp), new AuditoriaService(db));
        var det = await svc.CriarProjetoAsync(new CriarProjetoCompraRequest(
            "Projeto Betim", "Cliente Betim", null, "OS-2026-10", orc.Id, null,
            1000m, 500m, 400m, 300m, 200m, 100m), "compras@afix.com", "Compras", CancellationToken.None);

        var orcAtual = await db.OrcamentosServicos.FindAsync(orc.Id);
        Assert.Equal(StatusOrcamentoServico.EnviadoCompras, orcAtual!.Status);

        // Estouro sem justificativa -> bloqueado
        await Assert.ThrowsAsync<ValidacaoComprasException>(() =>
            svc.LancarDespesaAsync(det.Resumo.Id, new CriarLancamentoCompraRequest(
                CategoriaCompra.Hospedagem, DateTime.UtcNow, "Hotel caro", null, 700m, null, null, null),
                "compras@afix.com", CancellationToken.None));

        // Estouro com justificativa -> permitido
        var aposJust = await svc.LancarDespesaAsync(det.Resumo.Id, new CriarLancamentoCompraRequest(
            CategoriaCompra.Hospedagem, DateTime.UtcNow, "Hotel caro", "Ibis", 700m, "NF-1", null, "Feira na cidade"),
            "compras@afix.com", CancellationToken.None);
        Assert.Equal(-200m, aposJust!.Caixinhas.Single(c => c.Categoria == CategoriaCompra.Hospedagem).Saldo);

        // 1a sincronização App -> 2 importados
        var s1 = await svc.SincronizarAppTecnicosAsync(det.Resumo.Id, "compras@afix.com", "Compras", CancellationToken.None);
        Assert.True(s1!.Conectado);
        Assert.Equal(2, s1.Importados);

        // 2a sincronização App -> 0 importados, 2 ignorados (idempotência!)
        var s2 = await svc.SincronizarAppTecnicosAsync(det.Resumo.Id, "compras@afix.com", "Compras", CancellationToken.None);
        Assert.Equal(0, s2!.Importados);
        Assert.Equal(2, s2.Ignorados);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
