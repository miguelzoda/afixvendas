using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Domain.Ia;
using CalculoDespesas.Domain.Inventario;
using CalculoDespesas.Domain.Servicos;
using CalculoDespesas.Infrastructure.Data;
using CalculoDespesas.Infrastructure.Localidade;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CalculoDespesas.Infrastructure.Ia;

public class GeminiIaService(
    AppDbContext db,
    GeminiConfigService config,
    IGeminiClient gemini,
    CnpjService cnpjService,
    ILogger<GeminiIaService> log)
{
    private const string PrefixoCacheViagem = "ia_viagem|";
    private const int DiasValidadeCache = 20;
    private const decimal RaioVizinhoKm = 40m;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
    };

    public async Task<decimal> CalcularGastoMesUsdAsync(CancellationToken ct)
    {
        var inicioMes = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var custos = await db.UsosIa.AsNoTracking()
            .Where(u => u.Data >= inicioMes)
            .Select(u => u.CustoUsd)
            .ToListAsync(ct);
        return Math.Round(custos.Sum(), 4, MidpointRounding.AwayFromZero);
    }

    public async Task<ResultadoTesteGeminiDto> TestarConexaoAsync(CancellationToken ct)
    {
        var apiKey = config.Valor;
        var modelo = config.Modelo;
        if (string.IsNullOrWhiteSpace(apiKey))
            return new ResultadoTesteGeminiDto(false, "Nenhuma chave Gemini cadastrada.", 0, 0m, modelo);

        var sw = Stopwatch.StartNew();
        var uso = new UsoIa
        {
            Tipo = "TesteGemini",
            Descricao = "Teste de conexão Gemini",
            Modelo = modelo,
        };

        try
        {
            var resp = await gemini.GerarConteudoAsync(
                apiKey,
                new GeminiPromptRequest(
                    modelo,
                    "Responda de forma mínima.",
                    "Responda apenas: OK",
                    UsarGoogleSearch: false,
                    ExigirJson: false,
                    MaxOutputTokens: 256,
                    Temperature: 0.0),
                ct);

            var modeloUsado = string.IsNullOrWhiteSpace(resp.ModeloEfetivo) ? modelo : resp.ModeloEfetivo;
            uso.Modelo = modeloUsado;
            uso.TokensEntrada = resp.TokensEntrada;
            uso.TokensSaida = resp.TokensSaida;
            uso.BuscasWeb = 0;
            uso.CustoUsd = CatalogoGemini.CalcularCustoUsd(modeloUsado, resp.TokensEntrada, resp.TokensSaida, 0);
            uso.Sucesso = true;

            if (!string.Equals(modeloUsado, modelo, StringComparison.OrdinalIgnoreCase) &&
                CatalogoGemini.Buscar(modeloUsado) is { } catInfo)
            {
                await config.SalvarConfigAsync(db, new ConfigurarGeminiRequest(null, catInfo.Id, null), CancellationToken.None);
            }

            var nome = CatalogoGemini.Buscar(modeloUsado)?.Nome ?? modeloUsado;
            return new ResultadoTesteGeminiDto(true, $"Conexão OK — {nome} ({modeloUsado}) respondeu.", sw.ElapsedMilliseconds, uso.CustoUsd, modeloUsado);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            uso.Sucesso = false;
            uso.Erro = ex.Message;
            return new ResultadoTesteGeminiDto(false, ex.Message, sw.ElapsedMilliseconds, 0m, modelo);
        }
        finally
        {
            db.UsosIa.Add(uso);
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    public async Task<CotarViagemIaResponse> CotarViagemOnlineAsync(CotarViagemIaRequest req, CancellationToken ct)
    {
        var erros = new List<string>();
        if (req.Cidades is null || req.Cidades.Count == 0)
            erros.Add("Informe ao menos uma cidade para cotação online.");
        if (erros.Count > 0) throw new ValidacaoIaException(erros);

        var distintas = (req.Cidades ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c.Cidade) && !string.IsNullOrWhiteSpace(c.Uf))
            .DistinctBy(c => ChaveCidade(c.Cidade, c.Uf))
            .ToList();

        if (distintas.Count == 0)
            throw new ValidacaoIaException(["Nenhuma cidade/UF válida foi informada."]);
        if (distintas.Count > 60)
            throw new ValidacaoIaException(["Limite de 60 cidades distintas por solicitação de cotação online."]);

        var limiteCache = DateTime.UtcNow.AddDays(-DiasValidadeCache);
        await db.PesquisasCache
            .Where(p => p.Chave.StartsWith(PrefixoCacheViagem) && p.CriadoEm < limiteCache)
            .ExecuteDeleteAsync(ct);

        var regionais = await db.ParametrosRegionais.AsNoTracking().ToListAsync(ct);
        var regMap = regionais.ToDictionary(r => r.Codigo, StringComparer.OrdinalIgnoreCase);

        var cacheLinhas = await db.PesquisasCache.AsNoTracking()
            .Where(p => p.Chave.StartsWith(PrefixoCacheViagem) && p.CriadoEm >= limiteCache)
            .OrderByDescending(p => p.CriadoEm)
            .ToListAsync(ct);

        var cacheEmMemoria = new List<CacheCotacaoItem>();
        foreach (var l in cacheLinhas)
        {
            try
            {
                var item = JsonSerializer.Deserialize<CacheCotacaoItem>(l.Json, JsonOpts);
                if (item is not null && item.Sucesso)
                    cacheEmMemoria.Add(item);
            }
            catch { }
        }

        decimal gastoMesAtual = await CalcularGastoMesUsdAsync(ct);
        decimal teto = config.TetoMensalUsd;
        decimal custoSessao = 0m;
        var resultados = new List<CotacaoCidadeIaResultado>();

        foreach (var c in distintas)
        {
            var uf = c.Uf.Trim().ToUpperInvariant();
            var mun = BaseIbgeOffline.Buscar(c.Cidade, uf);
            var nomeCidade = mun?.Nome ?? c.Cidade.Trim();
            var chave = ChaveCidade(nomeCidade, uf);

            if (!req.ForcarNova)
            {
                var exato = cacheEmMemoria.FirstOrDefault(x => string.Equals(x.Chave, chave, StringComparison.Ordinal));
                if (exato is not null)
                {
                    resultados.Add(new CotacaoCidadeIaResultado(
                        nomeCidade,
                        uf,
                        "Cache20d",
                        null,
                        exato.DataCotacao,
                        c.IncluirHotel ? exato.HospedagemDiariaDuplo : null,
                        c.IncluirAereo ? exato.PassagemAerea : null,
                        c.IncluirCarro ? exato.LocacaoCarroDiaria : null,
                        exato.Fontes,
                        exato.Alertas,
                        true));
                    continue;
                }

                if (mun is not null)
                {
                    var coordAtual = new Coordenada(mun.Lat, mun.Lon);
                    CacheCotacaoItem? melhorVizinho = null;
                    decimal menorKm = decimal.MaxValue;

                    foreach (var cand in cacheEmMemoria)
                    {
                        if (!cand.Lat.HasValue || !cand.Lon.HasValue) continue;
                        var km = Logistica.KmEstrada(coordAtual, new Coordenada(cand.Lat.Value, cand.Lon.Value));
                        if (km <= RaioVizinhoKm && km < menorKm)
                        {
                            menorKm = km;
                            melhorVizinho = cand;
                        }
                    }

                    if (melhorVizinho is not null)
                    {
                        resultados.Add(new CotacaoCidadeIaResultado(
                            nomeCidade,
                            uf,
                            "Vizinho40km",
                            $"{melhorVizinho.Cidade}/{melhorVizinho.Uf} ({Math.Round(menorKm, 0)} km)",
                            melhorVizinho.DataCotacao,
                            c.IncluirHotel ? melhorVizinho.HospedagemDiariaDuplo : null,
                            c.IncluirAereo ? melhorVizinho.PassagemAerea : null,
                            c.IncluirCarro ? melhorVizinho.LocacaoCarroDiaria : null,
                            melhorVizinho.Fontes,
                            melhorVizinho.Alertas,
                            true));
                        continue;
                    }
                }
            }

            var apiKey = config.Valor;
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new ValidacaoIaException(["Chave da API Gemini não configurada. Cadastre em IA no menu lateral."]);

            if (teto > 0m && gastoMesAtual >= teto)
                throw new ValidacaoIaException([$"Teto mensal de IA atingido (US$ {gastoMesAtual:N2} / US$ {teto:N2}). Ajuste o teto em IA ou aguarde o próximo mês."]);

            var classif = Localidades.Classificar(uf, nomeCidade);
            var codReg = ParametroRegional.MontarCodigo(uf, classif);
            if (!regMap.TryGetValue(codReg, out var reg))
                reg = regionais.FirstOrDefault(r => r.Uf.Equals(uf, StringComparison.OrdinalIgnoreCase))
                    ?? new ParametroRegional { Codigo = codReg, Uf = uf, HospedagemDiariaDuplo = 290m, PassagemAerea = 1800m, LocacaoCarroDiaria = 190m };

            var aeroInfo = mun is not null
                ? CatalogoAeroportosBrasil.MaisProximo(mun.Lat, mun.Lon)
                : null;
            var textoAero = aeroInfo is not null
                ? $"Aeroporto mais próximo: {aeroInfo.Aeroporto.Iata} ({aeroInfo.Aeroporto.Nome} - {aeroInfo.Aeroporto.Cidade}/{aeroInfo.Aeroporto.Uf}, {aeroInfo.KmEstradaEstimado} km)"
                : "Aeroporto comercial mais próximo da cidade";

            var modelo = config.Modelo;
            var uso = new UsoIa
            {
                Tipo = "CotacaoViagem",
                Descricao = $"Viagem {nomeCidade}/{uf}",
                Modelo = modelo,
            };

            try
            {
                var sys = "Você é um assistente de cotação de viagens corporativas no Brasil. Use a busca web para estimar valores reais atuais em BRL (Reais). Responda SOMENTE um objeto JSON válido, sem texto fora do JSON.";
                var prompt = $$"""
                    Pesquise preços médios atuais no Brasil (em Reais BRL, número decimal sem símbolo R$) para viagem corporativa da equipe saindo de {{req.OrigemCidade}}/{{req.OrigemUf}} até {{nomeCidade}}/{{uf}}.
                    {{textoAero}}.
                    Retorne EXATAMENTE este JSON:
                    {
                      "hospedagemDiariaDuplo": 0.00,
                      "passagemAerea": 0.00,
                      "locacaoCarroDiaria": 0.00,
                      "observacao": "breve nota com mês/ano"
                    }
                    Regras:
                    - hospedagemDiariaDuplo: diária média de hotel padrão corporativo (3 estrelas, quarto duplo com café da manhã) em {{nomeCidade}}/{{uf}}.
                    - passagemAerea: passagem aérea ida e volta em classe econômica (São Paulo -> aeroporto mais próximo), compra com ~15 dias de antecedência.
                    - locacaoCarroDiaria: diária média de carro econômico/hatch (retirada no aeroporto ou cidade).
                    - Se não encontrar um item com segurança, retorne null no campo.
                    """;

                var resp = await gemini.GerarConteudoAsync(
                    apiKey,
                    new GeminiPromptRequest(
                        modelo,
                        sys,
                        prompt,
                        UsarGoogleSearch: true,
                        ExigirJson: false,
                        MaxOutputTokens: 2048,
                        Temperature: 0.1),
                    ct);

                uso.TokensEntrada = resp.TokensEntrada;
                uso.TokensSaida = resp.TokensSaida;
                uso.BuscasWeb = resp.BuscasWeb;
                uso.CustoUsd = CatalogoGemini.CalcularCustoUsd(modelo, resp.TokensEntrada, resp.TokensSaida, resp.BuscasWeb);

                var bruto = ExtrairJsonObjeto<CotacaoIaBruta>(resp.Texto);
                if (bruto is null)
                {
                    uso.Sucesso = false;
                    uso.Erro = "Resposta da IA não retornou JSON interpretável.";
                    resultados.Add(new CotacaoCidadeIaResultado(
                        nomeCidade, uf, "TabelaFallback", null, DateTime.UtcNow,
                        null, null, null, resp.Fontes,
                        ["IA retornou formato inesperado; mantida a tabela regional."], false));
                }
                else
                {
                    var sanidade = SanidadePrecosViagem.Validar(
                        c.IncluirHotel ? bruto.HospedagemDiariaDuplo : null,
                        c.IncluirAereo ? bruto.PassagemAerea : null,
                        c.IncluirCarro ? bruto.LocacaoCarroDiaria : null,
                        reg);

                    bool algumValido = sanidade.HotelValido.HasValue || sanidade.AereoValido.HasValue || sanidade.CarroValido.HasValue;
                    uso.Sucesso = algumValido;
                    if (!algumValido)
                        uso.Erro = "Todos os valores retornados foram bloqueados pela trava de sanidade.";

                    var agora = DateTime.UtcNow;
                    if (algumValido)
                    {
                        var cacheObj = new CacheCotacaoItem(
                            chave,
                            nomeCidade,
                            uf,
                            mun?.Lat,
                            mun?.Lon,
                            agora,
                            sanidade.HotelValido,
                            sanidade.AereoValido,
                            sanidade.CarroValido,
                            resp.Fontes,
                            sanidade.Alertas,
                            true);
                        cacheEmMemoria.Insert(0, cacheObj);

                        var cacheJson = JsonSerializer.Serialize(cacheObj, JsonOpts);
                        var existente = await db.PesquisasCache.FirstOrDefaultAsync(p => p.Chave == chave, ct);
                        if (existente is null)
                            db.PesquisasCache.Add(new PesquisaCache { Chave = chave, Json = cacheJson, CriadoEm = agora });
                        else
                        {
                            existente.Json = cacheJson;
                            existente.CriadoEm = agora;
                        }
                    }

                    resultados.Add(new CotacaoCidadeIaResultado(
                        nomeCidade,
                        uf,
                        algumValido ? "Gemini" : "TabelaFallback",
                        null,
                        agora,
                        sanidade.HotelValido,
                        sanidade.AereoValido,
                        sanidade.CarroValido,
                        resp.Fontes,
                        sanidade.Alertas,
                        algumValido));
                }

                custoSessao += uso.CustoUsd;
                gastoMesAtual += uso.CustoUsd;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Falha ao cotar viagem online para {Cidade}/{Uf}", nomeCidade, uf);
                uso.Sucesso = false;
                uso.Erro = ex.Message;
                resultados.Add(new CotacaoCidadeIaResultado(
                    nomeCidade, uf, "TabelaFallback", null, DateTime.UtcNow,
                    null, null, null, [],
                    [$"Falha na cotação online: {ex.Message} Mantida a tabela regional."],
                    false));
            }
            finally
            {
                db.UsosIa.Add(uso);
                await db.SaveChangesAsync(ct);
            }
        }

        return new CotarViagemIaResponse(
            resultados,
            Math.Round(custoSessao, 6, MidpointRounding.AwayFromZero),
            Math.Round(gastoMesAtual, 4, MidpointRounding.AwayFromZero),
            teto);
    }

    public async Task<EscopoExtraidoIaResponse> ExtrairEscopoTextoAsync(ExtrairEscopoIaRequest req, CancellationToken ct)
    {
        var texto = req.TextoBruto?.Trim() ?? "";
        var erros = new List<string>();
        if (texto.Length < 10)
            erros.Add("Cole um texto ou planilha com pelo menos 10 caracteres.");
        if (texto.Length > 25_000)
            erros.Add("O texto excede o limite de 25.000 caracteres.");
        if (erros.Count > 0) throw new ValidacaoIaException(erros);

        var apiKey = config.Valor;
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ValidacaoIaException(["Chave da API Gemini não configurada. Cadastre em IA no menu lateral."]);

        decimal gastoMesAtual = await CalcularGastoMesUsdAsync(ct);
        decimal teto = config.TetoMensalUsd;
        if (teto > 0m && gastoMesAtual >= teto)
            throw new ValidacaoIaException([$"Teto mensal de IA atingido (US$ {gastoMesAtual:N2} / US$ {teto:N2})."]);

        var modelo = config.Modelo;
        var uso = new UsoIa
        {
            Tipo = "ExtracaoEscopo",
            Descricao = "Extração de escopo (texto/CSV)",
            Modelo = modelo,
        };

        EscopoIaBruto? bruto;
        try
        {
            var sys = "Você extrai dados estruturados de propostas comerciais de inventário patrimonial (Ativo Imobilizado) no Brasil. Extraia APENAS fatos explícitos no texto. Nunca invente CNPJ, quantidades ou cidades. Retorne JSON válido.";
            var prompt = $$"""
                Analise o texto/planilha abaixo enviado por cliente ou vendedor e extraia os dados do orçamento para este JSON:
                {
                  "tituloSugerido": string | null,
                  "cnpj": string | null,
                  "razaoSocial": string | null,
                  "qtdInventario": number | null,
                  "qtdContabil": number | null,
                  "incluirSaneamento": boolean | null,
                  "qtdAvaliacao": number | null,
                  "trocaPlacasAntigas": boolean | null,
                  "baseContabilDesorganizada": boolean | null,
                  "ambienteRestritoIndustrial": boolean | null,
                  "resumoIa": string | null,
                  "unidades": [
                    { "nome": string, "cidade": string, "uf": string, "qtdeItens": number }
                  ]
                }
                Regras:
                - UF deve ter 2 letras maiúsculas (ex: "SP", "SC", "MG").
                - Se uma unidade tiver itens/bens informados, preencha qtdeItens (inteiro > 0). Se não houver, use 0.
                - Se não houver menção explícita a um campo booleano ou numérico, retorne null.

                TEXTO DO CLIENTE:
                {{texto}}
                """;

            var resp = await gemini.GerarConteudoAsync(
                apiKey,
                new GeminiPromptRequest(
                    modelo,
                    sys,
                    prompt,
                    UsarGoogleSearch: false,
                    ExigirJson: true,
                    MaxOutputTokens: 4096,
                    Temperature: 0.05),
                ct);

            uso.TokensEntrada = resp.TokensEntrada;
            uso.TokensSaida = resp.TokensSaida;
            uso.BuscasWeb = 0;
            uso.CustoUsd = CatalogoGemini.CalcularCustoUsd(modelo, resp.TokensEntrada, resp.TokensSaida, 0);
            bruto = ExtrairJsonObjeto<EscopoIaBruto>(resp.Texto);
            uso.Sucesso = bruto is not null;
            if (bruto is null)
                uso.Erro = "IA não retornou JSON válido para o escopo.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            uso.Sucesso = false;
            uso.Erro = ex.Message;
            db.UsosIa.Add(uso);
            await db.SaveChangesAsync(CancellationToken.None);
            throw new ValidacaoIaException([$"Falha ao extrair escopo com IA: {ex.Message}"]);
        }

        db.UsosIa.Add(uso);
        await db.SaveChangesAsync(ct);

        if (bruto is null)
            throw new ValidacaoIaException(["Não foi possível interpretar o texto retornado pela IA. Tente colar um texto mais claro."]);

        var alertas = new List<string>();
        var unidadesOut = new List<UnidadeExtraidaIaDto>();

        foreach (var u in bruto.Unidades ?? [])
        {
            var cidOrig = u.Cidade?.Trim() ?? "";
            var ufOrig = (u.Uf?.Trim() ?? "").ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(cidOrig) && string.IsNullOrWhiteSpace(ufOrig)) continue;

            var mun = BaseIbgeOffline.Buscar(cidOrig, ufOrig);
            if (mun is null && !string.IsNullOrWhiteSpace(cidOrig) && ufOrig.Length == 2)
            {
                var candidatos = BaseIbgeOffline.Pesquisar(cidOrig, ufOrig, 5);
                var normOrig = Localidades.Normalizar(cidOrig);
                mun = candidatos.FirstOrDefault(m => string.Equals(Localidades.Normalizar(m.Nome), normOrig, StringComparison.Ordinal))
                    ?? (candidatos.Count == 1 ? candidatos[0] : null);
            }

            if (mun is not null)
            {
                var aero = CatalogoAeroportosBrasil.MaisProximo(mun.Lat, mun.Lon);
                unidadesOut.Add(new UnidadeExtraidaIaDto(
                    string.IsNullOrWhiteSpace(u.Nome) ? $"{mun.Nome}/{mun.Uf}" : u.Nome.Trim(),
                    cidOrig,
                    ufOrig,
                    mun.Nome,
                    mun.Uf,
                    mun.Ibge,
                    true,
                    aero.Aeroporto.Iata,
                    aero.KmEstradaEstimado,
                    Math.Max(0, u.QtdeItens)));
            }
            else
            {
                alertas.Add($"Cidade \"{cidOrig}/{ufOrig}\" não localizada exatamente na base IBGE. Revise antes de calcular viagem.");
                unidadesOut.Add(new UnidadeExtraidaIaDto(
                    string.IsNullOrWhiteSpace(u.Nome) ? cidOrig : u.Nome.Trim(),
                    cidOrig,
                    ufOrig,
                    null,
                    null,
                    null,
                    false,
                    null,
                    null,
                    Math.Max(0, u.QtdeItens)));
            }
        }

        string? cnpjLimpo = null;
        string? razao = bruto.RazaoSocial?.Trim();
        string? cnaeCodigo = null;
        string? cnaeDesc = null;
        int? setorId = null;
        string? setorNome = null;

        var digitosCnpj = new string((bruto.Cnpj ?? "").Where(char.IsDigit).ToArray());
        if (digitosCnpj.Length == 14 && CalculadoraInventario.CnpjValido(digitosCnpj))
        {
            cnpjLimpo = $"{digitosCnpj[..2]}.{digitosCnpj[2..5]}.{digitosCnpj[5..8]}/{digitosCnpj[8..12]}-{digitosCnpj[12..]}";
            try
            {
                var emp = await cnpjService.ConsultarAsync(digitosCnpj, ct);
                if (emp is not null)
                {
                    if (string.IsNullOrWhiteSpace(razao)) razao = emp.RazaoSocial;
                    cnaeCodigo = emp.CnaeCodigo;
                    cnaeDesc = emp.CnaeDescricao;
                    setorId = emp.SetorId;
                    setorNome = emp.SetorNome;
                }
            }
            catch
            {
                alertas.Add("CNPJ identificado, mas a consulta online na Receita Federal não respondeu agora.");
            }
        }
        else if (!string.IsNullOrWhiteSpace(bruto.Cnpj))
        {
            alertas.Add($"CNPJ \"{bruto.Cnpj}\" encontrado no texto parece inválido; revise manualmente.");
        }

        int? qtdInv = bruto.QtdInventario;
        int somaUnidades = unidadesOut.Sum(u => u.QtdeItens);
        if ((!qtdInv.HasValue || qtdInv.Value <= 0) && somaUnidades > 0)
        {
            qtdInv = somaUnidades;
            alertas.Add($"Quantidade do Inventário Físico sugerida pela soma das unidades ({somaUnidades:N0} itens).");
        }

        return new EscopoExtraidoIaResponse(
            bruto.TituloSugerido?.Trim(),
            cnpjLimpo,
            razao,
            cnaeCodigo,
            cnaeDesc,
            setorId,
            setorNome,
            qtdInv,
            bruto.QtdContabil,
            bruto.IncluirSaneamento,
            bruto.QtdAvaliacao,
            bruto.TrocaPlacasAntigas,
            bruto.BaseContabilDesorganizada,
            bruto.AmbienteRestritoIndustrial,
            unidadesOut,
            alertas,
            bruto.ResumoIa?.Trim(),
            uso.CustoUsd);
    }

    private static string ChaveCidade(string cidade, string uf) =>
        $"{PrefixoCacheViagem}{Localidades.Normalizar(cidade)}|{uf.Trim().ToUpperInvariant()}";

    private static T? ExtrairJsonObjeto<T>(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return default;
        var limpo = Regex.Replace(texto.Trim(), @"^```(?:json)?\s*|\s*```$", "", RegexOptions.IgnoreCase | RegexOptions.Singleline).Trim();
        var ini = limpo.IndexOf('{');
        var fim = limpo.LastIndexOf('}');
        if (ini < 0 || fim <= ini) return default;
        var trecho = limpo[ini..(fim + 1)];
        try
        {
            return JsonSerializer.Deserialize<T>(trecho, JsonOpts);
        }
        catch
        {
            return default;
        }
    }

    private sealed record CotacaoIaBruta(
        decimal? HospedagemDiariaDuplo,
        decimal? PassagemAerea,
        decimal? LocacaoCarroDiaria,
        string? Observacao);

    private sealed record EscopoIaBruto(
        string? TituloSugerido,
        string? Cnpj,
        string? RazaoSocial,
        int? QtdInventario,
        int? QtdContabil,
        bool? IncluirSaneamento,
        int? QtdAvaliacao,
        bool? TrocaPlacasAntigas,
        bool? BaseContabilDesorganizada,
        bool? AmbienteRestritoIndustrial,
        string? ResumoIa,
        List<UnidadeIaBruta>? Unidades);

    private sealed record UnidadeIaBruta(string? Nome, string? Cidade, string? Uf, int QtdeItens);

    private sealed record CacheCotacaoItem(
        string Chave,
        string Cidade,
        string Uf,
        double? Lat,
        double? Lon,
        DateTime DataCotacao,
        decimal? HospedagemDiariaDuplo,
        decimal? PassagemAerea,
        decimal? LocacaoCarroDiaria,
        List<FonteWebIaDto> Fontes,
        List<string> Alertas,
        bool Sucesso);
}
