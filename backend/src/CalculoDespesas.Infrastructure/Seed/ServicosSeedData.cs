using CalculoDespesas.Domain.Servicos;

namespace CalculoDespesas.Infrastructure.Seed;

/// <summary>
/// Dados iniciais oficiais extraídos de "Tabela de vendas AFIXCODE 1S2026_v3.xlsx".
/// </summary>
public static class ServicosSeedData
{
    public static List<CargoMdo> Cargos() =>
    [
        new() { Codigo = "DIR_PROJ", Nome = "Diretor de Projetos", Grupo = "Gestao", SalarioMensal = 33157.41m, HorasMes = 160m, PercentualEncargos = 0.20m },
        new() { Codigo = "GER_PROJ", Nome = "Gerente de Projetos", Grupo = "Gestao", SalarioMensal = 11000.00m, HorasMes = 160m, PercentualEncargos = 0.20m },
        new() { Codigo = "QUALIDADE", Nome = "Qualidade", Grupo = "Gestao", SalarioMensal = 3879.27m, HorasMes = 160m, PercentualEncargos = 0.80m },
        new() { Codigo = "AUX_PROJ", Nome = "Auxiliar de Projetos", Grupo = "Gestao", SalarioMensal = 3183.90m, HorasMes = 160m, PercentualEncargos = 0.80m, CustoHoraBaseOverride = 16.50m },

        new() { Codigo = "GER_INV", Nome = "Gerente de Inventário", Grupo = "Campo", SalarioMensal = 6142.00m, HorasMes = 160m, PercentualEncargos = 0.80m },
        new() { Codigo = "COORD_INV", Nome = "Coordenador de Inventário", Grupo = "Campo", SalarioMensal = 5000.00m, HorasMes = 160m, PercentualEncargos = 0.80m },
        new() { Codigo = "SUP_INV", Nome = "Supervisor de Inventário", Grupo = "Campo", SalarioMensal = 4309.81m, HorasMes = 160m, PercentualEncargos = 0.68m },
        new() { Codigo = "AUX_INV_SR", Nome = "Auxiliar de Inventário Sênior", Grupo = "Campo", SalarioMensal = 3800.00m, HorasMes = 160m, PercentualEncargos = 0.68m },
        new() { Codigo = "AUX_INV_PL", Nome = "Auxiliar de Inventário Pleno", Grupo = "Campo", SalarioMensal = 3080.31m, HorasMes = 160m, PercentualEncargos = 0.68m },
        new() { Codigo = "AUX_INV_JR", Nome = "Auxiliar de Inventário Júnior", Grupo = "Campo", SalarioMensal = 2100.00m, HorasMes = 160m, PercentualEncargos = 0.68m },

        new() { Codigo = "GER_CTB", Nome = "Gerente Contábil", Grupo = "Contabil", SalarioMensal = 9000.00m, HorasMes = 160m, PercentualEncargos = 0.20m },
        new() { Codigo = "COORD_CTB", Nome = "Coordenador Contábil", Grupo = "Contabil", SalarioMensal = 7634.72m, HorasMes = 160m, PercentualEncargos = 0.20m },
        new() { Codigo = "ANA_CTB_SR", Nome = "Analista Contábil Sênior", Grupo = "Contabil", SalarioMensal = 5834.91m, HorasMes = 160m, PercentualEncargos = 0.80m },
        new() { Codigo = "ANA_CTB_PL", Nome = "Analista Contábil Pleno", Grupo = "Contabil", SalarioMensal = 4775.85m, HorasMes = 160m, PercentualEncargos = 0.80m },
        new() { Codigo = "ANA_CTB_JR", Nome = "Analista Contábil Júnior", Grupo = "Contabil", SalarioMensal = 3683.33m, HorasMes = 160m, PercentualEncargos = 0.80m },

        new() { Codigo = "ENG_MEC", Nome = "Engenheiro Mecânico", Grupo = "Avaliacao", SalarioMensal = 13383.78m, HorasMes = 160m, PercentualEncargos = 0.80m },
        new() { Codigo = "AUX_ENG_MEC", Nome = "Aux. Eng. Mecânico", Grupo = "Avaliacao", SalarioMensal = 6201.80m, HorasMes = 160m, PercentualEncargos = 0.80m },
    ];

