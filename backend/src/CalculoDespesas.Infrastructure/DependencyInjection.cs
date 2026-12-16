using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Compras;
using CalculoDespesas.Infrastructure.Crm;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Ia;
using CalculoDespesas.Infrastructure.Localidade;
using CalculoDespesas.Infrastructure.Operacoes;
using CalculoDespesas.Infrastructure.Mcp;
using CalculoDespesas.Infrastructure.Pesquisa;
using CalculoDespesas.Infrastructure.Servicos;
using CalculoDespesas.Infrastructure.Viagem;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CalculoDespesas.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfraestrutura(
        this IServiceCollection services,
        string connectionString,
        string provider = "Sqlite")
    {
        services.AddDbContext<AppDbContext>(o =>
        {
            if (string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
                o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(3));
            else
                o.UseSqlite(connectionString);
        });

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ChaveAnthropic>();
        services.AddSingleton<GeminiConfigService>();
        services.AddSingleton<AfixCrmConfigService>();
        services.AddSingleton<IIntegracaoDespesasTecnicos, AfixDespesasSqlReader>();
        services.AddScoped<AuthService>();
        services.AddScoped<AuditoriaService>();
        services.AddScoped<IProvedorPesquisaPrecos, ClaudePesquisaPrecos>();
        services.AddScoped<PesquisaPrecosService>();
        services.AddScoped<GeminiIaService>();
        services.AddScoped<ComprasService>();
        services.AddScoped<LogisticaService>();
        services.AddScoped<OAuthMcpService>();
        services.AddScoped<McpToolDispatcher>();
        services.AddHttpClient<IAfixCrmClient, AfixCrmHttpClient>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(30);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("AfixVendas-AFIXCODE/1.0");
        });
        services.AddHttpClient<IGeminiClient, GeminiHttpClient>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(60);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("AfixVendas-AFIXCODE/1.0");
        });
        services.AddScoped<EstimativaService>();
        services.AddScoped<ParametrosService>();
        services.AddScoped<ServicosOrcamentoService>();
        services.AddScoped<ViagemRotaEnricher>();
        services.AddHttpClient<LocalidadeService>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(10);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("AfixVendas-AFIXCODE/1.0");
        });
        services.AddHttpClient<DistanciaService>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(15);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("AfixVendas-AFIXCODE/1.0");
        });
        services.AddHttpClient<CepMunicipioService>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(10);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("AfixVendas-AFIXCODE/1.0");
        });
        services.AddHttpClient<CnpjService>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(10);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("AfixVendas-AFIXCODE/1.0");
        });
        return services;
    }
}
