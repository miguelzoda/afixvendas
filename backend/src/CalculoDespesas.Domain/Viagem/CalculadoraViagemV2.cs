using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Domain.Servicos;

namespace CalculoDespesas.Domain.Viagem;

public static class CalculadoraViagemV2
{
    public static CalculoViagemV2Response Calcular(
        CalculoViagemV2Request req,
        ParametrosViagemV2 pv,
        ParametrosComerciaisServicos comercial,
        IReadOnlyList<ParametroRegional> regionais,
        IReadOnlyDictionary<string, decimal>? distanciasResolvidasKm = null)
    {
        var erros = Validar(req);
        if (erros.Count > 0) throw new ValidacaoViagemV2Exception(erros);

        var regMap = regionais.ToDictionary(r => r.Codigo, StringComparer.OrdinalIgnoreCase);
        var baseCoord = new Coordenada(pv.BaseLat, pv.BaseLon);
        decimal aliquotaImposto = req.RegimeFiscal == RegimeDespesasViagem.InclusasNaNf
            ? (req.EmpresaFaturamento == EmpresaFaturamento.Patrimonio ? comercial.ImpostoPatrimonio : comercial.ImpostoSolAdm)
            : 0m;

        // 1. Resolver coordenadas, aeroporto e distância da base para todas as unidades
        var infos = new List<UnidadeResolvida>(req.Unidades.Count);
        for (int i = 0; i < req.Unidades.Count; i++)
        {
            var u = req.Unidades[i];
            var uf = u.Uf.Trim().ToUpperInvariant();
            var mun = BaseIbgeOffline.Buscar(u.Cidade, uf);
            var coord = mun is not null
                ? new Coordenada(mun.Lat, mun.Lon)
                : CoordenadaCapitalUf(uf, baseCoord);

            decimal kmBase = u.DistanciaKmOverride
                ?? ObterDistancia(distanciasResolvidasKm, u.Cidade, uf)
                ?? Logistica.KmEstrada(baseCoord, coord);

            var aero = CatalogoAeroportosBrasil.MaisProximo(coord.Lat, coord.Lon);
            var classif = Localidades.Classificar(uf, u.Cidade);
            var codigoReg = ParametroRegional.MontarCodigo(uf, classif);
            if (!regMap.TryGetValue(codigoReg, out var reg))
                reg = regionais.FirstOrDefault(r => r.Uf.Equals(uf, StringComparison.OrdinalIgnoreCase))
                    ?? new ParametroRegional { Codigo = codigoReg, Uf = uf, HospedagemDiariaDuplo = 290m, AlimentacaoDiariaTecnico = 100m, LocacaoCarroDiaria = 190m, PassagemAerea = 1800m };

            infos.Add(new(i, u, uf, coord, kmBase, aero.Aeroporto, aero.KmEstradaEstimado, codigoReg, reg));
        }

        // 2. Agrupar Polos (40 km) apenas para unidades fora do raio de bate-volta
        var papelPolo = new Dictionary<int, (string papel, string? sedeNome, List<UnidadeResolvida> sats)>();
        if (req.AgruparPolos && pv.RaioPoloKm > 0)
        {
            var elegiveis = infos.Where(x => x.KmBase > pv.RaioBateVoltaKm && x.Input.ModalOverride == ModalViagemV2.Automatico).ToList();
            var polos = Logistica.Agrupar(elegiveis.Select(x => (x.Indice, x.Coord, x.Input.QtdeItens)).ToList(), pv.RaioPoloKm);
            foreach (var polo in polos)
            {
                var sede = infos[polo.Sede];
                var sats = polo.Satelites.Select(s => infos[s.indice]).ToList();
                papelPolo[sede.Indice] = ("Sede", null, sats);
                foreach (var sat in sats)
                    papelPolo[sat.Indice] = ("Satelite", string.IsNullOrWhiteSpace(sede.Input.Nome) ? sede.Input.Cidade : sede.Input.Nome, []);
            }
        }

        // 3. Calcular cada unidade (Satélites zeram viagem própria e embutem deslocamento na Sede)
        var resultados = new List<UnidadeViagemV2Resultado>(infos.Count);
        var conexoesMapa = new List<ConexaoPoloMapaDto>();

        foreach (var info in infos)
        {
            var u = info.Input;
            int prod = u.ProdutividadeOverride is > 0 ? u.ProdutividadeOverride.Value : Math.Max(1, req.ProdutividadePadrao);
            int tecAtual = u.QtdeTecnicos is > 0 ? u.QtdeTecnicos.Value : SugerirTecnicos(u.QtdeItens, prod);

            if (papelPolo.TryGetValue(info.Indice, out var pp) && pp.papel == "Satelite")
            {
                int diasSat = CalcularDiasUteis(u.QtdeItens, tecAtual, prod, u.QtdeLocais, pv.HorasTrocaLocal);
                resultados.Add(new UnidadeViagemV2Resultado(
                    info.Indice,
                    NomeExibicao(u),
                    u.Cidade,
                    info.Uf,
                    info.CodigoReg,
                    u.QtdeItens,
                    tecAtual,
                    diasSat,
                    0, 0, 0, 0,
                    info.KmBase,
                    info.Aeroporto.Iata,
                    info.Aeroporto.Nome,
                    info.KmAeroporto,
                    ModalViagemV2.CarroBase,
                    "Satelite",
                    pp.sedeNome,
                    0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                    null,
                    tecAtual,
                    []));
                continue;
            }

            List<UnidadeResolvida> sats = papelPolo.TryGetValue(info.Indice, out var ppSede) ? ppSede.sats : [];
            int itensTotalBloco = u.QtdeItens + sats.Sum(s => s.Input.QtdeItens);
            int locaisTotalBloco = Math.Max(1, u.QtdeLocais) + sats.Sum(s => Math.Max(1, s.Input.QtdeLocais));

            foreach (var s in sats)
                conexoesMapa.Add(new(info.Coord.Lat, info.Coord.Lon, s.Coord.Lat, s.Coord.Lon, Logistica.KmEstrada(info.Coord, s.Coord)));

            var modalEfetivo = ResolverModal(u.ModalOverride, info.KmBase, pv);

            // Otimizador 1..8 técnicos usando MO real
            var opcoesEquipe = new List<OpcaoEquipeViagemDto>(8);
            for (int t = 1; t <= 8; t++)
            {
                var sim = CalcularCenario(info, sats, itensTotalBloco, locaisTotalBloco, t, prod, modalEfetivo, pv, req.EstrategiaFds, aliquotaImposto);
                decimal custoMo = Math.Round(t * sim.DiasUteis * req.CustoMoDiarioTecnico, 2);
                opcoesEquipe.Add(new(t, sim.DiasUteis, custoMo, sim.Total, Math.Round(custoMo + sim.Total, 2), t == tecAtual));
            }
            var melhorEquipe = opcoesEquipe.OrderBy(o => o.CustoTotal).First();

            var atual = CalcularCenario(info, sats, itensTotalBloco, locaisTotalBloco, tecAtual, prod, modalEfetivo, pv, req.EstrategiaFds, aliquotaImposto);
            resultados.Add(new UnidadeViagemV2Resultado(
                info.Indice,
                NomeExibicao(u),
                u.Cidade,
                info.Uf,
                info.CodigoReg,
                itensTotalBloco,
                tecAtual,
                atual.DiasUteis,
                atual.DiasDespesa,
                atual.Noites,
                atual.Quartos,
                atual.Carros,
                info.KmBase,
                info.Aeroporto.Iata,
                info.Aeroporto.Nome,
                info.KmAeroporto,
                modalEfetivo,
                sats.Count > 0 ? "Sede" : "Independente",
                null,
                atual.Hospedagem,
                atual.Alimentacao,
                atual.LocacaoCarro,
                atual.DeslocamentoTerrestre,
                atual.PassagemAerea,
                atual.LocomocaoDiaria,
                atual.Outros,
                atual.Subtotal,
                atual.Impostos,
                atual.Total,
                atual.ComparativoFds,
                melhorEquipe.Tecnicos,
                opcoesEquipe));
        }

        // 4. Resumo Consolidado + Mapa
        decimal hospTot = resultados.Sum(r => r.Hospedagem);
        decimal alimTot = resultados.Sum(r => r.Alimentacao);
        decimal aereoTot = resultados.Sum(r => r.PassagemAerea);
        decimal veicTot = resultados.Sum(r => r.LocacaoCarro + r.DeslocamentoTerrestre);
        decimal locoTot = resultados.Sum(r => r.LocomocaoDiaria);
        decimal outTot = resultados.Sum(r => r.Outros);
        decimal subTot = resultados.Sum(r => r.Subtotal);
        decimal impTot = resultados.Sum(r => r.Impostos);
        decimal gerTot = resultados.Sum(r => r.Total);

        var resumo = new ResumoCategoriasViagemDto(
            hospTot, alimTot, aereoTot, veicTot, locoTot, outTot, subTot, aliquotaImposto, impTot, gerTot);

        var pontosMapa = infos.Select((inf, idx) =>
        {
            var res = resultados[idx];
            return new PontoMapaDto(
                res.Nome,
                inf.Input.Cidade,
                inf.Uf,
                inf.Coord.Lat,
                inf.Coord.Lon,
                res.ModalEfetivo.ToString(),
                res.PapelPolo,
                inf.Aeroporto.Iata,
                res.Total,
                inf.Aeroporto.Lat,
                inf.Aeroporto.Lon);
        }).ToList();

        var mapa = new MapaViagemDto(
            $"{pv.BaseCidade}/{pv.BaseUf}",
            pv.BaseLat,
            pv.BaseLon,
            pv.RaioBateVoltaKm,
            pontosMapa,
            conexoesMapa);

        return new CalculoViagemV2Response(resumo, resultados, mapa);
    }

