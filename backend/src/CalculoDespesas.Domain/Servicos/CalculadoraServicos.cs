namespace CalculoDespesas.Domain.Servicos;

public static class CalculadoraServicos
{
    public static CalculoServicosResponse Calcular(
        CalculoServicosRequest req,
        ParametrosComerciaisServicos p,
        IReadOnlyList<CargoMdo> cargos,
        IReadOnlyList<MatrizSetorPorte> matrizes,
        IReadOnlyList<ItemCatalogoPlaca> catalogoPlacas,
        IReadOnlyList<ItemCatalogoCivil> catalogoCivil)
    {
        var erros = Validar(req);
        if (erros.Count > 0) throw new ValidacaoServicosException(erros);

        var cargoMap = cargos
            .GroupBy(c => c.Codigo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Ativo).ThenBy(x => x.Id).First(), StringComparer.OrdinalIgnoreCase);
        var placaMap = catalogoPlacas
            .GroupBy(x => x.Codigo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Ativo).ThenBy(x => x.Id).First(), StringComparer.OrdinalIgnoreCase);
        var civilMap = catalogoCivil
            .GroupBy(x => x.Codigo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Ativo).ThenBy(x => x.Id).First(), StringComparer.OrdinalIgnoreCase);
        var overrides = req.HorasPorCargoOverride ?? new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        int porteReferencia = Math.Max(req.QtdInventario, Math.Max(req.QtdContabil, req.QtdAvaliacao));
        int setorId = CnaeSetorMapper.Setores.ContainsKey(req.SetorId) ? req.SetorId : 3;
        string setorNome = CnaeSetorMapper.NomeSetor(setorId);

        var faixa = SelecionarFaixa(matrizes, setorId, porteReferencia);

        // Complexidade operacional ajusta produtividade/horas (nunca polui o denominador financeiro)
        decimal fatorCampo = 1m
            - (req.TrocaPlacasAntigas ? 0.10m : 0m)
            - (req.AmbienteRestritoIndustrial ? 0.10m : 0m)
            + (Math.Clamp(req.PercentualJaEmplaquetado, 0m, 100m) / 100m * 0.10m);
        fatorCampo = Math.Clamp(fatorCampo, 0.50m, 1.25m);

        decimal prodInvEfetiva = req.ProdutividadeInvOverride is > 0
            ? req.ProdutividadeInvOverride.Value
            : Math.Max(1m, Math.Round(faixa.ProdFisico * fatorCampo, 0, MidpointRounding.AwayFromZero));

        decimal fatorCtb = req.BaseContabilDesorganizada ? 0.85m : 1.00m;
        decimal prodCtbEfetiva = req.ProdutividadeCtbOverride is > 0
            ? req.ProdutividadeCtbOverride.Value
            : Math.Max(1m, Math.Round(faixa.ProdContabil * fatorCtb, 0, MidpointRounding.AwayFromZero));

        decimal prodAvalEfetiva = req.ProdutividadeAvalOverride is > 0
            ? req.ProdutividadeAvalOverride.Value
            : Math.Max(1m, faixa.ProdAvaliacao);

        bool temServico = req.QtdInventario > 0 || req.QtdContabil > 0 || req.QtdAvaliacao > 0;

        // 1. Inventário Físico (Campo + Gestão remota de Inventário)
        int tecnicosCampo = 0;
        int diasCampo = 0;
        var linhasInv = new List<AlocacaoCargoDto>();
        if (req.QtdInventario > 0)
        {
            int diasHomem = (int)Math.Ceiling(req.QtdInventario / prodInvEfetiva);
            tecnicosCampo = req.TecnicosCampoDesejados is > 0
                ? req.TecnicosCampoDesejados.Value
                : (diasHomem <= 2 ? 1 : Math.Clamp((int)Math.Ceiling(diasHomem / 10m), 2, 8));
            diasCampo = (int)Math.Ceiling(diasHomem / (decimal)tecnicosCampo);

            int supervisores = Math.Max(1, (int)Math.Ceiling(tecnicosCampo / (decimal)(Math.Max(1, p.AuxiliaresPorSupervisor) + 1)));
            int auxiliares = Math.Max(0, tecnicosCampo - supervisores);
            decimal somaAux = p.PctCampoPleno + p.PctCampoJunior;
            decimal ratioPl = somaAux > 0 ? p.PctCampoPleno / somaAux : 0.5m;
            int plenos = (int)Math.Ceiling(auxiliares * ratioPl);
            int juniores = Math.Max(0, auxiliares - plenos);

            decimal horasPessoa = diasCampo * 8m;
            AdicionarAlocacao(linhasInv, "Campo", "GER_INV", p.HorasGerenteInvRemoto, cargoMap, overrides);
            AdicionarAlocacao(linhasInv, "Campo", "COORD_INV", p.HorasCoordInvRemoto, cargoMap, overrides);
            AdicionarAlocacao(linhasInv, "Campo", "SUP_INV", supervisores * horasPessoa, cargoMap, overrides);
            if (plenos > 0 || overrides.ContainsKey("Campo:AUX_INV_PL"))
                AdicionarAlocacao(linhasInv, "Campo", "AUX_INV_PL", plenos * horasPessoa, cargoMap, overrides);
            if (juniores > 0 || overrides.ContainsKey("Campo:AUX_INV_JR"))
                AdicionarAlocacao(linhasInv, "Campo", "AUX_INV_JR", juniores * horasPessoa, cargoMap, overrides);
        }

        // 2. Conciliação Contábil + Saneamento + CPCs
        var linhasCtb = new List<AlocacaoCargoDto>();
        if (req.QtdContabil > 0)
        {
            decimal horasConcil = Math.Ceiling(req.QtdContabil / prodCtbEfetiva) * 8m;
            decimal horasSan = req.IncluirSaneamento
                ? Math.Round(faixa.HorasSaneamento * (req.BaseContabilDesorganizada ? 1.20m : 1.00m), 0, MidpointRounding.AwayFromZero)
                : 0m;
            decimal horasCpcs = req.IncluirCpcs ? 16m : 0m;

            decimal hGestao = Math.Round(horasConcil * p.PctCtbGestao, 1);
            decimal hGerCtb = Math.Round(hGestao / 3m, 1) + (horasCpcs * 0.25m);
            decimal hCoordCtb = Math.Round(hGestao - Math.Round(hGestao / 3m, 1), 1);
            decimal hSenior = Math.Round(horasConcil * p.PctCtbSenior, 1);
            decimal hPleno = Math.Round(horasConcil * p.PctCtbPleno, 1) + Math.Round(horasSan * 0.60m, 1) + (horasCpcs * 0.75m);
            decimal hJunior = Math.Max(0m, horasConcil - Math.Round(hGestao / 3m, 1) - hCoordCtb - hSenior - Math.Round(horasConcil * p.PctCtbPleno, 1));
            decimal hAuxInvSan = Math.Round(horasSan * 0.40m, 1);

            AdicionarAlocacao(linhasCtb, "Contabil", "GER_CTB", hGerCtb, cargoMap, overrides);
            AdicionarAlocacao(linhasCtb, "Contabil", "COORD_CTB", hCoordCtb, cargoMap, overrides);
            AdicionarAlocacao(linhasCtb, "Contabil", "ANA_CTB_SR", hSenior, cargoMap, overrides);
            AdicionarAlocacao(linhasCtb, "Contabil", "ANA_CTB_PL", hPleno, cargoMap, overrides);
            AdicionarAlocacao(linhasCtb, "Contabil", "ANA_CTB_JR", hJunior, cargoMap, overrides);
            if (hAuxInvSan > 0 || overrides.ContainsKey("Contabil:AUX_INV_PL"))
                AdicionarAlocacao(linhasCtb, "Contabil", "AUX_INV_PL", hAuxInvSan, cargoMap, overrides);
        }

        // 3. Avaliação de Bens
        var linhasAval = new List<AlocacaoCargoDto>();
        if (req.QtdAvaliacao > 0)
        {
            decimal horasBaseAval = Math.Ceiling(req.QtdAvaliacao / prodAvalEfetiva) * 8m;
            decimal horasVisita = Math.Max(0, req.DiasVisitaTecnicaEngenheiro) * 8m;
            decimal hEng = Math.Round(horasBaseAval * p.PctAvalEngenheiro, 1) + horasVisita;
            decimal hAuxEng = Math.Max(0m, horasBaseAval - Math.Round(horasBaseAval * p.PctAvalEngenheiro, 1));

            AdicionarAlocacao(linhasAval, "Avaliacao", "ENG_MEC", hEng, cargoMap, overrides);
            AdicionarAlocacao(linhasAval, "Avaliacao", "AUX_ENG_MEC", hAuxEng, cargoMap, overrides);
        }

        // 4. Governança & Entrega (base fixa 26h da aba SERVIÇOS (POR HORA) + semanas extras de campo)
        var linhasGov = new List<AlocacaoCargoDto>();
        if (temServico)
        {
            int semanasExtras = diasCampo > 5 ? (diasCampo - 1) / 5 : 0;
            AdicionarAlocacao(linhasGov, "Governanca", "DIR_PROJ", 5m + semanasExtras * 1m, cargoMap, overrides);
            AdicionarAlocacao(linhasGov, "Governanca", "GER_PROJ", 3m + semanasExtras * 2m, cargoMap, overrides);
            AdicionarAlocacao(linhasGov, "Governanca", "QUALIDADE", 2m, cargoMap, overrides);
            AdicionarAlocacao(linhasGov, "Governanca", "AUX_PROJ", 16m + semanasExtras * 2m, cargoMap, overrides);
        }

        var etapas = new List<EtapaEquipeDto>();
        if (linhasGov.Count > 0)
            etapas.Add(new("Governanca", "Governança & Entrega Final", linhasGov.Sum(x => x.Horas), Math.Round(linhasGov.Sum(x => x.CustoTotal), 2), linhasGov));
        if (linhasInv.Count > 0)
            etapas.Add(new("Campo", "Inventário Físico", linhasInv.Sum(x => x.Horas), Math.Round(linhasInv.Sum(x => x.CustoTotal), 2), linhasInv));
        if (linhasCtb.Count > 0)
            etapas.Add(new("Contabil", "Conciliação, Saneamento & CPCs", linhasCtb.Sum(x => x.Horas), Math.Round(linhasCtb.Sum(x => x.CustoTotal), 2), linhasCtb));
        if (linhasAval.Count > 0)
            etapas.Add(new("Avaliacao", "Avaliação de Bens", linhasAval.Sum(x => x.Horas), Math.Round(linhasAval.Sum(x => x.CustoTotal), 2), linhasAval));

        decimal custoGov = linhasGov.Sum(x => x.CustoTotal);
        decimal custoInv = linhasInv.Sum(x => x.CustoTotal);
        decimal custoCtb = linhasCtb.Sum(x => x.CustoTotal);
        decimal custoAval = linhasAval.Sum(x => x.CustoTotal);
        decimal custoOperacional = custoInv + custoCtb + custoAval;
        decimal custoMoTotal = Math.Round(custoGov + custoOperacional, 2, MidpointRounding.AwayFromZero);

        // 5. Formação do PV (SERVIÇOS (POR HORA))
        decimal fatorPorte = porteReferencia <= 1000
            ? p.FatorPorteAte1000
            : porteReferencia <= 3000
                ? p.FatorPorteAte3000
                : p.FatorPorteAcima3000;

        decimal margemBase = ResolverMargemBase(req, p);
        decimal margemEfetiva = Math.Round(margemBase * fatorPorte, 6);
        decimal impostoPct = req.EmpresaFaturamento == EmpresaFaturamento.Patrimonio ? p.ImpostoPatrimonio : p.ImpostoSolAdm;
        decimal adicTrim = req.Trimestre switch
        {
            1 => p.Trimestre1,
            2 => p.Trimestre2,
            3 => p.Trimestre3,
            4 => p.Trimestre4,
            _ => 0m,
        };
        decimal adicTipo = req.TipoServico switch
        {
            TipoServicoComercial.Premium => p.AdicPremium,
            TipoServicoComercial.LowCost => p.AdicLowCost,
            _ => p.AdicPadrao,
        };
        decimal adicPrazo = req.PrazoPagamento switch
        {
            PrazoPagamentoComercial.Ate60 => p.PrazoAte60,
            PrazoPagamentoComercial.Ate90 => p.PrazoAte90,
            PrazoPagamentoComercial.Mais120 => p.PrazoMais120,
            _ => p.PrazoAte30,
        };

        decimal fatorV1 = p.AdmComPercentual + impostoPct + margemEfetiva + adicTrim + adicTipo + adicPrazo;
        if (fatorV1 >= p.TetoDenominadorV1)
        {
            throw new ValidacaoServicosException([
                $"O Fator V1 ({fatorV1 * 100m:N2}%) atingiu ou ultrapassou o limite de segurança ({p.TetoDenominadorV1 * 100m:N0}%). Reduza a margem ou o padrão do serviço para evitar distorção no divisor."
            ]);
        }

        decimal divisor = 1m - fatorV1;
        decimal pvServicosExato = temServico && custoMoTotal > 0m
            ? Math.Round(custoMoTotal / divisor, 2, MidpointRounding.AwayFromZero)
            : 0m;

        // 6. Rateio exato 100% fechado (CustoEtapa / CustoOperacional) -> Itens P&S por Item
        var itensProposta = new List<ItemPropostaDto>();
        decimal desconto = Math.Clamp(req.DescontoPercentual, 0m, 50m);

        decimal pvInvUnit = 0m, pvCtbUnit = 0m, pvAvalUnit = 0m;
        if (pvServicosExato > 0m && custoOperacional > 0m)
        {
            if (req.QtdInventario > 0 && custoInv > 0m)
            {
                decimal pvFrente = pvServicosExato * (custoInv / custoOperacional);
                pvInvUnit = Math.Round(pvFrente / req.QtdInventario, 2, MidpointRounding.AwayFromZero);
                decimal totalLinha = Math.Round(pvInvUnit * req.QtdInventario * (1m - desconto / 100m), 2, MidpointRounding.AwayFromZero);
                itensProposta.Add(new("Servico", req.QtdInventario, "Item", "Inventário Físico de Ativo Imobilizado", pvInvUnit, desconto, totalLinha));
            }
            if (req.QtdContabil > 0 && custoCtb > 0m)
            {
                decimal pvFrente = pvServicosExato * (custoCtb / custoOperacional);
                pvCtbUnit = Math.Round(pvFrente / req.QtdContabil, 2, MidpointRounding.AwayFromZero);
                decimal totalLinha = Math.Round(pvCtbUnit * req.QtdContabil * (1m - desconto / 100m), 2, MidpointRounding.AwayFromZero);
                string descCtb = req.IncluirSaneamento && req.IncluirCpcs
                    ? "Conciliação Contábil, Saneamento e CPCs"
                    : req.IncluirSaneamento
                        ? "Conciliação Contábil e Saneamento"
                        : "Conciliação Contábil";
                itensProposta.Add(new("Servico", req.QtdContabil, "Item", descCtb, pvCtbUnit, desconto, totalLinha));
            }
            if (req.QtdAvaliacao > 0 && custoAval > 0m)
            {
                decimal pvFrente = pvServicosExato * (custoAval / custoOperacional);
                pvAvalUnit = Math.Round(pvFrente / req.QtdAvaliacao, 2, MidpointRounding.AwayFromZero);
                decimal totalLinha = Math.Round(pvAvalUnit * req.QtdAvaliacao * (1m - desconto / 100m), 2, MidpointRounding.AwayFromZero);
                itensProposta.Add(new("Servico", req.QtdAvaliacao, "Item", "Avaliação de Bens (Vida Útil / Valor Justo)", pvAvalUnit, desconto, totalLinha));
            }
        }

        // 7. Blocos Opcionais: Placas, Avaliação Civil, Item Adicional
        var alertas = new List<string>();
        foreach (var pl in req.Placas.Where(x => x.Quantidade > 0))
        {
            var codigo = pl.Codigo ?? "";
            if (placaMap.TryGetValue(codigo, out var cat))
            {
                decimal unit = Math.Round(pl.ValorUnitarioOverride ?? cat.PrecoSugerido, 2, MidpointRounding.AwayFromZero);
                bool abaixoMin = unit < cat.PrecoMinimo;
                if (abaixoMin)
                    alertas.Add($"Placa '{cat.Nome}' está abaixo do mínimo recomendado ({cat.PrecoMinimo:C2}).");
                decimal tot = Math.Round(unit * pl.Quantidade, 2, MidpointRounding.AwayFromZero);
                itensProposta.Add(new("Placas", pl.Quantidade, cat.Unidade, cat.Nome, unit, 0m, tot, abaixoMin));
            }
            else if (!string.IsNullOrWhiteSpace(pl.CustomNome))
            {
                string nome = pl.CustomNome.Trim();
                decimal unit = Math.Round(pl.ValorUnitarioOverride ?? 0m, 2, MidpointRounding.AwayFromZero);
                string unidade = string.IsNullOrWhiteSpace(pl.CustomUnidade) ? "Un" : pl.CustomUnidade.Trim();
                bool abaixoMin = pl.CustomCustoUnitario is > 0m && unit < pl.CustomCustoUnitario.Value;
                if (abaixoMin)
                    alertas.Add($"Placa '{nome}' está abaixo do custo base informado ({pl.CustomCustoUnitario!.Value:C2}).");
                decimal tot = Math.Round(unit * pl.Quantidade, 2, MidpointRounding.AwayFromZero);
                itensProposta.Add(new("Placas", pl.Quantidade, unidade, nome, unit, 0m, tot, abaixoMin));
            }
        }

        foreach (var cv in req.AvaliacoesCivis.Where(x => x.Quantidade > 0))
        {
            if (!civilMap.TryGetValue(cv.Codigo, out var cat)) continue;
            decimal baseVal = cv.Escopo switch
            {
                EscopoAvaliacaoCivil.SomenteVu => cat.ValorSomenteVu,
                EscopoAvaliacaoCivil.Seguros => cat.ValorSeguros,
                _ => cat.ValorCompleta,
            };
            decimal calc = cv.Distancia300a500Km ? baseVal * (1m + cat.AcrescimoDistanciaPct) : baseVal;
            decimal unit = Math.Round(cv.ValorUnitarioOverride ?? calc, 2, MidpointRounding.AwayFromZero);
            decimal tot = Math.Round(unit * cv.Quantidade, 2, MidpointRounding.AwayFromZero);
            string suf = cv.Escopo == EscopoAvaliacaoCivil.SomenteVu ? " (Somente VU)"
                : cv.Escopo == EscopoAvaliacaoCivil.Seguros ? " (Seguros)" : "";
            itensProposta.Add(new("Civil", cv.Quantidade, "Imóvel", $"Avaliação Civil — {cat.Nome}{suf}", unit, 0m, tot));
        }

        foreach (var ad in req.ItensAdicionais.Where(x => x.Quantidade > 0 && !string.IsNullOrWhiteSpace(x.Descricao)))
        {
            decimal unit = Math.Round(ad.ValorUnitario, 2, MidpointRounding.AwayFromZero);
            decimal tot = Math.Round(unit * ad.Quantidade, 2, MidpointRounding.AwayFromZero);
            itensProposta.Add(new("Adicional", ad.Quantidade, string.IsNullOrWhiteSpace(ad.Unidade) ? "Serv" : ad.Unidade.Trim(), ad.Descricao.Trim(), unit, 0m, tot));
        }

        decimal subtotalServicos = itensProposta.Where(i => i.Grupo == "Servico").Sum(i => i.Total);
        decimal subtotalExtras = itensProposta.Where(i => i.Grupo != "Servico").Sum(i => i.Total);
        decimal totalProposta = Math.Round(subtotalServicos + subtotalExtras, 2, MidpointRounding.AwayFromZero);

        // 8. Semáforo de Pisos Mínimos e Regras Comerciais
        var semaforos = new List<SemaforoPisoDto>();
        bool requerAprovacao = false;

        if (req.QtdInventario > 0)
        {
            decimal val = Math.Round(pvInvUnit * (1m - desconto / 100m), 2);
            bool ok = val >= p.PisoInv;
            if (!ok) { requerAprovacao = true; alertas.Add($"Inventário Físico ({val:C2}/item) abaixo do piso mínimo ({p.PisoInv:C2})."); }
            semaforos.Add(new("INV", "Inventário", val, p.PisoInv, ok));
        }
        if (req.QtdContabil > 0)
        {
            decimal val = Math.Round(pvCtbUnit * (1m - desconto / 100m), 2);
            bool ok = val >= p.PisoCtb;
            if (!ok) { requerAprovacao = true; alertas.Add($"Conciliação Contábil ({val:C2}/item) abaixo do piso mínimo ({p.PisoCtb:C2})."); }
            semaforos.Add(new("CTB", "Contábil", val, p.PisoCtb, ok));

            if (req.QtdContabil < p.MinimoItensContabil)
                alertas.Add($"Atenção: quantidade contábil ({req.QtdContabil:N0}) abaixo do mínimo de referência da tabela ({p.MinimoItensContabil:N0} itens).");
        }
        if (req.QtdInventario > 0 && req.QtdContabil > 0)
        {
            decimal val = Math.Round((pvInvUnit + pvCtbUnit) * (1m - desconto / 100m), 2);
            bool ok = val >= p.PisoInvCtb;
            if (!ok) { requerAprovacao = true; alertas.Add($"Combo INV+CTB ({val:C2}/item) abaixo do piso mínimo ({p.PisoInvCtb:C2})."); }
            semaforos.Add(new("INV_CTB", "INV + CTB", val, p.PisoInvCtb, ok));
        }
        if (req.QtdAvaliacao > 0)
        {
            decimal val = Math.Round(pvAvalUnit * (1m - desconto / 100m), 2);
            bool ok = val >= p.PisoAval;
            if (!ok) { requerAprovacao = true; alertas.Add($"Avaliação de Bens ({val:C2}/item) abaixo do piso mínimo ({p.PisoAval:C2})."); }
            semaforos.Add(new("AVAL", "Avaliação", val, p.PisoAval, ok));
        }
        if (temServico && margemBase < p.MargemMinimo)
        {
            requerAprovacao = true;
            alertas.Add($"Margem base ({margemBase * 100m:N1}%) abaixo da margem mínima ({p.MargemMinimo * 100m:N1}%) — requer aprovação do Glauco.");
        }
        if (temServico && porteReferencia < p.LimiarConsultoriaItens)
        {
            alertas.Add($"Porte abaixo de {p.LimiarConsultoriaItens:N0} itens: tabela sugere atenção redobrada (Consultoria / fator porte {fatorPorte:N2}x aplicado).");
        }

        decimal custoMoDiarioCampo = tecnicosCampo > 0 && diasCampo > 0
            ? Math.Round(custoInv / (tecnicosCampo * diasCampo), 2, MidpointRounding.AwayFromZero)
            : 0m;

        var resumoComercial = new ResumoComercialDto(
            porteReferencia,
            faixa.FaixaDescricao,
            setorNome,
            fatorPorte,
            margemBase,
            margemEfetiva,
            p.AdmComPercentual,
            impostoPct,
            adicTrim,
            adicTipo,
            adicPrazo,
            fatorV1,
            divisor,
            custoMoTotal,
            Math.Round(pvServicosExato * p.AdmComPercentual, 2),
            Math.Round(pvServicosExato * impostoPct, 2),
            Math.Round(pvServicosExato * margemEfetiva, 2),
            pvServicosExato,
            subtotalServicos,
            Math.Round(subtotalServicos - pvServicosExato, 2),
            subtotalExtras,
            totalProposta);

        var resumoCampo = new ResumoCampoParaViagemDto(
            tecnicosCampo,
            diasCampo,
            prodInvEfetiva,
            prodCtbEfetiva,
            prodAvalEfetiva,
            custoMoDiarioCampo);

        return new CalculoServicosResponse(
            resumoComercial,
            etapas,
            resumoCampo,
            itensProposta,
            semaforos,
            alertas,
            requerAprovacao);
    }

    private static List<string> Validar(CalculoServicosRequest req)
    {
        var erros = new List<string>();
        if (req.QtdInventario < 0 || req.QtdContabil < 0 || req.QtdAvaliacao < 0)
            erros.Add("Quantidades de itens não podem ser negativas.");
        if (req.QtdInventario == 0 && req.QtdContabil == 0 && req.QtdAvaliacao == 0
            && req.Placas.Count == 0 && req.AvaliacoesCivis.Count == 0 && req.ItensAdicionais.Count == 0)
            erros.Add("Informe ao menos uma frente de serviço ou item adicional.");
        if (req.Trimestre is < 1 or > 4)
            erros.Add("Trimestre deve estar entre 1 e 4.");
        if (req.DescontoPercentual is < 0 or > 50)
            erros.Add("Desconto deve estar entre 0% e 50%.");
        if (req.PercentualJaEmplaquetado is < 0 or > 100)
            erros.Add("Percentual já emplaquetado deve estar entre 0% e 100%.");
        foreach (var pl in req.Placas)
        {
            if (pl.Quantidade < 0)
                erros.Add("Quantidade de placas não pode ser negativa.");
            if (pl.ValorUnitarioOverride is < 0m)
                erros.Add("Valor unitário de placa não pode ser negativo.");
            if (pl.CustomCustoUnitario is < 0m)
                erros.Add("Custo unitário customizado de placa não pode ser negativo.");
        }
        return erros;
    }

    private static MatrizSetorPorte SelecionarFaixa(IReadOnlyList<MatrizSetorPorte> matrizes, int setorId, int porte)
    {
        var doSetor = matrizes
            .Where(m => m.SetorId == setorId)
            .OrderBy(m => m.OrdemFaixa)
            .ToList();

        if (doSetor.Count == 0)
            doSetor = matrizes.OrderBy(m => m.OrdemFaixa).ToList();

        if (doSetor.Count == 0)
            return new MatrizSetorPorte
            {
                SetorId = setorId,
                SetorNome = CnaeSetorMapper.NomeSetor(setorId),
                OrdemFaixa = 1,
                FaixaDescricao = "Padrão",
                ProdFisico = 192,
                ProdContabil = 1200,
                ProdAvaliacao = 780,
                ProdReconstituicao = 150,
                HorasSaneamento = 24,
                PrazoDias = 60,
            };

        return doSetor.FirstOrDefault(f => porte <= (f.ItensMax ?? int.MaxValue)) ?? doSetor[^1];
    }

    private static decimal ResolverMargemBase(CalculoServicosRequest req, ParametrosComerciaisServicos p) =>
        req.MargemPreset switch
        {
            PresetMargem.Desespero => p.MargemDesespero,
            PresetMargem.Minimo => p.MargemMinimo,
            PresetMargem.Padrao => p.MargemPadrao,
            PresetMargem.Desejavel => p.MargemDesejavel,
            PresetMargem.Alta => p.MargemAlta,
            PresetMargem.Excelente => p.MargemExcelente,
            PresetMargem.Top => p.MargemTop,
            PresetMargem.Personalizada => Math.Clamp(req.MargemPersonalizada ?? p.MargemPadrao, 0m, 0.80m),
            _ => p.MargemPadrao,
        };

    private static void AdicionarAlocacao(
        List<AlocacaoCargoDto> lista,
        string etapa,
        string cargoCodigo,
        decimal horasPadrao,
        Dictionary<string, CargoMdo> cargoMap,
        Dictionary<string, decimal> overrides)
    {
        if (!cargoMap.TryGetValue(cargoCodigo, out var cargo)) return;
        var chave = $"{etapa}:{cargoCodigo}";
        bool editado = overrides.TryGetValue(chave, out var horasOverride);
        decimal horas = Math.Max(0m, editado ? horasOverride : horasPadrao);
        decimal custoTotal = Math.Round(horas * cargo.CustoHora, 2, MidpointRounding.AwayFromZero);
        lista.Add(new(etapa, cargo.Codigo, cargo.Nome, horas, cargo.CustoHora, custoTotal, editado));
    }
}
