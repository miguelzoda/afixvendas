namespace CalculoDespesas.Domain.Ia;

public record ResultadoSanidadePrecos(
    decimal? HotelValido,
    decimal? AereoValido,
    decimal? CarroValido,
    List<string> Alertas);

/// <summary>
/// Trava de sanidade para cotações retornadas pela IA: rejeita outliers extremos
/// comparando contra a referência regional (0,35x a 3,0x) e limites absolutos seguros.
/// </summary>
public static class SanidadePrecosViagem
{
    private const decimal FatorMin = 0.35m;
    private const decimal FatorMax = 3.00m;

    private const decimal HotelMinAbs = 90m;
    private const decimal HotelMaxAbs = 1800m;

    private const decimal AereoMinAbs = 250m;
    private const decimal AereoMaxAbs = 7500m;

    private const decimal CarroMinAbs = 70m;
    private const decimal CarroMaxAbs = 950m;

    public static ResultadoSanidadePrecos Validar(
        decimal? hotelIa,
        decimal? aereoIa,
        decimal? carroIa,
        ParametroRegional referencia)
    {
        var alertas = new List<string>();

        var hotel = ValidarItem(
            "Hospedagem (duplo)",
            hotelIa,
            referencia.HospedagemDiariaDuplo,
            HotelMinAbs,
            HotelMaxAbs,
            alertas);

        var aereo = ValidarItem(
            "Passagem aérea",
            aereoIa,
            referencia.PassagemAerea,
            AereoMinAbs,
            AereoMaxAbs,
            alertas);

        var carro = ValidarItem(
            "Locação de carro",
            carroIa,
            referencia.LocacaoCarroDiaria,
            CarroMinAbs,
            CarroMaxAbs,
            alertas);

        return new ResultadoSanidadePrecos(hotel, aereo, carro, alertas);
    }

    private static decimal? ValidarItem(
        string nome,
        decimal? valorIa,
        decimal valorRef,
        decimal minAbs,
        decimal maxAbs,
        List<string> alertas)
    {
        if (!valorIa.HasValue) return null;

        var v = Math.Round(valorIa.Value, 2, MidpointRounding.AwayFromZero);
        if (v <= 0m)
        {
            alertas.Add($"{nome}: valor inválido ({v:C2}) retornado pela IA; mantida a tabela regional ({valorRef:C2}).");
            return null;
        }

        decimal minSeguro = valorRef > 0m ? Math.Max(minAbs, Math.Round(valorRef * FatorMin, 2)) : minAbs;
        decimal maxSeguro = valorRef > 0m ? Math.Min(maxAbs, Math.Round(valorRef * FatorMax, 2)) : maxAbs;

        if (minSeguro > maxSeguro)
        {
            minSeguro = minAbs;
            maxSeguro = maxAbs;
        }

        if (v < minSeguro || v > maxSeguro)
        {
            alertas.Add(
                $"{nome}: valor R$ {v:N2} fora da faixa segura [R$ {minSeguro:N2} .. R$ {maxSeguro:N2}] " +
                $"(ref. regional R$ {valorRef:N2}); mantida a tabela regional.");
            return null;
        }

        return v;
    }
}