    private static CenarioCalculado CalcularCenario(
        UnidadeResolvida info,
        List<UnidadeResolvida> sats,
        int itensTotal,
        int locaisTotal,
        int tecnicos,
        int prod,
        ModalViagemV2 modal,
        ParametrosViagemV2 pv,
        EstrategiaFds estrategiaFds,
        decimal aliquotaImposto)
    {
        int diasUteis = CalcularDiasUteis(itensTotal, tecnicos, prod, locaisTotal, pv.HorasTrocaLocal);
        int carros = (int)Math.Ceiling(tecnicos / (decimal)Math.Max(1, pv.PassageirosPorCarro));
        int quartos = (int)Math.Ceiling(tecnicos / 2m);
        decimal diariaCarro = info.Input.LocacaoCarroDiariaOverride ?? info.Regional.LocacaoCarroDiaria;
        decimal diariaHotel = info.Input.HospedagemDiariaOverride ?? info.Regional.HospedagemDiariaDuplo;
        decimal passagemAerea = info.Input.PassagemAereaOverride ?? info.Regional.PassagemAerea;

        // Deslocamento diário da Sede do Polo até os Satélites
        decimal kmPoloTotal = 0m;
        foreach (var sat in sats)
        {
            int diasSat = CalcularDiasUteis(sat.Input.QtdeItens, tecnicos, prod, sat.Input.QtdeLocais, pv.HorasTrocaLocal);
            decimal kmSat = Logistica.KmEstrada(info.Coord, sat.Coord);
            kmPoloTotal += diasSat * 2m * kmSat * pv.CustoKmTaxaUnica * carros;
        }
        kmPoloTotal = Math.Round(kmPoloTotal, 2);

        if (modal == ModalViagemV2.BateVoltaCarro)
        {
            decimal alim = Math.Round(pv.AlimentacaoBateVolta * diasUteis * tecnicos, 2);
            decimal locCarro = Math.Round(diariaCarro * diasUteis * carros, 2);
            decimal kmDiario = Math.Round(info.KmBase * 2m * diasUteis * pv.CustoKmTaxaUnica * carros, 2) + kmPoloTotal;
            return FinalizarCustos(diasUteis, diasUteis, 0, quartos, carros, 0m, alim, locCarro, kmDiario, 0m, 0m, pv.PercentualOutros, aliquotaImposto, null);
        }

        int fds = diasUteis > 5 ? (diasUteis - 1) / 5 : 0;
        bool temCarro = modal is ModalViagemV2.CarroBase or ModalViagemV2.AviaoCarro;
        bool usaAereo = modal is ModalViagemV2.AviaoCarro or ModalViagemV2.AviaoSemCarro;

        // Transporte base inicial (ida + volta)
        decimal aereoBase = usaAereo ? Math.Round(passagemAerea * tecnicos, 2) : 0m;
        decimal terrestreBase = modal switch
        {
            ModalViagemV2.CarroBase => Math.Round(info.KmBase * 2m * pv.CustoKmTaxaUnica * carros, 2),
            ModalViagemV2.AviaoCarro when info.KmAeroporto > 15m => Math.Round(info.KmAeroporto * 2m * pv.CustoKmTaxaUnica * carros, 2),
            ModalViagemV2.Onibus => Math.Round(info.KmBase * 2m * pv.TarifaOnibusKm * tecnicos, 2),
            _ => 0m,
        };
        terrestreBase += kmPoloTotal;

        // Cenário 1: Ficar no destino no FDS
        int diasFicar = diasUteis + fds * 2 + 1;
        int noitesFicar = Math.Max(0, diasFicar - 1);
        decimal hospFicar = Math.Round(diariaHotel * noitesFicar * quartos, 2);
        decimal alimFicar = Math.Round(pv.AlimentacaoPernoite * diasFicar * tecnicos, 2);
        decimal carroFicar = temCarro ? Math.Round(diariaCarro * diasFicar * carros, 2) : 0m;
        decimal locoFicar = !temCarro ? Math.Round(pv.LocomocaoDiariaSemCarro * diasFicar, 2) : 0m;
        decimal baseFicar = hospFicar + alimFicar + carroFicar + locoFicar + aereoBase + terrestreBase;

        if (fds == 0)
            return FinalizarCustos(diasUteis, diasFicar, noitesFicar, quartos, carros, hospFicar, alimFicar, carroFicar, terrestreBase, aereoBase, locoFicar, pv.PercentualOutros, aliquotaImposto, null);

        // Cenário 2: Voltar para base no FDS
        int diasVoltar = diasUteis + 1;
        int noitesVoltar = Math.Max(0, diasUteis - fds);
        decimal hospVoltar = Math.Round(diariaHotel * noitesVoltar * quartos, 2);
        decimal alimVoltar = Math.Round(pv.AlimentacaoPernoite * diasVoltar * tecnicos, 2);
        decimal carroVoltar = temCarro ? Math.Round(diariaCarro * diasVoltar * carros, 2) : 0m;
        decimal locoVoltar = !temCarro ? Math.Round(pv.LocomocaoDiariaSemCarro * diasVoltar, 2) : 0m;
        decimal retornoFdsAereo = usaAereo ? Math.Round(fds * passagemAerea * tecnicos, 2) : 0m;
        decimal retornoFdsTerr = modal switch
        {
            ModalViagemV2.CarroBase => Math.Round(fds * info.KmBase * 2m * pv.CustoKmTaxaUnica * carros, 2),
            ModalViagemV2.Onibus => Math.Round(fds * info.KmBase * 2m * pv.TarifaOnibusKm * tecnicos, 2),
            _ => 0m,
        };
        decimal baseVoltar = hospVoltar + alimVoltar + carroVoltar + locoVoltar + aereoBase + retornoFdsAereo + terrestreBase + retornoFdsTerr;

        bool escolherVoltar = estrategiaFds switch
        {
            EstrategiaFds.SempreVoltar => true,
            EstrategiaFds.SempreFicar => false,
            _ => baseVoltar < baseFicar,
        };

        var comp = new ComparativoFdsDto(
            fds,
            Math.Round(baseFicar * (1m + pv.PercentualOutros), 2),
            Math.Round(baseVoltar * (1m + pv.PercentualOutros), 2),
            escolherVoltar ? "Voltar" : "Ficar",
            Math.Round(Math.Abs(baseFicar - baseVoltar) * (1m + pv.PercentualOutros), 2));

        return escolherVoltar
            ? FinalizarCustos(diasUteis, diasVoltar, noitesVoltar, quartos, carros, hospVoltar, alimVoltar, carroVoltar, terrestreBase + retornoFdsTerr, aereoBase + retornoFdsAereo, locoVoltar, pv.PercentualOutros, aliquotaImposto, comp)
            : FinalizarCustos(diasUteis, diasFicar, noitesFicar, quartos, carros, hospFicar, alimFicar, carroFicar, terrestreBase, aereoBase, locoFicar, pv.PercentualOutros, aliquotaImposto, comp);
    }

