using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using CalculoDespesas.Domain;

namespace CalculoDespesas.Infrastructure.Importacao;

public record LinhaRejeitada(int Linha, string Motivo, string Conteudo);
public record CorrecaoAplicada(int Linha, string Campo, string De, string Para);

/// <summary>Uma coluna da planilha do usuário, com exemplos, para o De-para.</summary>
public record ColunaOrigem(int Indice, string Nome, List<string> Exemplos);

/// <summary>Campo do sistema que pode receber uma coluna.</summary>
public record CampoDestino(string Id, string Nome, bool Obrigatorio, string Dica);

public record AnaliseImportacao
{
    public List<string[]> Linhas { get; init; } = [];
    public bool CabecalhoDetectado { get; init; }
    public List<ColunaOrigem> Colunas { get; init; } = [];
    public List<CampoDestino> Campos { get; init; } = [];
    /// <summary>campo → índice da coluna (sugestão automática).</summary>
    public Dictionary<string, int> MapaSugerido { get; init; } = [];
}

public record OpcoesImportacao
{
    public bool TemCabecalho { get; init; } = true;
    /// <summary>campo → índice da coluna (De-para). Vazio = sugestão automática.</summary>
    public Dictionary<string, int>? Mapa { get; init; }
    /// <summary>Técnicos quando a coluna vier vazia (null = linha rejeitada).</summary>
    public int? TecnicosPadrao { get; init; } = 1;
    /// <summary>Classificação usada quando não há cidade nem classificação na linha.</summary>
    public TipoLocalidade SemCidade { get; init; } = TipoLocalidade.Capital;
    public bool BuscarCep { get; init; } = true;
}

public record ResultadoImportacaoUnidades
{
    public List<UnidadeEntrada> Unidades { get; init; } = [];
    public List<int> LinhasOrigem { get; init; } = [];
    public List<LinhaRejeitada> Rejeitadas { get; init; } = [];
    public List<CorrecaoAplicada> Correcoes { get; init; } = [];
    public Dictionary<string, string> ColunasDetectadas { get; init; } = [];
    public bool CabecalhoDetectado { get; init; }
    public int LinhasLidas { get; init; }
    public int IgnoradasSemQuantidade { get; init; }
    public int CepsEncontrados { get; init; }
    public int CepsNaoEncontrados { get; init; }
}

/// <summary>
/// Lê unidades coladas do Excel (TSV), CSV ou .xlsx. Sugere o De-para pelo nome das colunas (em qualquer ordem),
/// aceita UF por sigla, nome do estado ou combinações ("SP - São Paulo", "São Paulo/SP"), corrige a grafia da
/// cidade pela lista do IBGE e separa as linhas com problema — uma linha ruim não impede as outras.
/// </summary>
public static class ImportadorUnidades
{
    public static readonly IReadOnlyList<CampoDestino> Campos =
    [
        new("descricao", "Descrição da unidade", false, "Vazio = nome da cidade"),
        new("uf", "UF", true, "SP, São Paulo, SP - São Paulo…"),
        new("cidade", "Cidade", false, "Opcional — vazio = capital da UF"),
        new("cep", "CEP", false, "Vazio = CEP do município"),
        new("itens", "Qtde de itens / ativos", true, "Linha sem quantidade é ignorada"),
        new("tecnicos", "Qtde de técnicos", false, "Vazio = técnicos padrão"),
        new("locais", "Qtde de locais (agências/lojas)", false, "Deslocamento entre eles; vazio = 1"),
        new("produtividade", "Produtividade (itens/dia)", false, "Vazio = padrão do sistema"),
        new("transporte", "Meio de transporte", false, "Vazio = automático"),
        new("classificacao", "Classificação (Capital/Interior)", false, "Vazio = pela cidade"),
    ];

