using System.IO.Compression;
using System.Text;
using System.Text.Json.Serialization;
using CalculoDespesas.Api.Controllers;
using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Domain.Crm;
using CalculoDespesas.Domain.Ia;
using CalculoDespesas.Domain.Seguranca;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Crm;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Ia;
using CalculoDespesas.Infrastructure.Pesquisa;
using CalculoDespesas.Infrastructure.Servicos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var porta = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(porta)) builder.WebHost.UseUrls($"http://0.0.0.0:{porta}");

var provider = builder.Configuration["DATABASE_PROVIDER"]
    ?? builder.Configuration["Database:Provider"]
    ?? "Sqlite";

var dataDir = builder.Configuration["DATA_DIR"] ?? Path.Combine(builder.Environment.ContentRootPath, "data");
if (!string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
    Directory.CreateDirectory(dataDir);

var rawConn = builder.Configuration.GetConnectionString("Default");
var conn = !string.IsNullOrWhiteSpace(rawConn)
    ? rawConn
    : (string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase)
        ? throw new InvalidOperationException("ConnectionStrings:Default é obrigatória quando DATABASE_PROVIDER=SqlServer.")
        : $"Data Source={Path.Combine(dataDir, "afixvendas.db")}");

var authOptions = new AuthOptions(builder.Configuration, builder.Environment.IsProduction());
builder.Services.AddSingleton(authOptions);
builder.Services.AddInfraestrutura(conn, provider);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "AfixVendas",
            ValidateAudience = true,
            ValidAudience = "AfixVendas",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(authOptions.JwtSecret)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(2),
        };
        o.Events = new JwtBearerEvents
        {
            OnChallenge = ctx =>
            {
                if (ctx.Request.Path.StartsWithSegments("/mcp"))
                {
                    ctx.HandleResponse();
                    var baseUrl = OAuthMcpController.ObterBaseUrlPublica(ctx.Request, builder.Configuration);
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    ctx.Response.Headers.WWWAuthenticate =
                        $"Bearer realm=\"AfixVendas\", resource_metadata=\"{baseUrl}/.well-known/oauth-protected-resource\"";
                }
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c => c.SwaggerDoc("v1", new()
{
    Title = "AfixVendas — AFIXCODE",
    Version = "v1",
    Description = "API de precificação, despesas e compras da AFIXCODE.",
}));

builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/json", "image/svg+xml"]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    if (allowedOrigins.Length > 0)
        p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
    else if (builder.Environment.IsDevelopment())
        p.WithOrigins("http://localhost:4200", "https://localhost:4200").AllowAnyHeader().AllowAnyMethod();
    // Em Produção sem Cors:AllowedOrigins configurado, nenhuma origem externa é liberada (same-origin no IIS).
}));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
    var adminTemp = new Usuario { Email = authOptions.InitialAdminEmail };
    var adminHash = string.IsNullOrEmpty(authOptions.InitialAdminPassword)
        ? null
        : authService.HashSenha(adminTemp, authOptions.InitialAdminPassword);

    await db.GarantirSeedAsync(authOptions.InitialAdminEmail, adminHash);
    await app.Services.GetRequiredService<ChaveAnthropic>().CarregarAsync(db);
    await app.Services.GetRequiredService<GeminiConfigService>().CarregarAsync(db);
    await app.Services.GetRequiredService<AfixCrmConfigService>().CarregarAsync(db);
}

app.UseExceptionHandler(e => e.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    (int status, object corpo) = ex switch
    {
        ValidacaoException v => (400, new { erro = "Dados inválidos", detalhes = v.Erros }),
        ValidacaoServicosException vs => (400, new { erro = "Dados inválidos", detalhes = vs.Erros }),
        ValidacaoViagemV2Exception vv => (400, new { erro = "Dados inválidos", detalhes = vv.Erros }),
        ValidacaoIaException via => (400, new { erro = via.Erros.FirstOrDefault() ?? "Erro na requisição de IA", detalhes = via.Erros }),
        ValidacaoComprasException vc => (400, new { erro = vc.Erros.FirstOrDefault() ?? "Dados inválidos em Compras", detalhes = vc.Erros }),
        ValidacaoCrmException vcrm => (400, new { erro = vcrm.Erros.FirstOrDefault() ?? "Erro na integração AfixCRM", detalhes = vcrm.Erros }),
        CalculoDespesas.Domain.Inventario.ValidacaoInventarioException vi => (400, new { erro = "Dados inválidos", detalhes = vi.Erros }),
        InvalidOperationException io => (400, new { erro = io.Message, detalhes = new List<string>() }),
        _ => (500, new
        {
            erro = app.Environment.IsDevelopment()
                ? "Erro interno: " + ex?.Message
                : "Erro interno no servidor. Tente novamente ou contate o suporte.",
            detalhes = new List<string>(),
        }),
    };
    if (status >= 500 && ex is not null)
        ctx.RequestServices.GetRequiredService<ILogger<Program>>().LogError(ex, "Erro não tratado em {Method} {Path}", ctx.Request.Method, ctx.Request.Path);
    ctx.Response.StatusCode = status;
    await ctx.Response.WriteAsJsonAsync(corpo);
}));

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
});
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});
app.UseResponseCompression();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var nome = ctx.File.Name;
        ctx.Context.Response.Headers.CacheControl = nome == "index.html" ? "no-cache"
            : System.Text.RegularExpressions.Regex.IsMatch(nome, @"-[A-Za-z0-9_-]{8,}\.(js|css)$") ? "public, max-age=31536000, immutable"
            : "public, max-age=3600";
    },
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok", sistema = "AfixVendas", versao = "0.1.0" }))
   .AllowAnonymous();
app.MapFallback(async ctx =>
{
    if (ctx.Request.Path.StartsWithSegments("/api")
        || ctx.Request.Path.StartsWithSegments("/swagger")
        || Path.HasExtension(ctx.Request.Path.Value))
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    ctx.Response.ContentType = "text/html; charset=utf-8";
    ctx.Response.Headers.CacheControl = "no-cache";
    var indexPath = Path.Combine(
        app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"),
        "index.html");
    if (File.Exists(indexPath))
        await ctx.Response.SendFileAsync(indexPath);
    else
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
});

app.Run();

public partial class Program;
