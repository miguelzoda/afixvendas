using System.Security.Claims;
using System.Text.Json;
using CalculoDespesas.Infrastructure.Mcp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalculoDespesas.Api.Controllers;

/// <summary>
/// Servidor MCP remoto (Streamable HTTP / JSON-RPC 2.0) protegido por Bearer JWT OAuth 2.1.
/// Compatível com conectores customizados do Claude e ChatGPT.
/// </summary>
[ApiController]
[Authorize]
[Route("mcp")]
public class McpController(McpToolDispatcher dispatcher) : ControllerBase
{
    private const string ProtocolVersion = "2025-03-26";

    [HttpGet]
    public IActionResult GetNaoPermitido()
    {
        Response.Headers.Allow = "POST, DELETE";
        return StatusCode(StatusCodes.Status405MethodNotAllowed);
    }

    [HttpDelete]
    public IActionResult EncerrarSessao() => NoContent();

    [HttpPost]
    public async Task<IActionResult> HandleRpc([FromBody] JsonElement req, CancellationToken ct)
    {
        if (req.ValueKind != JsonValueKind.Object)
            return BadRequest(RpcErro(null, -32600, "Invalid Request"));

        object? id = req.TryGetProperty("id", out var idEl) ? LerId(idEl) : null;
        var method = req.TryGetProperty("method", out var mEl) && mEl.ValueKind == JsonValueKind.String
            ? mEl.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(method))
            return BadRequest(RpcErro(id, -32600, "Invalid Request: method é obrigatório."));

        if (method.StartsWith("notifications/", StringComparison.Ordinal))
            return Accepted();

        var perfil = User.FindFirstValue(ClaimTypes.Role) ?? "";

        switch (method)
        {
            case "initialize":
                Response.Headers["MCP-Session-Id"] = Guid.NewGuid().ToString("N");
                return Ok(RpcOk(id, new
                {
                    protocolVersion = ProtocolVersion,
                    capabilities = new
                    {
                        tools = new { listChanged = false },
                    },
                    serverInfo = new
                    {
                        name = "afixvendas-mcp",
                        version = "1.0.0",
                    },
                    instructions = $"Conectado ao AfixVendas (perfil {perfil}). Use as ferramentas para consultar CNPJ/CNAE, municípios IBGE, simular Ativo Imobilizado, Viagem V2, Estoque e Central de Compras.",
                }));

            case "ping":
                return Ok(RpcOk(id, new { }));

            case "tools/list":
                var tools = dispatcher.ListarFerramentasParaPerfil(perfil);
                return Ok(RpcOk(id, new { tools }));

            case "tools/call":
                if (!req.TryGetProperty("params", out var pEl) || pEl.ValueKind != JsonValueKind.Object ||
                    !pEl.TryGetProperty("name", out var nEl) || nEl.ValueKind != JsonValueKind.String)
                {
                    return Ok(RpcErro(id, -32602, "Invalid params: 'name' é obrigatório."));
                }

                var toolName = nEl.GetString()!;
                JsonElement? args = pEl.TryGetProperty("arguments", out var aEl) ? aEl : null;
                var exec = await dispatcher.ExecutarAsync(toolName, args, User, ct);

                return Ok(RpcOk(id, new
                {
                    content = new[]
                    {
                        new { type = "text", text = exec.TextoJson },
                    },
                    isError = exec.IsError,
                }));

            default:
                return Ok(RpcErro(id, -32601, $"Method not found: {method}"));
        }
    }

    private static object? LerId(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString(),
        JsonValueKind.Number => el.TryGetInt64(out var n) ? n : el.GetDouble(),
        _ => null,
    };

    private static object RpcOk(object? id, object result) => new
    {
        jsonrpc = "2.0",
        id,
        result,
    };

    private static object RpcErro(object? id, int code, string message) => new
    {
        jsonrpc = "2.0",
        id,
        error = new { code, message },
    };
}
