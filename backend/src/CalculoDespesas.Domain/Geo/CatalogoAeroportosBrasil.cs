namespace CalculoDespesas.Domain.Geo;

public record AeroportoBrasil(string Iata, string Nome, string Cidade, string Uf, double Lat, double Lon);

public record AeroportoProximoResultado(AeroportoBrasil Aeroporto, decimal KmEstradaEstimado);

/// <summary>
/// Catálogo offline de aeroportos comerciais brasileiros (27 capitais + principais hubs do interior).
/// </summary>
public static class CatalogoAeroportosBrasil
{
    public static readonly Coordenada SedeAfixcode = new(-23.6455, -46.6436); // Jabaquara, São Paulo/SP

    public static readonly IReadOnlyList<AeroportoBrasil> Todos =
    [
        // SP
        new("CGH", "Congonhas", "São Paulo", "SP", -23.6261, -46.6564),
        new("GRU", "Guarulhos", "Guarulhos", "SP", -23.4356, -46.4731),
        new("VCP", "Viracopos", "Campinas", "SP", -23.0074, -47.1345),
        new("RAO", "Leite Lopes", "Ribeirão Preto", "SP", -21.1364, -47.7767),
        new("SJP", "Prof. Eribelto Manoel Reino", "São José do Rio Preto", "SP", -20.8166, -49.4065),
        new("PPB", "Presidente Prudente", "Presidente Prudente", "SP", -22.1751, -51.4246),
        new("MII", "Frank Miloye Milenkovich", "Marília", "SP", -22.1969, -49.9264),
        new("SJK", "São José dos Campos", "São José dos Campos", "SP", -23.2289, -45.8711),
        new("JTC", "Bauru-Arealva", "Bauru", "SP", -22.1578, -49.0683),
        // RJ / ES / MG
        new("SDU", "Santos Dumont", "Rio de Janeiro", "RJ", -22.9105, -43.1631),
        new("GIG", "Galeão", "Rio de Janeiro", "RJ", -22.8099, -43.2506),
        new("CFB", "Cabo Frio", "Cabo Frio", "RJ", -22.9217, -42.0743),
        new("CAW", "Bartolomeu Lisandro", "Campos dos Goytacazes", "RJ", -21.6983, -41.3017),
        new("MEA", "Macaé", "Macaé", "RJ", -22.3430, -41.7660),
        new("VIX", "Eurico de Aguiar Salles", "Vitória", "ES", -20.2581, -40.2864),
        new("CNF", "Confins", "Belo Horizonte", "MG", -19.6244, -43.9719),
        new("PLU", "Pampulha", "Belo Horizonte", "MG", -19.8512, -43.9506),
        new("UDI", "Ten. Cel. Aviador César Bombonato", "Uberlândia", "MG", -18.8828, -48.2256),
        new("MOC", "Mário Ribeiro", "Montes Claros", "MG", -16.7069, -43.8189),
        new("IPN", "Vale do Aço", "Ipatinga", "MG", -19.4707, -42.4876),
        new("IZA", "Zona da Mata", "Juiz de Fora", "MG", -21.5131, -43.1731),
        new("UBA", "Mário de Almeida Franco", "Uberaba", "MG", -19.7647, -47.9661),
        new("GVR", "Cel. Altino Machado", "Governador Valadares", "MG", -18.8952, -41.9822),
        // Sul
        new("CWB", "Afonso Pena", "Curitiba", "PR", -25.5285, -49.1758),
        new("LDB", "Gov. José Richa", "Londrina", "PR", -23.3336, -51.1301),
        new("MGF", "Sílvio Name Júnior", "Maringá", "PR", -23.4794, -52.0122),
        new("IGU", "Foz do Iguaçu", "Foz do Iguaçu", "PR", -25.5961, -54.4872),
        new("CAC", "Cel. Adalberto Mendes da Silva", "Cascavel", "PR", -25.0003, -53.5008),
        new("FLN", "Hercílio Luz", "Florianópolis", "SC", -27.6703, -48.5525),
        new("NVT", "Navegantes", "Navegantes", "SC", -26.8799, -48.6514),
        new("JOI", "Lauro Carneiro de Loyola", "Joinville", "SC", -26.2245, -48.7974),
        new("XAP", "Serafin Enoss Bertaso", "Chapecó", "SC", -27.1342, -52.6566),
        new("JJG", "Humberto Ghizzo Bortoluzzi", "Jaguaruna", "SC", -28.6753, -49.0603),
        new("POA", "Salgado Filho", "Porto Alegre", "RS", -29.9944, -51.1714),
        new("CXJ", "Hugo Cantergiani", "Caxias do Sul", "RS", -29.1971, -51.1875),
        new("PFB", "Lauro Kurtz", "Passo Fundo", "RS", -28.2440, -52.3266),
        new("PET", "João Simões Lopes Neto", "Pelotas", "RS", -31.7183, -52.3277),
        new("RIA", "Santa Maria", "Santa Maria", "RS", -29.7114, -53.6882),
        new("URG", "Rubem Berta", "Uruguaiana", "RS", -29.7822, -57.0382),
        new("GEL", "Sepé Tiaraju", "Santo Ângelo", "RS", -28.2817, -54.1691),
        // Centro-Oeste
        new("BSB", "Pres. Juscelino Kubitschek", "Brasília", "DF", -15.8711, -47.9186),
        new("GYN", "Santa Genoveva", "Goiânia", "GO", -16.6320, -49.2207),
        new("CLV", "Nelson Ribeiro Guimarães", "Caldas Novas", "GO", -17.7253, -48.6075),
        new("RVD", "Gal. Leite de Castro", "Rio Verde", "GO", -17.8347, -50.9561),
        new("CGB", "Marechal Rondon", "Cuiabá", "MT", -15.6529, -56.1167),
        new("OPS", "Piloto Osvaldo Marques Dias", "Sinop", "MT", -11.8850, -55.5861),
        new("ROO", "Maestro Marinho Franco", "Rondonópolis", "MT", -16.5861, -54.7247),
        new("SMT", "Sorriso", "Sorriso", "MT", -12.4739, -55.6750),
        new("CGR", "Campo Grande", "Campo Grande", "MS", -20.4687, -54.6725),
        new("DOU", "Francisco de Matos Pereira", "Dourados", "MS", -22.2008, -54.9256),
        new("BYO", "Bonito", "Bonito", "MS", -21.2472, -56.4525),
        new("TJL", "Plínio Alarcon", "Três Lagoas", "MS", -20.7511, -51.6783),
        // Nordeste
        new("SSA", "Deputado Luís Eduardo Magalhães", "Salvador", "BA", -12.9086, -38.3225),
        new("IOS", "Jorge Amado", "Ilhéus", "BA", -14.8160, -39.0332),
        new("BPS", "Porto Seguro", "Porto Seguro", "BA", -16.4386, -39.0809),
        new("VDC", "Glauber Rocha", "Vitória da Conquista", "BA", -14.9075, -40.9161),
        new("FEC", "João Durval Carneiro", "Feira de Santana", "BA", -12.2006, -38.9064),
        new("BRA", "Barreiras", "Barreiras", "BA", -12.0789, -45.0089),
        new("LEC", "Horácio de Mattos", "Lençóis", "BA", -12.4823, -41.2770),
        new("PAV", "Paulo Afonso", "Paulo Afonso", "BA", -9.4009, -38.2506),
        new("AJU", "Santa Maria", "Aracaju", "SE", -10.9840, -37.0703),
        new("MCZ", "Zumbi dos Palmares", "Maceió", "AL", -9.5108, -35.7917),
        new("REC", "Guararapes", "Recife", "PE", -8.1264, -34.9236),
        new("PNZ", "Senador Nilo Coelho", "Petrolina", "PE", -9.3624, -40.5691),
        new("FEN", "Fernando de Noronha", "Fernando de Noronha", "PE", -3.8549, -32.4233),
        new("JPA", "Pres. Castro Pinto", "João Pessoa", "PB", -7.1458, -34.9486),
        new("CPV", "Pres. João Suassuna", "Campina Grande", "PB", -7.2699, -35.8964),
        new("NAT", "Aluízio Alves", "Natal", "RN", -5.7681, -35.3761),
        new("FOR", "Pinto Martins", "Fortaleza", "CE", -3.7763, -38.5326),
        new("JDO", "Orlando Bezerra de Menezes", "Juazeiro do Norte", "CE", -7.2190, -39.2701),
        new("THE", "Senador Petrônio Portella", "Teresina", "PI", -5.0599, -42.8235),
        new("SLZ", "Marechal Cunha Machado", "São Luís", "MA", -2.5854, -44.2341),
        new("IMP", "Pref. Renato Moreira", "Imperatriz", "MA", -5.5313, -47.4600),
        // Norte
        new("BEL", "Val-de-Cans", "Belém", "PA", -1.3793, -48.4763),
        new("STM", "Maestro Wilson Fonseca", "Santarém", "PA", -2.4247, -54.7858),
        new("MAB", "João Correa da Rocha", "Marabá", "PA", -5.3686, -49.1380),
        new("CKS", "Carajás", "Parauapebas", "PA", -6.1178, -50.0033),
        new("ATM", "Altamira", "Altamira", "PA", -3.2539, -52.2540),
        new("PMW", "Brigadeiro Lysias Rodrigues", "Palmas", "TO", -10.2915, -48.3570),
        new("AUX", "Araguaína", "Araguaína", "TO", -7.2279, -48.2405),
        new("MCP", "Alberto Alcolumbre", "Macapá", "AP", 0.0507, -51.0722),
        new("MAO", "Eduardo Gomes", "Manaus", "AM", -3.0386, -60.0497),
        new("TFF", "Tefé", "Tefé", "AM", -3.3829, -64.7241),
        new("PIN", "Júlio Belém", "Parintins", "AM", -2.6736, -56.7772),
        new("PVH", "Gov. Jorge Teixeira de Oliveira", "Porto Velho", "RO", -8.7093, -63.9023),
        new("JPR", "José Coleto", "Ji-Paraná", "RO", -10.8708, -61.8465),
        new("OAL", "Cacoal", "Cacoal", "RO", -11.4956, -61.3869),
        new("RBR", "Plácido de Castro", "Rio Branco", "AC", -9.8692, -67.8981),
        new("CZS", "Cruzeiro do Sul", "Cruzeiro do Sul", "AC", -7.5999, -72.7695),
        new("BVB", "Atlas Brasil Cantanhede", "Boa Vista", "RR", 2.8463, -60.6901),
    ];

    public static AeroportoProximoResultado MaisProximo(double lat, double lon)
    {
        var ponto = new Coordenada(lat, lon);
        var melhor = Todos[0];
        var melhorDist = double.MaxValue;
        foreach (var aero in Todos)
        {
            var d = Logistica.LinhaReta(ponto, new Coordenada(aero.Lat, aero.Lon));
            if (d < melhorDist)
            {
                melhorDist = d;
                melhor = aero;
            }
        }
        return new(melhor, Logistica.KmEstrada(ponto, new Coordenada(melhor.Lat, melhor.Lon)));
    }
}
