using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Servicos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CalculoDespesas.Tests;

public class ServicosApiTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_servicos_" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    public ServicosApiTests()
    {
        Directory.CreateDirectory(_tempDir);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("DATABASE_PROVIDER", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempDir, "servicos.db")}");
        });
    }

    private async Task<string> LoginComoAsync(HttpClient client, string email, string senha)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, senha });
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task Fluxo_completo_snapshot_imutavel_revisao_e_rbac_admin_vs_comercial()
    {
        using var client = _factory.CreateClient();
        var adminToken = await LoginComoAsync(client, "admin@afixcode.com.br", "Afix@2026!");

        // Cria usuário Comercial para testar RBAC
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var u = new Usuario { Nome = "Vendedor", Email = "vendas@afixcode.com.br", Perfil = PerfilUsuario.Comercial, Ativo = true };
            u.SenhaHash = auth.HashSenha(u, "Vendas@2026");
            db.Usuarios.Add(u);
            await db.SaveChangesAsync();
        }
        var comercialToken = await LoginComoAsync(client, "vendas@afixcode.com.br", "Vendas@2026");

        // 1. Comercial calcula e salva orçamento
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comercialToken);

        var refsResp = await client.GetAsync("/api/v1/servicos/referencias");
        Assert.Equal(HttpStatusCode.OK, refsResp.StatusCode);

        var req = new CalculoServicosRequest
        {
            Titulo = "Teste Snapshot Indústria",
            Cnpj = "12.345.678/0001-99",
            RazaoSocial = "Indústria Teste SA",
            AnoReferencia = 2026,
            SetorId = 6,
            QtdInventario = 5000,
            QtdContabil = 5000,
            QtdAvaliacao = 5000,
            Viagem = new CalculoViagemV2Request
            {
                ClienteNome = "Indústria Teste SA",
                Unidades = [new UnidadeViagemV2Input { Nome = "Matriz", Cidade = "Campinas", Uf = "SP", QtdeItens = 5000, DistanciaKmOverride = 95m }],
            },
        };

        var salvarResp = await client.PostAsJsonAsync("/api/v1/servicos/orcamentos", req);
        Assert.Equal(HttpStatusCode.OK, salvarResp.StatusCode);
        var salvo = await salvarResp.Content.ReadFromJsonAsync<OrcamentoServicoDetalheDto>(JsonOpts);
        Assert.NotNull(salvo);
        decimal totalOriginal = salvo!.Resumo.TotalProposta;
        Guid orcId = salvo.Resumo.Id;

        // 2. Comercial NÃO pode editar tabela comercial nem aprovar (403 Forbidden)
        var putComercialNegado = await client.PutAsJsonAsync("/api/v1/parametros/servicos/comercial", new ParametrosComerciaisServicos());
        Assert.Equal(HttpStatusCode.Forbidden, putComercialNegado.StatusCode);

        var aprovarNegado = await client.PostAsync($"/api/v1/servicos/orcamentos/{orcId}/aprovar", null);
        Assert.Equal(HttpStatusCode.Forbidden, aprovarNegado.StatusCode);

        // 3. Admin altera salário de cargo no banco
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var cargos = await client.GetFromJsonAsync<List<CargoMdo>>("/api/v1/parametros/servicos/cargos");
        var sup = cargos!.First(c => c.Codigo == "SUP_INV");
        sup.SalarioMensal *= 2m;
        var putCargo = await client.PutAsJsonAsync($"/api/v1/parametros/servicos/cargos/{sup.Id}", sup);
        Assert.Equal(HttpStatusCode.OK, putCargo.StatusCode);

        // 4. Orçamento já salvo mantém snapshot imutável (mesmo TotalProposta)
        var detalhe = await client.GetFromJsonAsync<OrcamentoServicoDetalheDto>($"/api/v1/servicos/orcamentos/{orcId}", JsonOpts);
        Assert.Equal(totalOriginal, detalhe!.Resumo.TotalProposta);

        // 5. Duplicar revisão recalcula com nova tabela, preserva Viagem vinculada e gera Rev. 2
        var dupResp = await client.PostAsync($"/api/v1/servicos/orcamentos/{orcId}/duplicar", null);
        Assert.Equal(HttpStatusCode.OK, dupResp.StatusCode);
        var rev2 = await dupResp.Content.ReadFromJsonAsync<OrcamentoServicoDetalheDto>(JsonOpts);
        Assert.Equal(2, rev2!.Resumo.Revisao);
        Assert.True(rev2.Resumo.TotalProposta > totalOriginal);
        Assert.Equal(1, rev2.Resumo.UnidadesViagem);
        Assert.True(rev2.Resumo.TotalViagem > 0m);
        Assert.NotNull(rev2.ViagemResponse);

        // 5b. Filtrar orçamentos por busca, ano e status
        var listResp = await client.GetFromJsonAsync<List<OrcamentoServicoResumoDto>>("/api/v1/servicos/orcamentos?busca=Ind%C3%BAstria&ano=2026&status=Rascunho", JsonOpts);
        Assert.NotNull(listResp);
        Assert.Contains(listResp!, o => o.Id == rev2.Resumo.Id);

        // 6. Admin aprova orçamento
        var aprovarOk = await client.PostAsync($"/api/v1/servicos/orcamentos/{orcId}/aprovar", null);
        Assert.Equal(HttpStatusCode.OK, aprovarOk.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
