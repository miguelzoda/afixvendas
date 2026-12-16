using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Domain.Crm;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Compras;
using CalculoDespesas.Infrastructure.Crm;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace CalculoDespesas.Tests;

public class ComprasECrmApiTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_comp_crm_api_" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    public ComprasECrmApiTests()
    {
        Directory.CreateDirectory(_tempDir);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("DATABASE_PROVIDER", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempDir, "comp_crm.db")}");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAfixCrmClient>();
                services.AddSingleton<IAfixCrmClient, StubAfixCrmClient>();

                services.RemoveAll<IIntegracaoDespesasTecnicos>();
                services.AddSingleton<IIntegracaoDespesasTecnicos>(new StubAppDespesas());
            });
        });
    }

    private sealed class StubAppDespesas : IIntegracaoDespesasTecnicos
    {
        public bool Configurada => true;
        public Task<(bool Ok, string Mensagem)> TestarConexaoAsync(CancellationToken ct) => Task.FromResult((true, "OK Stub"));
        public Task<List<DespesaTecnicoExternaDto>> BuscarPorProjetoAsync(string codigoProjeto, CancellationToken ct) =>
            Task.FromResult<List<DespesaTecnicoExternaDto>>(
            [
                new("rel-99-1", DateTime.UtcNow, 6, "KM", "KM Base-Cliente", 240m, "Carlos", "99"),
            ]);
    }

    private sealed class StubAfixCrmClient(AfixCrmConfigService cfg) : IAfixCrmClient
    {
        public Task<ResultadoTesteCrmDto> TestarConexaoAsync(CancellationToken ct) =>
            Task.FromResult(new ResultadoTesteCrmDto(true, cfg.Ambiente, "Stub CRM OK", 12));

        public Task<List<CrmEmpresaDto>> BuscarEmpresasAsync(string? busca, CancellationToken ct) =>
            Task.FromResult<List<CrmEmpresaDto>>([new("emp-1", "Empresa Stub SA", "00.000.000/0001-00", "Campinas", "SP")]);

        public Task<List<CrmNegocioDto>> ListarNegociosAsync(string? companyId, CancellationToken ct) =>
            Task.FromResult<List<CrmNegocioDto>>([new("deal-1", "Inventário 2026", "Aberto", "emp-1", "Empresa Stub SA", 45000m, "Proposta")]);

        public Task<CrmReferenciasPropostaDto> ObterReferenciasPropostaAsync(string? buscaCatalogo, CancellationToken ct) =>
            Task.FromResult(new CrmReferenciasPropostaDto(
                [new("mod-1", "Modelo Padrão")],
                [new("pag-1", "30 dias")],
                [new("cat-1", "Inventário Físico", 1000m, "Serv")]));

        public Task<CrmPublicarPropostaResponse> PublicarPropostaAsync(string dealId, CrmPublicarPropostaRequest req, CancellationToken ct) =>
            Task.FromResult(new CrmPublicarPropostaResponse("prop-123", "https://crm.afixcode.com.br/p/prop-123", cfg.Ambiente, "Publicada stub"));
    }

    private async Task<string> LoginComoAsync(HttpClient client, string email, string senha)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, senha });
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task Rbac_compras_comercial_admin_e_fluxos_integrados()
    {
        using var client = _factory.CreateClient();
        var adminToken = await LoginComoAsync(client, "admin@afixcode.com.br", "Afix@2026!");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();

            var comprasUser = new Usuario { Nome = "Comprador", Email = "compras@afixcode.com.br", Perfil = PerfilUsuario.Compras, Ativo = true };
            comprasUser.SenhaHash = auth.HashSenha(comprasUser, "Compras@2026");

            var comercialUser = new Usuario { Nome = "Vendedor", Email = "vendas4@afixcode.com.br", Perfil = PerfilUsuario.Comercial, Ativo = true };
            comercialUser.SenhaHash = auth.HashSenha(comercialUser, "Vendas@2026");

            db.Usuarios.AddRange(comprasUser, comercialUser);
            await db.SaveChangesAsync();
        }

        var comprasToken = await LoginComoAsync(client, "compras@afixcode.com.br", "Compras@2026");
        var comercialToken = await LoginComoAsync(client, "vendas4@afixcode.com.br", "Vendas@2026");

        // 1. Admin configura AfixCRM em ambiente de testes
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var crmCfgResp = await client.PutAsJsonAsync("/api/v1/crm/config", new ConfigurarCrmRequest("https://sistemas.afixcode.com.br/afixcrm-api", "tok-teste-123456", "teste"));
        Assert.Equal(HttpStatusCode.OK, crmCfgResp.StatusCode);

        // 2. Comercial cria projeto de compras (Enviar p/ Compras) e publica proposta no AfixCRM
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comercialToken);
        var criarProj = await client.PostAsJsonAsync("/api/v1/compras/projetos", new CriarProjetoCompraRequest(
            "Projeto Stub", "Empresa Stub SA", null, "OS-99", null, "deal-1",
            1000m, 1000m, 500m, 300m, 200m, 100m));
        Assert.Equal(HttpStatusCode.OK, criarProj.StatusCode);
        var projCriado = await criarProj.Content.ReadFromJsonAsync<ProjetoCompraDetalheDto>(JsonOpts);
        Assert.NotNull(projCriado);

        // Comercial NÃO pode listar/lançar em Compras (403) nem configurar CRM (403)
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/compras/projetos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/crm/config")).StatusCode);

        // Comercial publica proposta no AfixCRM (200)
        var pubResp = await client.PostAsJsonAsync("/api/v1/crm/negocios/deal-1/propostas", new CrmPublicarPropostaRequest(
            "mod-1", "pag-1", 15, "Nota", true, true, null, [new("cat-1", 1m, 0m, 15000m)]));
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);
        var pub = await pubResp.Content.ReadFromJsonAsync<CrmPublicarPropostaResponse>();
        Assert.Equal("prop-123", pub!.ProposalId);
        Assert.Equal("teste", pub.Ambiente);

        // 3. Perfil Compras NÃO acessa Serviços (403) nem CRM (403), mas lança e sincroniza App (200)
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comprasToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/servicos/referencias")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/crm/status")).StatusCode);

        var lancarResp = await client.PostAsJsonAsync($"/api/v1/compras/projetos/{projCriado!.Resumo.Id}/lancamentos", new CriarLancamentoCompraRequest(
            CategoriaCompra.Hospedagem, DateTime.UtcNow, "Hotel Campinas", "Ibis", 450m, "NF-10", null, null));
        Assert.Equal(HttpStatusCode.OK, lancarResp.StatusCode);

        var syncResp = await client.PostAsync($"/api/v1/compras/projetos/{projCriado.Resumo.Id}/sincronizar-app", null);
        Assert.Equal(HttpStatusCode.OK, syncResp.StatusCode);
        var sync = await syncResp.Content.ReadFromJsonAsync<ResultadoSyncAppTecnicosDto>(JsonOpts);
        Assert.Equal(1, sync!.Importados);
    }

    private sealed class FakeCrmHandler : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path, string? Body, string? Ambiente)> Chamadas { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.PathAndQuery;
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var amb = request.Headers.TryGetValues("X-Ambiente", out var vals) ? vals.FirstOrDefault() : null;
            Chamadas.Add((request.Method, path, body, amb));

            object respObj = path switch
            {
                var p when p.Contains("/api/crm/companies") => new
                {
                    items = new[] { new { id = "emp-real", nome = "AFIX LTDA", cnpj = "41.955.379/0001-70", enderecoCidade = "São Paulo" } }
                },
                var p when p.Contains("/api/crm/deals?status=Aberto") => new
                {
                    items = new[] { new { id = "deal-real", titulo = "Inventário", statusNome = "Aberto", companyId = "emp-real", nomeEmpresa = "AFIX LTDA", valor = 12000m, nomeEtapa = "Proposta" } }
                },
                var p when p.EndsWith("/api/crm/proposal-models") => new object[]
                {
                    new { id = "m-inativo", nome = "Antigo", ativo = false },
                    new { id = "m-ativo", nome = "SERVIÇOS COMPLETA 2025/2026", ativo = true },
                },
                var p when p.EndsWith("/api/crm/proposal-payment-forms") => new object[]
                {
                    new { id = "pag-mrr", nome = "Mensalidade", cobranca = "MRR" },
                    new { id = "pag-ps", nome = "2 parcelas", cobranca = "P&S" },
                },
                var p when p.Contains("/api/crm/proposal-catalog") => new object[]
                {
                    new { id = "cat-1", nome = "Inventário físico", preco = 0m, unidade = "UN" },
                },
                var p when p.EndsWith("/api/crm/deals/deal-real/proposals") => new { id = "prop-99", sigla = "20418" },
                var p when p.EndsWith("/api/crm/deals/deal-real/proposals/prop-99/link") => new { url = "https://sistemas.afixcode.com.br/afixcrm/propostas/publica/tok" },
                var p when p.EndsWith("/api/crm/deals/deal-real/data/notes/items") => new { ok = true },
                _ => new { },
            };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(respObj), System.Text.Encoding.UTF8, "application/json"),
            };
        }
    }

    [Fact]
    public async Task AfixCrmHttpClient_mapeia_payloads_reais_e_envia_nota_com_body()
    {
        var cfgBuilder = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AfixCrm:BaseUrl"] = "https://sistemas.afixcode.com.br/afixcrm-api",
            ["AfixCrm:ApiKey"] = "token-teste-123456",
            ["AfixCrm:Ambiente"] = "teste",
        });
        var cfgSvc = new AfixCrmConfigService(cfgBuilder.Build());
        var handler = new FakeCrmHandler();
        var http = new HttpClient(handler);
        var client = new AfixCrmHttpClient(http, cfgSvc, NullLogger<AfixCrmHttpClient>.Instance);

        var emps = await client.BuscarEmpresasAsync("afix", CancellationToken.None);
        Assert.Single(emps);
        Assert.Equal("São Paulo", emps[0].Cidade);

        var deals = await client.ListarNegociosAsync(null, CancellationToken.None);
        Assert.Single(deals);
        Assert.Equal("Aberto", deals[0].Status);
        Assert.Equal("AFIX LTDA", deals[0].EmpresaNome);
        Assert.Equal("Proposta", deals[0].Etapa);

        var refs = await client.ObterReferenciasPropostaAsync(null, CancellationToken.None);
        Assert.Single(refs.Modelos);
        Assert.Equal("m-ativo", refs.Modelos[0].Id);
        Assert.Equal("pag-ps", refs.FormasPagamento[0].Id);
        Assert.Equal("2 parcelas (P&S)", refs.FormasPagamento[0].Nome);

        var pub = await client.PublicarPropostaAsync("deal-real", new CrmPublicarPropostaRequest(
            "m-ativo", "pag-ps", 15, "Resumo Proposta", true, true, null, [new("cat-1", 1m, 0m, 1000m)]),
            CancellationToken.None);

        Assert.Equal("prop-99", pub.ProposalId);
        Assert.Contains("#20418", pub.Mensagem);
        Assert.NotNull(pub.LinkPublico);

        var notaCall = handler.Chamadas.Single(c => c.Path.EndsWith("/data/notes/items"));
        Assert.Equal("teste", notaCall.Ambiente);
        Assert.Contains("\"body\":\"Resumo Proposta\"", notaCall.Body);
        Assert.Contains("\"title\":\"Proposta AfixVendas\"", notaCall.Body);
    }

    public void Dispose()
    {
        _factory.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