    private static readonly Dictionary<string, string[]> Apelidos = new()
    {
        ["descricao"] = ["descricao", "descricao da unidade", "descricao unidade", "unidade", "nome", "nome da unidade", "local", "filial", "loja", "agencia", "site", "estabelecimento", "cliente", "endereco"],
        ["uf"] = ["uf", "estado", "sigla", "uf/estado", "estado/uf", "sigla uf", "uf estado", "estado uf", "sigla do estado", "unidade federativa", "est"],
        ["cidade"] = ["cidade", "municipio", "localidade", "cidade/uf", "cidade uf", "municipio/uf"],
        ["cep"] = ["cep", "codigo postal"],
        ["itens"] = ["itens", "qtde itens", "qtd itens", "quantidade de itens", "quantidade", "qtde", "qtd", "itens local", "qtde de itens local", "ativos", "qtde ativos", "qtd ativos", "quantidade de ativos", "bens", "volume", "patrimonio", "skus"],
        ["locais"] = ["locais", "qtde locais", "qtd locais", "quantidade de locais", "agencias", "qtde agencias", "qtd agencias", "quantidade de agencias",
                      "n agencias", "lojas", "qtde lojas", "quantidade de lojas", "pontos", "qtde pontos", "unidades na cidade", "filiais"],
        ["tecnicos"] = ["tecnicos", "qtde tecnicos", "qtd tecnicos", "quantidade de tecnicos", "tecnico", "equipe", "inventariantes", "pessoas"],
        ["produtividade"] = ["produtividade", "prod", "itens/dia", "produtividade (itens/dia)"],
        ["transporte"] = ["transporte", "meio de transporte", "meio"],
        ["classificacao"] = ["classificacao", "cod classificacao despesas", "codigo classificacao", "capital/interior", "tipo de local", "regiao"],
    };

    private static readonly string[] OrdemPadrao = ["descricao", "uf", "cidade", "cep", "itens", "tecnicos", "produtividade", "transporte"];

    // ---------------- leitura ----------------

    public static List<string[]> LerTexto(string texto)
    {
        var linhas = texto.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Where(l => l.Trim().Length > 0).ToList();
        char sep = linhas.Any(l => l.Contains('\t')) ? '\t'
            : linhas.Any(l => l.Contains(';')) && linhas.Count(l => l.Contains(';')) >= linhas.Count(l => l.Contains(',')) ? ';' : ',';
        return linhas.Select(l => DividirLinha(l, sep)).ToList();
    }

    public static List<string[]> LerXlsx(Stream arquivo)
    {
        using var wb = new XLWorkbook(arquivo);
        var abas = wb.Worksheets.Where(w => w.RangeUsed() is not null).ToList();
        if (abas.Count == 0) return [];
        var aba = abas.FirstOrDefault(w => SugerirMapa(LinhaXlsx(w, w.FirstRowUsed()!.RowNumber())).Count >= 2) ?? abas[0];
        var rng = aba.RangeUsed()!;
        var lista = new List<string[]>();
        for (int r = rng.FirstRow().RowNumber(); r <= rng.LastRow().RowNumber(); r++)
        {
            var l = LinhaXlsx(aba, r);
            if (l.Any(c => c.Length > 0)) lista.Add(l);
        }
        return lista;
    }

    private static string[] LinhaXlsx(IXLWorksheet ws, int r)
    {
        var ult = ws.LastColumnUsed()?.ColumnNumber() ?? 1;
        return Enumerable.Range(1, ult).Select(c =>
        {
            var cel = ws.Cell(r, c);
            if (cel.IsEmpty()) return "";
            try
            {
                if (cel.DataType == XLDataType.Number) return cel.GetDouble().ToString(CultureInfo.InvariantCulture);
                return cel.GetFormattedString().Trim();
            }
            catch { return cel.CachedValue.ToString()?.Trim() ?? ""; }
        }).ToArray();
    }

    private static string[] DividirLinha(string linha, char sep)
    {
        if (sep == '\t') return linha.Split('\t').Select(c => c.Trim().Trim('"').Trim()).ToArray();
        var cel = new List<string>(); var sb = new StringBuilder(); bool aspas = false;
        foreach (var ch in linha)
        {
            if (ch == '"') { aspas = !aspas; continue; }
            if (ch == sep && !aspas) { cel.Add(sb.ToString().Trim()); sb.Clear(); continue; }
            sb.Append(ch);
        }
        cel.Add(sb.ToString().Trim());
        return cel.ToArray();
    }

    // ---------------- De-para ----------------