    private static CenarioCalculado FinalizarCustos(
        int diasUteis, int diasDespesa, int noites, int quartos, int carros,
        decimal hosp, decimal alim, decimal carro, decimal terrestre, decimal aereo, decimal loco,
        decimal pctOutros, decimal aliquotaImposto, ComparativoFdsDto? comp)
    {
        decimal baseCustos = hosp + alim + carro + terrestre + aereo + loco;
        decimal outros = Math.Round(baseCustos * pctOutros, 2);
        decimal sub = baseCustos + outros;
        decimal total = aliquotaImposto is > 0m and < 1m
            ? Math.Round(sub / (1m - aliquotaImposto), 2)
            : sub;
        decimal imp = Math.Round(total - sub, 2);
        return new(diasUteis, diasDespesa, noites, quartos, carros, hosp, alim, carro, terrestre, aereo, loco, outros, sub, imp, total, comp);
    }

    private static ModalViagemV2 ResolverModal(ModalViagemV2 overrideModal, decimal kmBase, ParametrosViagemV2 pv)
    {
        if (overrideModal != ModalViagemV2.Automatico) return overrideModal;
        if (kmBase <= pv.RaioBateVoltaKm) return ModalViagemV2.BateVoltaCarro;
        if (kmBase <= pv.RaioCarroBaseKm) return ModalViagemV2.CarroBase;
        return ModalViagemV2.AviaoCarro;
    }