    public static List<ItemCatalogoPlaca> Placas() =>
    [
        new() { Codigo = "PLAQ_ALUM_GRF", Nome = "Plaqueta de Alumínio Anodizado (GRF)", Fornecedor = "GRF", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.50m, PrecoSugerido = 0.60m },
        new() { Codigo = "PLAQ_ALUM_AFIXGRAF", Nome = "Plaqueta de Alumínio Anodizado (AfixGraf)", Fornecedor = "AfixGraf", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.55m, PrecoSugerido = 0.68m },
        new() { Codigo = "PLAQ_INOX", Nome = "Plaqueta de Aço Inox", Fornecedor = "GRF / AfixGraf", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 1.60m, PrecoSugerido = 2.00m },
        new() { Codigo = "ETIQ_VINIL", Nome = "Etiqueta Vinil 46x15", Fornecedor = "GRF", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.25m, PrecoSugerido = 0.30m },
        new() { Codigo = "ETIQ_POLIESTER", Nome = "Etiqueta Poliéster Metalizado / Void 46x15", Fornecedor = "GRF", Unidade = "Un", QtdMinima = 500, PrecoMinimo = 0.45m, PrecoSugerido = 0.50m },
        new() { Codigo = "RFID_5515M", Nome = "Tag RFID 5515M (Metal)", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 100, PrecoMinimo = 4.10m, PrecoSugerido = 4.50m },
        new() { Codigo = "RFID_5020NM", Nome = "Etiqueta RFID 5020NM (Não Metal)", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 100, PrecoMinimo = 1.76m, PrecoSugerido = 1.95m },
        new() { Codigo = "RFID_5312", Nome = "Tag RFID Rígida 5312 (Metal)", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 100, PrecoMinimo = 7.70m, PrecoSugerido = 8.50m },
        new() { Codigo = "COLA_3M", Nome = "Adesivo Estrutural / Cola 3M VHB", Fornecedor = "Afixcode", Unidade = "Un", QtdMinima = 100, PrecoMinimo = 0.18m, PrecoSugerido = 0.35m },
    ];

    public static List<ItemCatalogoCivil> Civil() =>
    [
        new() { Codigo = "FAB_1", Nome = "Fábrica (1 unidade até 300 km)", Categoria = "Industrial", ValorCompleta = 3250m, ValorSomenteVu = 2600m, ValorSeguros = 4550m },
        new() { Codigo = "FAB_N", Nome = "Fábrica (acima de 1 na mesma região)", Categoria = "Industrial", ValorCompleta = 2500m, ValorSomenteVu = 2000m, ValorSeguros = 3500m },
        new() { Codigo = "CASA", Nome = "Casa Térrea", Categoria = "Residencial/Comercial", ValorCompleta = 2000m, ValorSomenteVu = 1600m, ValorSeguros = 2800m },
        new() { Codigo = "TERRENO", Nome = "Terreno", Categoria = "Terreno", ValorCompleta = 2000m, ValorSomenteVu = 1600m, ValorSeguros = 2800m },
        new() { Codigo = "PONTO_COM", Nome = "Ponto Comercial", Categoria = "Varejo", ValorCompleta = 2000m, ValorSomenteVu = 1600m, ValorSeguros = 2800m },
        new() { Codigo = "LOJA_RUA", Nome = "Loja de Rua", Categoria = "Varejo", ValorCompleta = 2000m, ValorSomenteVu = 1600m, ValorSeguros = 2800m },
        new() { Codigo = "APTO", Nome = "Apartamento", Categoria = "Residencial", ValorCompleta = 600m, ValorSomenteVu = 480m, ValorSeguros = 840m },
        new() { Codigo = "CONJ_APTO", Nome = "Conj. Aptos Prédio Com./Res.", Categoria = "Projetos Grandes", ValorCompleta = 2250m, ValorSomenteVu = 1800m, ValorSeguros = 3150m },
        new() { Codigo = "CONJ_GAR", Nome = "Conj. Garagens Prédio Com./Res.", Categoria = "Projetos Grandes", ValorCompleta = 1500m, ValorSomenteVu = 1200m, ValorSeguros = 2100m },
        new() { Codigo = "AREA_RURAL", Nome = "Área Rural / Sítio", Categoria = "Rural", ValorCompleta = 2600m, ValorSomenteVu = 2080m, ValorSeguros = 3640m },
    ];