    public static AnaliseImportacao Analisar(List<string[]> linhas)
    {
        if (linhas.Count == 0) return new AnaliseImportacao { Campos = [.. Campos] };
        var mapa = SugerirMapa(linhas[0]);
        bool cab = mapa.Count >= 2;
        int nCols = linhas.Max(l => l.Length);
        if (!cab) mapa = SugerirPorConteudo(linhas, nCols);
        var dados = linhas.Skip(cab ? 1 : 0).ToList();
        var colunas = Enumerable.Range(0, nCols).Select(i => new ColunaOrigem(i,
            cab && i < linhas[0].Length && linhas[0][i].Length > 0 ? linhas[0][i] : $"Coluna {Letra(i)}",
            dados.Select(l => i < l.Length ? l[i] : "").Where(v => v.Length > 0).Distinct().Take(3).ToList())).ToList();
        return new AnaliseImportacao { Linhas = linhas, CabecalhoDetectado = cab, Colunas = colunas, Campos = [.. Campos], MapaSugerido = mapa };
    }

    public static Dictionary<string, int> SugerirMapa(string[] cabecalho)
    {
        var mapa = new Dictionary<string, int>();
        var norm = cabecalho.Select(NormalizarCabecalho).ToArray();
        // 1º: nomes exatos; 2º: nomes parciais
        for (int i = 0; i < norm.Length; i++)
            foreach (var (campo, nomes) in Apelidos)
                if (norm[i].Length > 0 && !mapa.ContainsKey(campo) && !mapa.ContainsValue(i) && nomes.Contains(norm[i])) mapa[campo] = i;
        for (int i = 0; i < norm.Length; i++)
        {
            var n = norm[i];
            if (n.Length == 0 || mapa.ContainsValue(i)) continue;
            var palavras = n.Split(' ', '/', '-', '(', ')').Where(p => p.Length > 0).ToArray();
            string? campo =
                n.Contains("tecnic") || n.Contains("inventariante") ? "tecnicos" :
                (n.StartsWith("qt") || n.StartsWith("quant") || n.StartsWith("n ")) && (n.Contains("agenc") || n.Contains("loja") || n.Contains("loca") || n.Contains("ponto")) ? "locais" :
                n.Contains("produtiv") ? "produtividade" :
                n.Contains("cep") ? "cep" :
                palavras.Contains("uf") || n.Contains("estado") || n.Contains("sigla") ? "uf" :
                n.Contains("municip") || n.Contains("cidade") ? "cidade" :
                n.Contains("iten") || n.Contains("ativo") || n.StartsWith("qtd") || n.StartsWith("quant") ? "itens" :
                n.Contains("descri") || n.Contains("unidade") || n.Contains("nome") ? "descricao" :
                n.Contains("classific") ? "classificacao" :
                n.Contains("transporte") ? "transporte" : null;
            if (campo is not null && !mapa.ContainsKey(campo)) mapa[campo] = i;
        }
        return mapa;
    }

    /// <summary>Sem cabeçalho: reconhece a coluna de UF e as numéricas pelo conteúdo; o resto segue a ordem padrão.</summary>
    private static Dictionary<string, int> SugerirPorConteudo(List<string[]> linhas, int nCols)
    {
        var amostra = linhas.Take(50).ToList();
        double Taxa(int c, Func<string, bool> f) => amostra.Count(l => c < l.Length && l[c].Length > 0 && f(l[c])) / (double)Math.Max(1, amostra.Count(l => c < l.Length && l[c].Length > 0));
        var mapa = new Dictionary<string, int>();
        int? colUf = Enumerable.Range(0, nCols).Where(c => Taxa(c, v => v.Trim().Length <= 3 && ResolverUf(v) is not null) > 0.8).Cast<int?>().FirstOrDefault();
        if (colUf is null)
            return OrdemPadrao.Select((campo, i) => (campo, i)).Where(x => x.i < nCols).ToDictionary(x => x.campo, x => x.i);
        mapa["uf"] = colUf.Value;
        int? colCep = Enumerable.Range(0, nCols).Where(c => c != colUf && Taxa(c, v => Regex.IsMatch(v.Trim(), @"^\d{5}-?\d{3}$")) > 0.8).Cast<int?>().FirstOrDefault();
        if (colCep is not null) mapa["cep"] = colCep.Value;
        var numericas = Enumerable.Range(0, nCols).Where(c => c != colUf && c != colCep && Taxa(c, v => Inteiro(v) is not null && !v.Contains('-')) > 0.8).ToList();
        if (numericas.Count > 0) mapa["itens"] = numericas[0];
        if (numericas.Count > 1) mapa["tecnicos"] = numericas[1];
        if (numericas.Count > 2) mapa["produtividade"] = numericas[2];
        var texto = Enumerable.Range(0, nCols).Where(c => !mapa.ContainsValue(c)).ToList();
        if (texto.Count > 0) mapa["descricao"] = texto[0];
        if (texto.Count > 1) mapa["cidade"] = texto[1];
        if (texto.Count > 2) mapa["transporte"] = texto[^1];
        return mapa;
    }