    private static int SugerirTecnicos(int itens, int prod)
    {
        int dh = (int)Math.Ceiling(itens / (decimal)Math.Max(1, prod));
        return dh <= 2 ? 1 : Math.Clamp((int)Math.Ceiling(dh / 10m), 2, 6);
    }

    private static int CalcularDiasUteis(int itens, int tecnicos, int prod, int qtdeLocais, decimal horasTrocaLocal)
    {
        int trocas = Math.Max(0, Math.Max(1, qtdeLocais) - Math.Max(1, tecnicos));
        decimal horasTroca = trocas * horasTrocaLocal;
        return Math.Max(1, (int)Math.Ceiling((itens / (decimal)Math.Max(1, prod) + horasTroca / 8m) / Math.Max(1, tecnicos)));
    }

    private static decimal? ObterDistancia(IReadOnlyDictionary<string, decimal>? map, string cidade, string uf)
    {
        if (map is null) return null;
        var chave = $"{Localidades.Normalizar(cidade)}|{uf.ToUpperInvariant()}";
        return map.TryGetValue(chave, out var d) ? d : null;
    }

    private static Coordenada CoordenadaCapitalUf(string uf, Coordenada fallback)
    {
        var cap = Localidades.Buscar(uf)?.Capital;
        var mun = cap is not null ? BaseIbgeOffline.Buscar(cap, uf) : null;
        return mun is not null ? new Coordenada(mun.Lat, mun.Lon) : fallback;
    }

