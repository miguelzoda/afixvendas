using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CalculoDespesas.Tests;

public class ViagemV2ApiTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "afixvendas_viagem_" + Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    public ViagemV2ApiTests()
    {
        Directory.CreateDirectory(_tempDir);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("DATABASE_PROVIDER", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path.Combine(_tempDir, "viagem.db")}");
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
    public async Task Busca_ibge_calculo_viagem_exportacao_excel_e_rbac()
    {
        using var client = _factory.CreateClient();
        var adminToken = await LoginComoAsync(client, "admin@afixcode.com.br", "Afix@2026!");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var u = new Usuario { Nome = "Vendedor", Email = "comercial2@afixcode.com.br", Perfil = PerfilUsuario.Comercial, Ativo = true };
            u.SenhaHash = auth.HashSenha(u, "Vendas@2026");
            db.Usuarios.Add(u);
            await db.SaveChangesAsync();
        }
        var comercialToken = await LoginComoAsync(client, "comercial2@afixcode.com.br", "Vendas@2026");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", comercialToken);

        // 1. Busca IBGE 0 ms
        var buscaResp = await client.GetAsync("/api/v1/localidades/buscar?termo=Campinas&uf=SP");
        Assert.Equal(HttpStatusCode.OK, buscaResp.StatusCode);
        var buscaJson = await buscaResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VCP", buscaJson[0].GetProperty("aeroportoIata").GetString());

        // 2. Calcular viagem com DistanciaKmOverride (sem rede OSRM em teste)
        var req = new CalculoViagemV2Request
        {
            ClienteNome = "Empresa Teste",
            ProdutividadePadrao = 150,
            Unidades = [new UnidadeViagemV2Input { Nome = "Campinas", Cidade = "Campinas", Uf = "SP", QtdeItens = 900, DistanciaKmOverride = 95m }],
        };
        var calcResp = await client.PostAsJsonAsync("/api/v1/viagem/calcular", req);
        Assert.Equal(HttpStatusCode.OK, calcResp.StatusCode);
        var calc = await calcResp.Content.ReadFromJsonAsync<CalculoViagemV2Response>(JsonOpts);
        Assert.NotNull(calc);
        Assert.Single(calc!.Unidades);
        Assert.Single(calc.Mapa.Pontos);
        Assert.NotNull(calc.Mapa.Rotas);
        Assert.Single(calc.Mapa.Rotas!);
        Assert.True(calc.Mapa.Rotas![0].Pontos.Count >= 2);

        // 3. Exportar Excel cliente
        var excelResp = await client.PostAsJsonAsync("/api/v1/viagem/exportar/excel", req);
        Assert.Equal(HttpStatusCode.OK, excelResp.StatusCode);
        var bytes = await excelResp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        // 3b. Baixar modelo e importar planilha CSV com alias SP (Alphaville -> Barueri)
        var modeloResp = await client.GetAsync("/api/v1/viagem/importar-modelo");
        Assert.Equal(HttpStatusCode.OK, modeloResp.StatusCode);
        var modeloBytes = await modeloResp.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', modeloBytes[0]);

        using var form = new MultipartFormDataContent();
        var csv = "Unidade;UF;Cidade;Itens\nCD Alphaville;SP;Alphaville;1200\nFilial Campinas;SP;Campinas;800\n";
        form.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(csv)), "arquivo", "locais.csv");
        var impResp = await client.PostAsync("/api/v1/viagem/importar-planilha", form);
        Assert.Equal(HttpStatusCode.OK, impResp.StatusCode);
        var impJson = await impResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2000, impJson.GetProperty("totalItens").GetInt32());
        Assert.Equal("Barueri", impJson.GetProperty("unidades")[0].GetProperty("cidade").GetString());

        // 4. Comercial não pode alterar ParametrosViagemV2 (403); Admin pode (200)
        var putNegado = await client.PutAsJsonAsync("/api/v1/viagem/parametros", new ParametrosViagemV2());
        Assert.Equal(HttpStatusCode.Forbidden, putNegado.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var putOk = await client.PutAsJsonAsync("/api/v1/viagem/parametros", new ParametrosViagemV2 { RaioBateVoltaKm = 120 });
        Assert.Equal(HttpStatusCode.OK, putOk.StatusCode);

        // 5. Viagem mista (Aéreo + PoloTransfer) popula Rotas corretamente na API
        var reqMisto = new CalculoViagemV2Request
        {
            ClienteNome = "Cliente Multi",
            ProdutividadePadrao = 150,
            AgruparPolos = true,
            Unidades =
            [
                new UnidadeViagemV2Input { Nome = "Manaus", Cidade = "Manaus", Uf = "AM", QtdeItens = 600, ModalOverride = ModalViagemV2.AviaoSemCarro, DistanciaKmOverride = 3800m },
                new UnidadeViagemV2Input { Nome = "Blumenau", Cidade = "Blumenau", Uf = "SC", QtdeItens = 3000, ModalOverride = ModalViagemV2.Automatico, DistanciaKmOverride = 650m },
                new UnidadeViagemV2Input { Nome = "Gaspar", Cidade = "Gaspar", Uf = "SC", QtdeItens = 600, ModalOverride = ModalViagemV2.Automatico, DistanciaKmOverride = 640m },
            ],
        };
        var mistoResp = await client.PostAsJsonAsync("/api/v1/viagem/calcular", reqMisto);
        Assert.Equal(HttpStatusCode.OK, mistoResp.StatusCode);
        var misto = await mistoResp.Content.ReadFromJsonAsync<CalculoViagemV2Response>(JsonOpts);
        Assert.NotNull(misto?.Mapa.Rotas);
        Assert.Contains(misto!.Mapa.Rotas!, r => r.TipoTrajeto == "Aereo" && r.Pontos.Count == 28);
        Assert.Contains(misto.Mapa.Rotas!, r => r.Modal == "PoloTransfer");
    }

    public void Dispose()
    {
        _factory.Dispose();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