    // ---------------- interpretação ----------------

    /// <param name="municipios">Municípios oficiais de uma UF (IBGE); null = não corrige a cidade.</param>
    /// <param name="ceps">Busca do CEP de referência dos municípios; null = não busca.</param>
    public static async Task<ResultadoImportacaoUnidades> InterpretarAsync(List<string[]> linhas, OpcoesImportacao opcoes,
        Func<string, Task<List<string>>>? municipios, int produtividadePadrao,
        Func<List<(string uf, string cidade)>, Task<Dictionary<(string uf, string cidade), string?>>>? ceps = null)
    {
        var res = new ResultadoImportacaoUnidades();
        if (linhas.Count == 0) return res;
        bool cab = opcoes.TemCabecalho;
        var mapa = opcoes.Mapa is { Count: > 0 } m ? m : Analisar(linhas).MapaSugerido;
        int inicio = cab ? 1 : 0;
        int lidas = 0, semQtd = 0;

        var cacheMun = new Dictionary<string, Dictionary<string, string>?>();
        async Task<Dictionary<string, string>?> Mun(string uf)
        {
            if (municipios is null) return null;
            if (cacheMun.TryGetValue(uf, out var x)) return x;
            try { x = (await municipios(uf)).GroupBy(Localidades.Normalizar).ToDictionary(g => g.Key, g => g.First()); }
            catch { x = null; }
            if (x is { Count: 0 }) x = null;
            return cacheMun[uf] = x;
        }

        var semCep = new List<int>();
        for (int i = inicio; i < linhas.Count; i++)
        {
            var l = linhas[i];
            int nLinha = i + 1;
            if (l.All(string.IsNullOrWhiteSpace)) continue;
            lidas++;
            string Val(string campo) => mapa.TryGetValue(campo, out var idx) && idx >= 0 && idx < l.Length ? Limpar(l[idx]) : "";
            var conteudo = string.Join(" | ", l.Where(c => c.Length > 0));

            if (SugerirMapa(l).Count >= 3) { res.Rejeitadas.Add(new(nLinha, "Linha de cabeçalho repetida — ignorada", conteudo)); continue; }
            if (Regex.IsMatch(Localidades.Normalizar(Val("descricao")), @"^(total|subtotal|soma)\b")) { res.Rejeitadas.Add(new(nLinha, "Linha de total — ignorada", conteudo)); continue; }

            // quantidade vazia/zero: não carrega (sem erro)
            var txtItens = Val("itens");
            int? itens = Inteiro(txtItens);
            if (txtItens.Length == 0 || itens is 0) { semQtd++; continue; }

            var problemas = new List<string>();
            string descricao = Val("descricao"), cidade = Val("cidade"), ufTxt = Val("uf"), classTxt = Val("classificacao");

            // UF: coluna própria; ou embutida na cidade ("Macapá/AP"); ou na classificação ("AP - Capital")
            var uf = ResolverUf(ufTxt);
            if (Regex.Match(cidade, @"^(.*?)\s*[/\-–(]\s*([A-Za-z]{2})\)?$") is { Success: true } mc && Localidades.Buscar(mc.Groups[2].Value) is { } ufCid)
            {
                uf ??= ufCid.Uf;
                if (ufCid.Uf == uf) cidade = mc.Groups[1].Value.Trim();
            }
            uf ??= ResolverUf(classTxt);
            // "SP - São Paulo" na coluna UF sem coluna cidade: usa o nome como cidade quando não for o nome do estado
            if (uf is not null && cidade.Length == 0 && Regex.Match(ufTxt, @"^[A-Za-z]{2}\s*[-–/]\s*(.+)$") is { Success: true } mu)
            {
                var resto = mu.Groups[1].Value.Trim();
                if (Localidades.Normalizar(resto) != Localidades.Normalizar(Localidades.Buscar(uf)!.Estado) && (await Mun(uf))?.ContainsKey(Localidades.Normalizar(resto)) == true)
                    cidade = resto;
            }
            if (uf is null && cidade.Length > 0)
                uf = Localidades.Ufs.FirstOrDefault(u => Localidades.Normalizar(u.Capital) == Localidades.Normalizar(cidade))?.Uf;
            if (uf is null) { res.Rejeitadas.Add(new(nLinha, ufTxt.Length == 0 ? "UF não informada" : $"UF \"{ufTxt}\" não reconhecida", conteudo)); continue; }

            if (cidade.Length > 0 && await Mun(uf) is { } oficiais)
            {
                if (oficiais.TryGetValue(Localidades.Normalizar(cidade), out var oficial))
                {
                    if (oficial != cidade) res.Correcoes.Add(new(nLinha, "Cidade", cidade, oficial));
                    cidade = oficial;
                }
                else problemas.Add($"cidade \"{cidade}\" não existe em {uf} (lista do IBGE) — corrija ou apague a cidade");
            }

            var classificacao = ResolverClassificacao(classTxt);
            if (cidade.Length == 0)
            {
                classificacao ??= opcoes.SemCidade;
                if (classificacao == TipoLocalidade.Capital) cidade = Localidades.Buscar(uf)!.Capital;
                res.Correcoes.Add(new(nLinha, "Cidade", "(vazia)", classificacao == TipoLocalidade.Capital ? $"{cidade} (capital, referência)" : $"Interior de {uf} (sem cidade)"));
            }
            if (descricao.Length == 0) descricao = cidade.Length > 0 ? cidade : $"Unidade {nLinha}";

            int? tec = Inteiro(Val("tecnicos"));
            if (itens is null or < 0) problemas.Add($"quantidade de itens \"{txtItens}\" inválida");
            if (tec is null or <= 0)
            {
                if (Val("tecnicos").Length == 0 && opcoes.TecnicosPadrao is > 0 and var tp)
                {
                    tec = tp;
                    res.Correcoes.Add(new(nLinha, "Técnicos", "(vazio)", $"{tp} (padrão)"));
                }
                else problemas.Add(Val("tecnicos").Length > 0 ? $"quantidade de técnicos \"{Val("tecnicos")}\" inválida" : "quantidade de técnicos não informada");
            }
            int? locaisLinha = Inteiro(Val("locais"));
            int? prod = Inteiro(Val("produtividade"));
            if (prod is <= 0) prod = null;

            if (problemas.Count > 0) { res.Rejeitadas.Add(new(nLinha, string.Join("; ", problemas), conteudo)); continue; }

            var cep = new string(Val("cep").Where(char.IsDigit).ToArray());
            if (cep.Length == 7) cep = "0" + cep; // Excel tira o zero à esquerda
            res.Unidades.Add(new UnidadeEntrada
            {
                Descricao = descricao,
                Uf = uf,
                Cidade = cidade,
                Cep = cep.Length == 8 ? $"{cep[..5]}-{cep[5..]}" : null,
                QtdeItens = itens!.Value,
                QtdeTecnicos = tec!.Value,
                Produtividade = prod ?? produtividadePadrao,
                QtdeLocais = locaisLinha is > 1 ? locaisLinha : null,
                Classificacao = classificacao,
                Transporte = ResolverTransporte(Val("transporte")),
            });
            res.LinhasOrigem.Add(nLinha);
            if (cep.Length != 8 && cidade.Length > 0) semCep.Add(res.Unidades.Count - 1);
        }

        int achados = 0, faltando = 0;
        if (opcoes.BuscarCep && ceps is not null && semCep.Count > 0)
        {
            var achadosMap = await ceps(semCep.Select(k => (res.Unidades[k].Uf, res.Unidades[k].Cidade)).Distinct().ToList());
            foreach (var k in semCep)
            {
                var u = res.Unidades[k];
                if (achadosMap.TryGetValue((u.Uf, u.Cidade), out var c) && c is not null) { res.Unidades[k] = u with { Cep = c }; achados++; }
                else faltando++;
            }
        }

        var cabecalho = linhas[0];
        return res with
        {
            CabecalhoDetectado = cab,
            LinhasLidas = lidas,
            IgnoradasSemQuantidade = semQtd,
            CepsEncontrados = achados,
            CepsNaoEncontrados = faltando,
            ColunasDetectadas = mapa.Where(kv => kv.Value >= 0).OrderBy(kv => kv.Value).ToDictionary(
                kv => Campos.FirstOrDefault(c => c.Id == kv.Key)?.Nome ?? kv.Key,
                kv => cab && kv.Value < cabecalho.Length && cabecalho[kv.Value].Length > 0 ? cabecalho[kv.Value] : $"coluna {Letra(kv.Value)}"),
        };
    }