    private static string NomeExibicao(UnidadeViagemV2Input u) =>
        string.IsNullOrWhiteSpace(u.Nome) ? $"{u.Cidade}/{u.Uf.ToUpperInvariant()}" : u.Nome.Trim();

    private static List<string> Validar(CalculoViagemV2Request req)
    {
        var erros = new List<string>();
        if (req.Unidades.Count == 0) erros.Add("Adicione pelo menos uma unidade para calcular a viagem.");
        if (req.ProdutividadePadrao <= 0) erros.Add("Produtividade padrão deve ser maior que zero.");
        for (int i = 0; i < req.Unidades.Count; i++)
        {
            var u = req.Unidades[i];
            if (string.IsNullOrWhiteSpace(u.Cidade) || string.IsNullOrWhiteSpace(u.Uf))
                erros.Add($"Unidade #{i + 1}: informe Cidade e UF.");
            if (u.QtdeItens <= 0)
                erros.Add($"Unidade #{i + 1}: quantidade de itens deve ser maior que zero.");
        }
        return erros;
    }

    private sealed record UnidadeResolvida(
        int Indice, UnidadeViagemV2Input Input, string Uf, Coordenada Coord,
        decimal KmBase, AeroportoBrasil Aeroporto, decimal KmAeroporto,
        string CodigoReg, ParametroRegional Regional);

    private sealed record CenarioCalculado(
        int DiasUteis, int DiasDespesa, int Noites, int Quartos, int Carros,
        decimal Hospedagem, decimal Alimentacao, decimal LocacaoCarro, decimal DeslocamentoTerrestre,
        decimal PassagemAerea, decimal LocomocaoDiaria, decimal Outros, decimal Subtotal,
        decimal Impostos, decimal Total, ComparativoFdsDto? ComparativoFds);
}
