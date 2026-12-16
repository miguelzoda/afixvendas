using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Infrastructure.Mcp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace CalculoDespesas.Api.Controllers;

public record DynamicClientRegistrationRequest(
    [property: JsonPropertyName("client_name")] string? ClientName,
    [property: JsonPropertyName("redirect_uris")] List<string>? RedirectUris,
    [property: JsonPropertyName("token_endpoint_auth_method")] string? TokenEndpointAuthMethod);

[ApiController]
public class OAuthMcpController(
    OAuthMcpService oauth,
    IConfiguration config) : ControllerBase
{
    public static string ObterBaseUrlPublica(HttpRequest req, IConfiguration cfg)
    {
        var configurada = cfg["Mcp:PublicBaseUrl"] ?? Environment.GetEnvironmentVariable("Mcp__PublicBaseUrl");
        if (!string.IsNullOrWhiteSpace(configurada))
            return configurada.Trim().TrimEnd('/');

        var proto = req.Headers["X-Forwarded-Proto"].FirstOrDefault();
        var host = req.Headers["X-Forwarded-Host"].FirstOrDefault();
        var scheme = string.IsNullOrWhiteSpace(proto) ? req.Scheme : proto.Split(',')[0].Trim();
        var hostVal = string.IsNullOrWhiteSpace(host) ? req.Host.ToString() : host.Split(',')[0].Trim();
        return $"{scheme}://{hostVal}".TrimEnd('/');
    }

    // RFC 9728 — Protected Resource Metadata
    [AllowAnonymous]
    [HttpGet("/.well-known/oauth-protected-resource")]
    [HttpGet("/.well-known/oauth-protected-resource/mcp")]
    public IActionResult ProtectedResourceMetadata()
    {
        var baseUrl = ObterBaseUrlPublica(Request, config);
        return Ok(new
        {
            resource = $"{baseUrl}/mcp",
            authorization_servers = new[] { baseUrl },
            scopes_supported = new[] { "mcp:tools" },
            bearer_methods_supported = new[] { "header" },
        });
    }

    // RFC 8414 — Authorization Server Metadata
    [AllowAnonymous]
    [HttpGet("/.well-known/oauth-authorization-server")]
    [HttpGet("/.well-known/openid-configuration")]
    public IActionResult AuthorizationServerMetadata()
    {
        var baseUrl = ObterBaseUrlPublica(Request, config);
        return Ok(new
        {
            issuer = baseUrl,
            authorization_endpoint = $"{baseUrl}/oauth/authorize",
            token_endpoint = $"{baseUrl}/oauth/token",
            registration_endpoint = $"{baseUrl}/oauth/register",
            response_types_supported = new[] { "code" },
            grant_types_supported = new[] { "authorization_code", "refresh_token" },
            code_challenge_methods_supported = new[] { "S256" },
            token_endpoint_auth_methods_supported = new[] { "none" },
            scopes_supported = new[] { "mcp:tools" },
        });
    }

    // RFC 7591 — Dynamic Client Registration
    [AllowAnonymous]
    [HttpPost("/oauth/register")]
    public async Task<IActionResult> Register([FromBody] DynamicClientRegistrationRequest req, CancellationToken ct)
    {
        var (ok, erro, cliente) = await oauth.RegistrarClienteAsync(req.ClientName, req.RedirectUris, ct);
        if (!ok || cliente is null)
            return BadRequest(new { error = "invalid_client_metadata", error_description = erro });

        return StatusCode(StatusCodes.Status201Created, new
        {
            client_id = cliente.ClientId,
            client_name = cliente.ClientName,
            redirect_uris = cliente.RedirectUris,
            token_endpoint_auth_method = cliente.TokenEndpointAuthMethod,
            grant_types = new[] { "authorization_code", "refresh_token" },
            response_types = new[] { "code" },
        });
    }

    [AllowAnonymous]
    [HttpGet("/oauth/authorize")]
    public async Task<IActionResult> AuthorizeGet(
        [FromQuery(Name = "client_id")] string? clientId,
        [FromQuery(Name = "redirect_uri")] string? redirectUri,
        [FromQuery(Name = "response_type")] string? responseType,
        [FromQuery(Name = "code_challenge")] string? codeChallenge,
        [FromQuery(Name = "code_challenge_method")] string? codeChallengeMethod,
        [FromQuery(Name = "state")] string? state,
        [FromQuery(Name = "scope")] string? scope,
        CancellationToken ct)
    {
        var (ok, erro, clientName) = await oauth.ValidarPedidoAutorizacaoAsync(
            clientId, redirectUri, responseType, codeChallenge, codeChallengeMethod, ct);

        if (!ok)
            return BadRequest(RenderizarErroHtml(erro ?? "Requisição OAuth inválida."));

        return Content(
            RenderizarLoginHtml(clientName!, clientId!, redirectUri!, codeChallenge!, state ?? "", scope ?? "mcp:tools", null),
            "text/html; charset=utf-8");
    }

    [AllowAnonymous]
    [HttpPost("/oauth/authorize")]
    public async Task<IActionResult> AuthorizePost(CancellationToken ct)
    {
        var form = await Request.ReadFormAsync(ct);
        var clientId = form["client_id"].ToString();
        var redirectUri = form["redirect_uri"].ToString();
        var codeChallenge = form["code_challenge"].ToString();
        var state = form["state"].ToString();
        var scope = form["scope"].ToString();
        var email = form["email"].ToString();
        var senha = form["senha"].ToString();

        var (valido, erroValidacao, clientName) = await oauth.ValidarPedidoAutorizacaoAsync(
            clientId, redirectUri, "code", codeChallenge, "S256", ct);
        if (!valido)
            return BadRequest(RenderizarErroHtml(erroValidacao ?? "Requisição OAuth inválida."));

        var (ok, erro, code) = await oauth.EmitirCodigoAutorizacaoAsync(
            clientId, redirectUri, codeChallenge, scope, email, senha, ct);

        if (!ok || string.IsNullOrEmpty(code))
        {
            return Content(
                RenderizarLoginHtml(clientName!, clientId, redirectUri, codeChallenge, state, scope, erro ?? "Credenciais inválidas."),
                "text/html; charset=utf-8");
        }

        var sep = redirectUri.Contains('?') ? "&" : "?";
        var destino = $"{redirectUri}{sep}code={Uri.EscapeDataString(code)}";
        if (!string.IsNullOrEmpty(state))
            destino += $"&state={Uri.EscapeDataString(state)}";

        return Redirect(destino);
    }

    [AllowAnonymous]
    [HttpPost("/oauth/token")]
    public async Task<IActionResult> Token(CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";

        string? grantType = null;
        string? code = null;
        string? redirectUri = null;
        string? clientId = null;
        string? codeVerifier = null;
        string? refreshToken = null;

        if (Request.HasFormContentType)
        {
            var f = await Request.ReadFormAsync(ct);
            grantType = f["grant_type"];
            code = f["code"];
            redirectUri = f["redirect_uri"];
            clientId = f["client_id"];
            codeVerifier = f["code_verifier"];
            refreshToken = f["refresh_token"];
        }
        else
        {
            using var doc = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
            var r = doc.RootElement;
            string? S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            grantType = S("grant_type");
            code = S("code");
            redirectUri = S("redirect_uri");
            clientId = S("client_id");
            codeVerifier = S("code_verifier");
            refreshToken = S("refresh_token");
        }

        OAuthTokenEmitidoDto res = grantType switch
        {
            "authorization_code" => await oauth.TrocarCodigoPorTokenAsync(code, clientId, redirectUri, codeVerifier, ct),
            "refresh_token" => await oauth.RenovarRefreshTokenAsync(refreshToken, clientId, ct),
            _ => new(false, "unsupported_grant_type", "Use grant_type=authorization_code ou refresh_token.", null, null, 0, null),
        };

        if (!res.Sucesso)
            return BadRequest(new { error = res.Erro, error_description = res.ErroDescricao });

        return Ok(new
        {
            access_token = res.AccessToken,
            token_type = "Bearer",
            expires_in = res.ExpiresIn,
            refresh_token = res.RefreshToken,
            scope = res.Scope,
        });
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("/api/v1/mcp/admin/status")]
    public Task<McpStatusAdminDto> StatusAdmin(CancellationToken ct) =>
        oauth.ObterStatusAdminAsync(ct);

    [Authorize(Roles = "Admin")]
    [HttpPost("/api/v1/mcp/admin/revogar-sessoes")]
    public async Task<ActionResult<object>> RevogarSessoes(CancellationToken ct)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        int revogadas = await oauth.RevogarTodasSessoesAsync(email, ct);
        return Ok(new { revogadas, mensagem = $"{revogadas} sessão(ões) MCP revogada(s)." });
    }

    private static string RenderizarErroHtml(string erro)
    {
        var e = WebUtility.HtmlEncode(erro);
        return $"<!DOCTYPE html><html lang='pt-BR'><body style='font-family:sans-serif;padding:40px;background:#f5f7fa;color:#131b2e'><h2>Erro na autorização OAuth</h2><p>{e}</p></body></html>";
    }

    private static string RenderizarLoginHtml(
        string clientName,
        string clientId,
        string redirectUri,
        string codeChallenge,
        string state,
        string scope,
        string? erro)
    {
        string E(string v) => WebUtility.HtmlEncode(v);
        var blocoErro = string.IsNullOrWhiteSpace(erro)
            ? ""
            : $"<div style='background:#fdecec;color:#8c1d18;padding:10px 12px;border-radius:8px;margin-bottom:14px;font-size:14px;'>{E(erro)}</div>";

        return $$"""
            <!DOCTYPE html>
            <html lang="pt-BR">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>Autorizar Conector MCP · AfixVendas</title>
              <style>
                body { margin:0; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif; background:#f5f7fa; color:#131b2e; display:grid; place-items:center; min-height:100vh; padding:16px; }
                .card { background:#fff; border-radius:16px; padding:28px; max-width:420px; width:100%; box-shadow:0 12px 32px rgba(0,36,73,.12); border-top:5px solid #002449; }
                .badge { display:inline-block; background:#d6f7ff; color:#002449; font-weight:700; font-size:12px; padding:4px 10px; border-radius:999px; margin-bottom:10px; }
                h1 { margin:0 0 6px; font-size:20px; color:#002449; }
                p { margin:0 0 18px; font-size:14px; color:#4c5770; line-height:1.45; }
                label { display:block; font-size:13px; font-weight:600; margin-bottom:5px; }
                input[type=email], input[type=password] { width:100%; box-sizing:border-box; padding:11px 12px; border:1px solid #b7c0ce; border-radius:10px; margin-bottom:14px; font-size:15px; }
                button { width:100%; padding:12px; border:none; border-radius:10px; background:#002449; color:#fff; font-weight:700; font-size:15px; cursor:pointer; }
                button:hover { background:#003366; }
              </style>
            </head>
            <body>
              <div class="card">
                <span class="badge">AfixVendas · MCP OAuth 2.1</span>
                <h1>Conectar {{E(clientName)}}</h1>
                <p>Entre com seu usuário AfixVendas para autorizar acesso seguro às ferramentas permitidas ao seu perfil.</p>
                {{blocoErro}}
                <form method="post" action="/oauth/authorize">
                  <input type="hidden" name="client_id" value="{{E(clientId)}}" />
                  <input type="hidden" name="redirect_uri" value="{{E(redirectUri)}}" />
                  <input type="hidden" name="code_challenge" value="{{E(codeChallenge)}}" />
                  <input type="hidden" name="state" value="{{E(state)}}" />
                  <input type="hidden" name="scope" value="{{E(scope)}}" />
                  <label for="email">E-mail corporativo</label>
                  <input id="email" name="email" type="email" required autocomplete="username" />
                  <label for="senha">Senha</label>
                  <input id="senha" name="senha" type="password" required autocomplete="current-password" />
                  <button type="submit">Autorizar acesso MCP</button>
                </form>
              </div>
            </body>
            </html>
            """;
    }
}