    // ---------------- regras de valores ----------------

    /// <summary>
    /// UF em qualquer formato: "SP", "sp", "SP- São Paulo", "SP - São Paulo", "São Paulo", "São Paulo/SP", "(SP)",
    /// "Estado de São Paulo", "35" (código IBGE).
    /// </summary>
    public static string? ResolverUf(string? txt)
    {
        if (string.IsNullOrWhiteSpace(txt)) return null;
        var t = Limpar(txt);
        if (t.Length == 2 && Localidades.Buscar(t) is { } s) return s.Uf;
        if (CodigosIbge.TryGetValue(t, out var porCodigo)) return porCodigo;

        // sigla isolada no começo ou no fim ("SP- São Paulo", "São Paulo - SP", "(SP)")
        var tokens = Regex.Split(Localidades.Normalizar(t).ToUpperInvariant(), @"[^A-Z]+").Where(x => x.Length > 0).ToArray();
        foreach (var tk in new[] { tokens.FirstOrDefault(), tokens.LastOrDefault() })
            if (tk is { Length: 2 } && Localidades.Buscar(tk) is { } p) return p.Uf;

        // nome do estado (o mais longo contido, para "Mato Grosso do Sul" e "Paraná" x "Pará")
        var n = Localidades.Normalizar(t);
        n = Regex.Replace(n, @"^(estado (de|do|da) )", "");
        var exato = Localidades.Ufs.FirstOrDefault(u => Localidades.Normalizar(u.Estado) == n);
        if (exato is not null) return exato.Uf;
        var contido = Localidades.Ufs
            .Where(u => Regex.IsMatch(n, $@"(^|[^a-z]){Regex.Escape(Localidades.Normalizar(u.Estado))}($|[^a-z])"))
            .OrderByDescending(u => u.Estado.Length).FirstOrDefault();
        if (contido is not null) return contido.Uf;
        // sigla em qualquer posição (ex.: "Filial SP Centro")
        return tokens.Where(x => x.Length == 2).Select(Localidades.Buscar).FirstOrDefault(x => x is not null)?.Uf;
    }

