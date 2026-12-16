namespace CalculoDespesas.Domain.Servicos;

public class CargoMdo
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Grupo { get; set; } = ""; // Gestao | Campo | Contabil | Avaliacao
    public decimal SalarioMensal { get; set; }
    public decimal HorasMes { get; set; } = 160m;
    public decimal PercentualEncargos { get; set; }
    public decimal? CustoHoraBaseOverride { get; set; }
    public bool Ativo { get; set; } = true;

    public decimal CustoHora =>
        HorasMes <= 0 && !CustoHoraBaseOverride.HasValue
            ? 0m
            : Math.Round((CustoHoraBaseOverride ?? (SalarioMensal / HorasMes)) * (1m + PercentualEncargos), 4);
}

public class MatrizSetorPorte
{
    public int Id { get; set; }
    public int SetorId { get; set; }
    public string SetorNome { get; set; } = "";
    public int OrdemFaixa { get; set; }
    public string FaixaDescricao { get; set; } = "";
    public int ItensMin { get; set; }
    public int? ItensMax { get; set; }
    public int ProdFisico { get; set; }
    public int ProdContabil { get; set; }
    public int ProdAvaliacao { get; set; }
    public int ProdReconstituicao { get; set; }
    public int HorasSaneamento { get; set; }
    public int PrazoDias { get; set; }
}

public class ParametrosComerciaisServicos
{
    public int Id { get; set; } = 1;
    public decimal AdmComPercentual { get; set; } = 0.25m;
    public decimal ImpostoPatrimonio { get; set; } = 0.1760m;
    public decimal ImpostoSolAdm { get; set; } = 0.1384m;
    public decimal FatorPorteAte1000 { get; set; } = 1.70m;
    public decimal FatorPorteAte3000 { get; set; } = 1.35m;
    public decimal FatorPorteAcima3000 { get; set; } = 1.00m;
    public decimal TetoDenominadorV1 { get; set; } = 0.90m;

    // Presets de Margem
    public decimal MargemDesespero { get; set; } = 0.08m;
    public decimal MargemMinimo { get; set; } = 0.13m;
    public decimal MargemPadrao { get; set; } = 0.18m;
    public decimal MargemDesejavel { get; set; } = 0.25m;
    public decimal MargemAlta { get; set; } = 0.30m;
    public decimal MargemExcelente { get; set; } = 0.35m;
    public decimal MargemTop { get; set; } = 0.40m;

    // Trimestres
    public decimal Trimestre1 { get; set; } = 0m;
    public decimal Trimestre2 { get; set; } = 0.01m;
    public decimal Trimestre3 { get; set; } = 0.015m;
    public decimal Trimestre4 { get; set; } = 0.01m;

    // Tipo de Serviço
    public decimal AdicPremium { get; set; } = 0.25m;
    public decimal AdicPadrao { get; set; } = 0m;
    public decimal AdicLowCost { get; set; } = -0.05m;

    // Prazo de Pagamento
    public decimal PrazoAte30 { get; set; } = 0m;
    public decimal PrazoAte60 { get; set; } = 0.005m;
    public decimal PrazoAte90 { get; set; } = 0.01m;
    public decimal PrazoMais120 { get; set; } = 0.015m;

    // Pisos Mínimos e Regras Comerciais
    public decimal PisoInv { get; set; } = 3.25m;
    public decimal PisoCtb { get; set; } = 0.95m;
    public decimal PisoInvCtb { get; set; } = 4.20m;
    public decimal PisoAval { get; set; } = 3.20m;
    public int MinimoItensContabil { get; set; } = 1000;
    public int LimiarConsultoriaItens { get; set; } = 3000;

    // Receita Padrão da Equipe
    public int AuxiliaresPorSupervisor { get; set; } = 4;
    public decimal PctCampoPleno { get; set; } = 0.50m;
    public decimal PctCampoJunior { get; set; } = 0.50m;
    public decimal HorasGerenteInvRemoto { get; set; } = 4m;
    public decimal HorasCoordInvRemoto { get; set; } = 4m;
    public decimal PctCtbSenior { get; set; } = 0.15m;
    public decimal PctCtbPleno { get; set; } = 0.40m;
    public decimal PctCtbJunior { get; set; } = 0.37m;
    public decimal PctCtbGestao { get; set; } = 0.08m;
    public decimal PctAvalEngenheiro { get; set; } = 0.23m;
    public decimal PctAvalAuxiliar { get; set; } = 0.77m;

    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

public class ItemCatalogoPlaca
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Fornecedor { get; set; } = "";
    public string Unidade { get; set; } = "Un";
    public int QtdMinima { get; set; } = 500;
    public decimal PrecoMinimo { get; set; }
    public decimal PrecoSugerido { get; set; }
    public bool Ativo { get; set; } = true;
}

public class ItemCatalogoCivil
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nome { get; set; } = "";
    public string Categoria { get; set; } = "";
    public decimal ValorCompleta { get; set; }
    public decimal ValorSomenteVu { get; set; }
    public decimal ValorSeguros { get; set; }
    public decimal AcrescimoDistanciaPct { get; set; } = 0.20m;
    public bool Ativo { get; set; } = true;
}
