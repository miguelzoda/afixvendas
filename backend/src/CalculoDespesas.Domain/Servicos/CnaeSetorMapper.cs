namespace CalculoDespesas.Domain.Servicos;

public record SetorClassificado(int SetorId, string SetorNome, bool PorCnae);

/// <summary>
/// Mapeia o código CNAE principal (Receita Federal / BrasilAPI) para um dos 8 setores oficiais da Afixcode.
/// </summary>
public static class CnaeSetorMapper
{
    public static readonly IReadOnlyDictionary<int, string> Setores = new Dictionary<int, string>
    {
        [1] = "Educação (Universidades, Escolas)",
        [2] = "Instituições Financeiras",
        [3] = "Outras Empresas de Serviços",
        [4] = "Varejistas / Comércio",
        [5] = "Saúde (Hospitais e Laboratórios)",
        [6] = "Indústrias",
        [7] = "Órgãos Públicos",
        [8] = "Energia e Infraestrutura",
    };

    public static string NomeSetor(int setorId) =>
        Setores.TryGetValue(setorId, out var nome) ? nome : Setores[3];

    public static SetorClassificado Classificar(string? cnaeCodigo)
    {
        if (string.IsNullOrWhiteSpace(cnaeCodigo))
            return new(3, Setores[3], false);

        var digitos = new string(cnaeCodigo.Where(char.IsDigit).ToArray());
        if (digitos.Length < 2 || !int.TryParse(digitos[..2], out var divisao))
            return new(3, Setores[3], false);

        int setorId = divisao switch
        {
            85 => 1,
            64 or 65 or 66 => 2,
            45 or 46 or 47 => 4,
            86 or 87 or 88 => 5,
            (>= 5 and <= 33) or 41 or 43 => 6,
            84 => 7,
            35 or 36 or 37 or 38 or 39 or 42 => 8,
            _ => 3,
        };

        return new(setorId, Setores[setorId], true);
    }
}