    private static readonly Dictionary<string, string> CodigosIbge = new()
    {
        ["11"] = "RO", ["12"] = "AC", ["13"] = "AM", ["14"] = "RR", ["15"] = "PA", ["16"] = "AP", ["17"] = "TO", ["21"] = "MA",
        ["22"] = "PI", ["23"] = "CE", ["24"] = "RN", ["25"] = "PB", ["26"] = "PE", ["27"] = "AL", ["28"] = "SE", ["29"] = "BA",
        ["31"] = "MG", ["32"] = "ES", ["33"] = "RJ", ["35"] = "SP", ["41"] = "PR", ["42"] = "SC", ["43"] = "RS", ["50"] = "MS",
        ["51"] = "MT", ["52"] = "GO", ["53"] = "DF",
    };

    private static TipoLocalidade? ResolverClassificacao(string txt)
    {
        var n = Localidades.Normalizar(txt);
        if (n.Contains("capital")) return TipoLocalidade.Capital;
        if (n.Contains("interior")) return TipoLocalidade.Interior;
        return null;
    }

    private static MeioTransporte ResolverTransporte(string txt)
    {
        var n = Localidades.Normalizar(txt);
        if (n.Length == 0 || n.StartsWith("auto") || n.Contains("planilha")) return MeioTransporte.Planilha;
        bool aviao = n.Contains("aviao") || n.Contains("aereo") || n.Contains("voo");
        bool carro = n.Contains("carro") || n.Contains("locacao");
        if (aviao && carro) return MeioTransporte.AviaoCarro;
        if (aviao) return MeioTransporte.Aviao;
        if (n.Contains("onibus") || n.Contains("rodovi")) return MeioTransporte.Onibus;
        if (carro) return MeioTransporte.CarroAlugado;
        return MeioTransporte.Planilha;
    }

