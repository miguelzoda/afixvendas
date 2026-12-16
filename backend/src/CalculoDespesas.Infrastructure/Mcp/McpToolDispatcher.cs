using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using CalculoDespesas.Domain.Compras;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Domain.Inventario;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Domain.Viagem;
using CalculoDespesas.Infrastructure.Auth;
using CalculoDespesas.Infrastructure.Compras;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Localidade;
using CalculoDespesas.Infrastructure.Servicos;
using Microsoft.EntityFrameworkCore;

namespace CalculoDespesas.Infrastructure.Mcp;

public record McpToolDefinicao(
    string Name,
    string Description,
    object InputSchema,
    string[] RolesPermitidas);

public record McpToolExecResultado(bool IsError, string TextoJson);

public class McpToolDispatcher(
    AppDbContext db,
    CnpjService cnpjService,
    ServicosOrcamentoService servicosOrc,
    DistanciaService distancias,
    ComprasService comprasService,
    AuditoriaService auditoria)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly JsonSerializerOptions InputOpts = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly IReadOnlyList<McpToolDefinicao> Ferramentas =
    [
        new(
            "consultar_cnpj_setor",
            "Consulta um CNPJ brasileiro na Receita Federal (BrasilAPI) e classifica o CNAE automaticamente em um dos 8 setores Afixcode.",
            Schema(new Dictionary<string, object>
            {
                ["cnpj"] = Prop("string", "CNPJ com 14 dígitos (com ou sem máscara)."),
            }, ["cnpj"]),
            ["Admin", "Comercial"]),

        new(
            "buscar_municipio_ibge",
            "Busca municípios brasileiros na base offline IBGE (5.571 cidades) com código IBGE, coordenadas e aeroporto comercial mais próximo.",
            Schema(new Dictionary<string, object>
            {
                ["termo"] = Prop("string", "Nome parcial ou completo do município."),
                ["uf"] = Prop("string", "Sigla da UF com 2 letras (opcional, ex.: SP, SC, MG)."),
                ["limite"] = Prop("integer", "Quantidade máxima de resultados (1 a 20)."),
            }, ["termo"]),
            ["Admin", "Comercial", "Compras"]),

        new(
            "simular_servicos_ativo_imobilizado",
            "Executa o motor oficial SERVIÇOS (POR HORA) de Ativo Imobilizado, retornando equipe automática, horas por etapa, Itens P&S, total da proposta e semáforo dos pisos mínimos.",
            Schema(new Dictionary<string, object>
            {
                ["setorId"] = Prop("integer", "ID do setor Afixcode (1 a 8; padrão 3 Outras Empresas de Serviços)."),
                ["qtdInventario"] = Prop("integer", "Quantidade de itens no Inventário Físico."),
                ["qtdContabil"] = Prop("integer", "Quantidade de itens na Conciliação Contábil."),
                ["qtdAvaliacao"] = Prop("integer", "Quantidade de itens na Avaliação de Bens."),
                ["incluirSaneamento"] = Prop("boolean", "Se inclui Saneamento contábil (padrão true)."),
                ["empresaFaturamento"] = Prop("string", "Patrimonio (17,60%) ou SolAdm (13,84%)."),
                ["margemPreset"] = Prop("string", "Desespero, Minimo, Padrao, Desejavel, Alta, Excelente ou Top."),
                ["trimestre"] = Prop("integer", "Trimestre comercial (1 a 4)."),
                ["prazoPagamento"] = Prop("string", "Ate30, Ate60, Ate90 ou Mais120."),
                ["regimeDespesasViagem"] = Prop("string", "Reembolso ou InclusasNaNf."),
            }, ["qtdInventario"]),
            ["Admin", "Comercial"]),

        new(
            "calcular_viagem_ativo_imobilizado",
            "Calcula despesas de viagem V2 saindo de São Paulo/SP (5 pax/carro, raio bate-volta 120 km, agrupamento em polos 40 km, FDS Ficar vs Voltar, otimizador com MO real).",
            Schema(new Dictionary<string, object>
            {
                ["produtividadePadrao"] = Prop("integer", "Itens por dia por técnico (padrão 145)."),
                ["regimeFiscal"] = Prop("string", "Reembolso (0%) ou InclusasNaNf (gross-up imposto)."),
                ["empresaFaturamento"] = Prop("string", "Patrimonio ou SolAdm."),
                ["agruparPolos"] = Prop("boolean", "Agrupar cidades vizinhas até 40 km em polos (padrão true)."),
                ["unidades"] = new Dictionary<string, object>
                {
                    ["type"] = "array",
                    ["description"] = "Lista de unidades (nome, cidade, uf, qtdeItens).",
                    ["items"] = Schema(new Dictionary<string, object>
                    {
                        ["nome"] = Prop("string", "Nome da unidade."),
                        ["cidade"] = Prop("string", "Cidade da unidade."),
                        ["uf"] = Prop("string", "UF com 2 letras."),
                        ["qtdeItens"] = Prop("integer", "Quantidade de itens da unidade."),
                    }, ["cidade", "uf", "qtdeItens"]),
                },
            }, ["unidades"]),
            ["Admin", "Comercial"]),

        new(
            "listar_orcamentos_servicos",
            "Lista os orçamentos salvos de Ativo Imobilizado com revisão, status, cliente e totais.",
            Schema(new Dictionary<string, object>
            {
                ["limite"] = Prop("integer", "Quantidade máxima de itens (padrão 20)."),
            }, []),
            ["Admin", "Comercial"]),

        new(
            "simular_inventario_estoque",
            "Executa uma simulação rápida no módulo de Estoque (SKU) preservado do AfixCPMS.",
            Schema(new Dictionary<string, object>
            {
                ["skus"] = Prop("integer", "Quantidade de SKUs a inventariar."),
                ["dias"] = Prop("integer", "Quantidade de dias de trabalho."),
                ["inventariantes"] = Prop("integer", "Quantidade de inventariantes."),
                ["margem"] = Prop("number", "Margem desejada em fração (ex.: 0.25 para 25%)."),
            }, ["skus", "dias", "inventariantes"]),
            ["Admin", "Comercial"]),

        new(
            "listar_projetos_compras",
            "Lista os projetos da Central de Compras com totais orçados, realizados e saldo global.",
            Schema(new Dictionary<string, object>
            {
                ["busca"] = Prop("string", "Filtro por título, cliente ou código de projeto (opcional)."),
            }, []),
            ["Admin", "Compras"]),

        new(
            "consultar_budget_projeto_compras",
            "Retorna as 6 caixinhas de budget (Aéreo, Hospedagem, Veículo, Alimentação, Placas, Outros) e os lançamentos recentes de um projeto.",
            Schema(new Dictionary<string, object>
            {
                ["projetoId"] = Prop("string", "UUID do projeto na Central de Compras."),
            }, ["projetoId"]),
            ["Admin", "Compras"]),

        new(
            "lancar_despesa_compras",
            "Registra uma despesa manual em uma caixinha do projeto de Compras (exige justificativaEstouro se ultrapassar o budget).",
            Schema(new Dictionary<string, object>
            {
                ["projetoId"] = Prop("string", "UUID do projeto."),
                ["categoria"] = Prop("string", "Aereo, Hospedagem, VeiculoCombustivel, Alimentacao, PlacasInsumos ou Outros."),
                ["descricao"] = Prop("string", "Descrição da despesa."),
                ["valor"] = Prop("number", "Valor em Reais (> 0)."),
                ["fornecedor"] = Prop("string", "Fornecedor (opcional)."),
                ["numeroNfOuRecibo"] = Prop("string", "NF ou recibo (opcional)."),
                ["justificativaEstouro"] = Prop("string", "Obrigatória caso o valor estoure o saldo da caixinha."),
            }, ["projetoId", "categoria", "descricao", "valor"]),
            ["Admin", "Compras"]),
    ];

    public List<object> ListarFerramentasParaPerfil(string perfil)
    {
        return Ferramentas
            .Where(f => f.RolesPermitidas.Contains(perfil, StringComparer.OrdinalIgnoreCase))
            .Select(f => (object)new
            {
                name = f.Name,
                description = f.Description,
                inputSchema = f.InputSchema,
            })
            .ToList();
    }

    public async Task<McpToolExecResultado> ExecutarAsync(
        string toolName,
        JsonElement? args,
        ClaimsPrincipal user,
        CancellationToken ct)
    {
        var perfil = user.FindFirstValue(ClaimTypes.Role) ?? "";
        var email = user.FindFirstValue(ClaimTypes.Email) ?? "mcp";
        var def = Ferramentas.FirstOrDefault(f => string.Equals(f.Name, toolName, StringComparison.Ordinal));

        if (def is null)
            return Erro($"Ferramenta '{toolName}' não encontrada.");

        if (!def.RolesPermitidas.Contains(perfil, StringComparer.OrdinalIgnoreCase))
            return Erro($"Acesso negado: perfil '{perfil}' não possui permissão para '{toolName}'.");

        var a = args ?? JsonDocument.Parse("{}").RootElement;

        try
        {
            return toolName switch
            {
                "consultar_cnpj_setor" => await ExecutarCnpjAsync(a, ct),
                "buscar_municipio_ibge" => ExecutarBuscarIbge(a),
                "simular_servicos_ativo_imobilizado" => await ExecutarSimularServicosAsync(a, ct),
                "calcular_viagem_ativo_imobilizado" => await ExecutarCalcularViagemAsync(a, ct),
                "listar_orcamentos_servicos" => await ExecutarListarOrcamentosAsync(a, ct),
                "simular_inventario_estoque" => ExecutarInventarioAsync(a),
                "listar_projetos_compras" => await ExecutarListarComprasAsync(a, ct),
                "consultar_budget_projeto_compras" => await ExecutarDetalheComprasAsync(a, ct),
                "lancar_despesa_compras" => await ExecutarLancarDespesaAsync(a, email, perfil, ct),
                _ => Erro($"Ferramenta '{toolName}' não implementada."),
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Erro(ex.Message);
        }
    }

    private async Task<McpToolExecResultado> ExecutarCnpjAsync(JsonElement a, CancellationToken ct)
    {
        var cnpj = LerStr(a, "cnpj") ?? "";
        var res = await cnpjService.ConsultarAsync(cnpj, ct);
        return res is null
            ? Erro("CNPJ inválido ou não encontrado na Receita Federal.")
            : Ok(res);
    }

    private static McpToolExecResultado ExecutarBuscarIbge(JsonElement a)
    {
        var termo = LerStr(a, "termo") ?? "";
        var uf = LerStr(a, "uf");
        int limite = LerInt(a, "limite") ?? 10;
        var encontrados = BaseIbgeOffline.Pesquisar(termo, uf, limite)
            .Select(m =>
            {
                var aero = CatalogoAeroportosBrasil.MaisProximo(m.Lat, m.Lon);
                return new
                {
                    m.Ibge,
                    m.Nome,
                    m.Uf,
                    m.Lat,
                    m.Lon,
                    m.Cap,
                    aeroportoIata = aero.Aeroporto.Iata,
                    aeroportoNome = aero.Aeroporto.Nome,
                    kmAeroporto = aero.KmEstradaEstimado,
                };
            })
            .ToList();
        return Ok(encontrados);
    }

    private async Task<McpToolExecResultado> ExecutarSimularServicosAsync(JsonElement a, CancellationToken ct)
    {
        var req = new CalculoServicosRequest
        {
            SetorId = LerInt(a, "setorId") ?? 3,
            QtdInventario = LerInt(a, "qtdInventario") ?? 0,
            QtdContabil = LerInt(a, "qtdContabil") ?? 0,
            QtdAvaliacao = LerInt(a, "qtdAvaliacao") ?? 0,
            IncluirSaneamento = LerBool(a, "incluirSaneamento") ?? true,
            EmpresaFaturamento = LerEnum(a, "empresaFaturamento", EmpresaFaturamento.Patrimonio),
            MargemPreset = LerEnum(a, "margemPreset", PresetMargem.Padrao),
            Trimestre = LerInt(a, "trimestre") ?? 2,
            PrazoPagamento = LerEnum(a, "prazoPagamento", PrazoPagamentoComercial.Ate30),
            RegimeDespesasViagem = LerEnum(a, "regimeDespesasViagem", RegimeDespesasViagem.Reembolso),
        };
        var res = await servicosOrc.CalcularAsync(req, ct);
        return Ok(new
        {
            res.ResumoComercial,
            res.ResumoCampoParaViagem,
            res.ItensProposta,
            res.SemaforoPisos,
            res.RequerAprovacaoGlauco,
            res.Alertas,
        });
    }

    private async Task<McpToolExecResultado> ExecutarCalcularViagemAsync(JsonElement a, CancellationToken ct)
    {
        var unidades = new List<UnidadeViagemV2Input>();
        if (a.TryGetProperty("unidades", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                var u = JsonSerializer.Deserialize<UnidadeViagemV2Input>(item.GetRawText(), InputOpts);
                if (u is not null) unidades.Add(u);
            }
        }

        var req = new CalculoViagemV2Request
        {
            ProdutividadePadrao = LerInt(a, "produtividadePadrao") ?? 145,
            RegimeFiscal = LerEnum(a, "regimeFiscal", RegimeDespesasViagem.Reembolso),
            EmpresaFaturamento = LerEnum(a, "empresaFaturamento", EmpresaFaturamento.Patrimonio),
            AgruparPolos = LerBool(a, "agruparPolos") ?? true,
            Unidades = unidades,
        };

        var pv = await db.ParametrosViagemV2.AsNoTracking().FirstAsync(ct);
        var comercial = await db.ParametrosComerciaisServicos.AsNoTracking().FirstAsync(ct);
        var regionais = await db.ParametrosRegionais.AsNoTracking().ToListAsync(ct);

        var distMap = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var u in req.Unidades)
        {
            if (u.DistanciaKmOverride.HasValue || string.IsNullOrWhiteSpace(u.Cidade) || string.IsNullOrWhiteSpace(u.Uf))
                continue;
            var chave = DistanciaService.ChaveCidade(u.Cidade, u.Uf);
            if (distMap.ContainsKey(chave)) continue;
            var km = await distancias.RodoviariaKmAsync(pv.BaseCidade, pv.BaseUf, u.Cidade, u.Uf, ct);
            if (km.HasValue) distMap[chave] = km.Value;
        }

        var resp = CalculadoraViagemV2.Calcular(req, pv, comercial, regionais, distMap);
        return Ok(new { resp.Resumo, resp.Unidades });
    }

    private async Task<McpToolExecResultado> ExecutarListarOrcamentosAsync(JsonElement a, CancellationToken ct)
    {
        int limite = Math.Clamp(LerInt(a, "limite") ?? 20, 1, 50);
        var lista = await servicosOrc.ListarAsync(ct: ct);
        return Ok(lista.Take(limite).ToList());
    }

    private static McpToolExecResultado ExecutarInventarioAsync(JsonElement a)
    {
        var req = new InventarioEstoqueRequest
        {
            Skus = LerInt(a, "skus") ?? 1000,
            Dias = LerInt(a, "dias") ?? 2,
            Inventariantes = LerInt(a, "inventariantes") ?? 4,
            Premissas = new PremissasInventario
            {
                Margem = LerDecimal(a, "margem") ?? 0.25m,
            },
        };
        var res = CalculadoraInventario.Calcular(req);
        return Ok(res);
    }

    private async Task<McpToolExecResultado> ExecutarListarComprasAsync(JsonElement a, CancellationToken ct)
    {
        var busca = LerStr(a, "busca");
        var lista = await comprasService.ListarProjetosAsync(busca, null, ct);
        return Ok(lista);
    }

    private async Task<McpToolExecResultado> ExecutarDetalheComprasAsync(JsonElement a, CancellationToken ct)
    {
        if (!Guid.TryParse(LerStr(a, "projetoId"), out var id))
            return Erro("projetoId inválido (deve ser um UUID).");
        var det = await comprasService.ObterDetalheAsync(id, ct);
        return det is null ? Erro("Projeto não encontrado.") : Ok(det);
    }

    private async Task<McpToolExecResultado> ExecutarLancarDespesaAsync(
        JsonElement a,
        string email,
        string perfil,
        CancellationToken ct)
    {
        if (!Guid.TryParse(LerStr(a, "projetoId"), out var projetoId))
            return Erro("projetoId inválido (deve ser um UUID).");

        var req = new CriarLancamentoCompraRequest(
            LerEnum(a, "categoria", CategoriaCompra.Outros),
            DateTime.UtcNow,
            LerStr(a, "descricao") ?? "",
            LerStr(a, "fornecedor"),
            LerDecimal(a, "valor") ?? 0m,
            LerStr(a, "numeroNfOuRecibo"),
            "Lançado via conector MCP",
            LerStr(a, "justificativaEstouro"));

        var res = await comprasService.LancarDespesaAsync(projetoId, req, email, ct);
        if (res is null) return Erro("Projeto não encontrado.");

        await auditoria.RegistrarAsync(
            email,
            perfil,
            "LancarDespesaComprasViaMcp",
            "LancamentoCompra",
            new { projetoId, req.Categoria, req.Valor, viaMcp = true },
            ct);

        return Ok(res);
    }

    private static McpToolExecResultado Ok(object payload) =>
        new(false, JsonSerializer.Serialize(payload, JsonOpts));

    private static McpToolExecResultado Erro(string mensagem) =>
        new(true, JsonSerializer.Serialize(new { erro = mensagem }, JsonOpts));

    private static object Schema(Dictionary<string, object> properties, string[] required) => new
    {
        type = "object",
        properties,
        required,
    };

    private static Dictionary<string, object> Prop(string type, string description) => new()
    {
        ["type"] = type,
        ["description"] = description,
    };

    private static string? LerStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int? LerInt(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;

    private static decimal? LerDecimal(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d) ? d : null;

    private static bool? LerBool(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
            ? v.GetBoolean()
            : null;

    private static TEnum LerEnum<TEnum>(JsonElement el, string prop, TEnum fallback) where TEnum : struct, Enum
    {
        var s = LerStr(el, prop);
        return Enum.TryParse<TEnum>(s, ignoreCase: true, out var parsed) ? parsed : fallback;
    }
}