    public static List<MatrizSetorPorte> Matrizes()
    {
        var list = new List<MatrizSetorPorte>();
        void AddSetor(int setorId, (int fis, int ctb, int aval, int rec, int san, int prazo)[] rows)
        {
            (int min, int? max, string desc)[] faixas =
            [
                (0, 1000, "De 501 até 1.000"),
                (1001, 2500, "De 1.001 até 2.500"),
                (2501, 3000, "De 2.501 até 3.000"),
                (3001, 5000, "De 3.001 até 5.000"),
                (5001, 7500, "De 5.001 até 7.500"),
                (7501, 10000, "De 7.501 até 10.000"),
                (10001, 25000, "De 10.001 até 25.000"),
                (25001, 50000, "De 25.001 até 50.000"),
                (50001, null, "Acima de 50.000"),
            ];
            for (int i = 0; i < 9; i++)
            {
                list.Add(new MatrizSetorPorte
                {
                    SetorId = setorId,
                    SetorNome = CnaeSetorMapper.NomeSetor(setorId),
                    OrdemFaixa = i + 1,
                    FaixaDescricao = faixas[i].desc,
                    ItensMin = faixas[i].min,
                    ItensMax = faixas[i].max,
                    ProdFisico = rows[i].fis,
                    ProdContabil = rows[i].ctb,
                    ProdAvaliacao = rows[i].aval,
                    ProdReconstituicao = rows[i].rec,
                    HorasSaneamento = rows[i].san,
                    PrazoDias = rows[i].prazo,
                });
            }
        }

        // 1 - Educação
        AddSetor(1, [
            (140,150,150,120,8,60), (140,200,200,150,16,60), (180,280,500,180,32,90),
            (180,280,500,180,32,90), (200,350,700,210,64,90), (200,350,700,210,64,90),
            (200,500,800,230,80,120), (200,400,900,230,80,150), (200,400,1000,230,120,180)
        ]);
        // 2 - Instituições Financeiras
        AddSetor(2, [
            (130,140,130,120,8,60), (140,200,180,150,16,60), (170,280,500,180,32,90),
            (170,280,500,180,32,90), (190,350,700,210,64,90), (190,350,700,210,64,90),
            (200,380,800,230,80,120), (200,380,900,230,80,150), (200,380,950,230,120,180)
        ]);
        // 3 - Outras Empresas de Serviços
        AddSetor(3, [
            (120,130,150,100,8,60), (150,180,200,130,16,60), (165,270,500,160,32,90),
            (165,270,500,160,32,90), (185,350,600,190,64,90), (185,350,600,190,64,90),
            (200,380,700,210,80,120), (200,380,700,210,80,150), (200,380,700,210,120,180)
        ]);
        // 4 - Varejistas / Comércio
        AddSetor(4, [
            (120,130,150,100,8,60), (140,180,200,130,16,60), (165,265,500,160,32,90),
            (165,265,500,160,32,90), (185,300,550,190,64,90), (185,300,550,190,64,90),
            (200,330,600,210,80,120), (200,330,600,210,80,150), (200,330,600,210,120,180)
        ]);
        // 5 - Saúde
        AddSetor(5, [
            (115,125,130,100,16,60), (135,175,180,130,24,60), (165,260,400,160,40,90),
            (165,260,400,160,40,90), (180,295,500,190,72,90), (180,295,500,190,72,90),
            (195,330,600,210,96,120), (200,330,600,210,96,150), (200,330,700,210,136,180)
        ]);
        // 6 - Indústrias
        AddSetor(6, [
            (100,125,130,100,24,60), (130,175,180,130,40,60), (145,260,400,160,56,90),
            (145,260,400,160,56,90), (165,310,500,190,88,90), (165,310,500,190,88,90),
            (175,325,600,210,120,120), (180,325,600,210,120,150), (180,325,700,210,160,180)
        ]);
        // 7 - Órgãos Públicos
        AddSetor(7, [
            (115,125,130,100,24,60), (135,175,180,130,40,60), (160,255,230,160,56,90),
            (160,255,230,160,56,90), (180,295,280,190,88,90), (180,295,280,190,88,90),
            (195,325,310,210,120,120), (195,325,310,210,120,150), (195,325,310,210,160,180)
        ]);
        // 8 - Energia e Infraestrutura
        AddSetor(8, [
            (115,125,130,100,24,60), (135,175,180,130,40,90), (160,255,300,160,56,90),
            (160,255,300,160,56,90), (180,295,400,190,88,120), (180,295,400,190,88,120),
            (195,325,500,210,120,120), (195,325,500,210,120,150), (200,325,600,210,160,180)
        ]);

        return list;
    }
}