    /// <summary>Aceita "1.234", "1,234", "1234,0", "1 234" e números do Excel.</summary>
    public static int? Inteiro(string? txt)
    {
        if (string.IsNullOrWhiteSpace(txt)) return null;
        var t = Regex.Replace(txt.Trim(), @"[\s ]", "");
        t = Regex.Replace(t, @"[^\d.,\-]", "");
        if (t.Length == 0 || t == "-") return null;
        if (Regex.IsMatch(t, @"^\d{1,3}([.,]\d{3})+$")) t = t.Replace(".", "").Replace(",", "");
        else t = t.Replace(",", ".");
        return decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? (int)Math.Round(v, MidpointRounding.AwayFromZero) : null;
    }

    private static string Limpar(string s) => Regex.Replace(s.Replace(' ', ' '), @"\s+", " ").Trim().Trim('"').Trim();

    private static string NormalizarCabecalho(string s) =>
        Regex.Replace(Localidades.Normalizar(Limpar(s)).Replace(".", "").Replace("*", "").Replace("º", "").Replace(":", ""), @"\s+", " ").Trim();

    private static string Letra(int i) => i < 26 ? ((char)('A' + i)).ToString() : $"{(char)('A' + i / 26 - 1)}{(char)('A' + i % 26)}";

    /// <summary>Modelo .xlsx para preencher.</summary>
    public static byte[] Modelo()
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Unidades");
        string[] cab = ["Descrição", "UF", "Cidade", "CEP", "Qtde itens", "Qtde técnicos", "Produtividade", "Transporte"];
        for (int i = 0; i < cab.Length; i++) ws.Cell(1, i + 1).Value = cab[i];
        ws.Range(1, 1, 1, cab.Length).Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(XLColor.FromHtml("#1F4E79"));
        object[][] ex =
        [
            ["Matriz", "SP", "São Paulo", "01310-100", 10000, 4, 190, "Automático"],
            ["Filial Macapá", "AP - Amapá", "Macapá", "", 440, 2, "", "Avião"],
            ["Depósito Interior RS", "Rio Grande do Sul", "", "", 1200, "", "", ""],
        ];
        for (int r = 0; r < ex.Length; r++)
            for (int c = 0; c < ex[r].Length; c++) ws.Cell(r + 2, c + 1).Value = XLCellValue.FromObject(ex[r][c]);
        ws.Range(2, 4, 100, 4).Style.NumberFormat.Format = "@";
        var notas = ws.Cell(6, 1);
        notas.Value = "As linhas 2 a 4 são exemplos — apague e preencha. Só UF e Qtde itens são obrigatórios. UF: sigla, nome do estado ou \"SP - São Paulo\". " +
                      "Cidade vazia = capital da UF (ou interior, se escolhido na importação). CEP vazio = CEP do município. Técnicos vazio = técnicos padrão. " +
                      "Produtividade vazia = padrão do sistema. Transporte: Automático, Avião, Avião + carro alugado, Carro alugado ou Ônibus. " +
                      "Linhas sem Qtde itens são ignoradas.";
        notas.Style.Font.SetItalic().Font.SetFontColor(XLColor.Gray);
        ws.Range(6, 1, 6, 8).Merge().Style.Alignment.SetWrapText();
        ws.Row(6).Height = 60;
        ws.Columns(1, 8).AdjustToContents(10, 40);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
