namespace CalculoDespesas.Domain.Viagem;

public class ParametrosViagemV2
{
    public int Id { get; set; } = 1;
    public string BaseCidade { get; set; } = "São Paulo";
    public string BaseUf { get; set; } = "SP";
    public double BaseLat { get; set; } = -23.6455;
    public double BaseLon { get; set; } = -46.6436;

    public int PassageirosPorCarro { get; set; } = 5;
    public int RaioBateVoltaKm { get; set; } = 120;
    public int RaioCarroBaseKm { get; set; } = 400;
    public int RaioPoloKm { get; set; } = 40;

    public decimal AlimentacaoBateVolta { get; set; } = 45m;
    public decimal AlimentacaoPernoite { get; set; } = 100m;
    public decimal CustoKmTaxaUnica { get; set; } = 0.95m; // Combustível + pedágio
    public decimal LocomocaoDiariaSemCarro { get; set; } = 30m; // Cobrada apenas sem carro alugado
    public decimal TarifaOnibusKm { get; set; } = 0.25m;
    public decimal PercentualOutros { get; set; } = 0.10m;
    public decimal HorasTrocaLocal { get; set; } = 1m;
    public decimal CustoTrocaLocalSemCarro { get; set; } = 25m;

    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}
