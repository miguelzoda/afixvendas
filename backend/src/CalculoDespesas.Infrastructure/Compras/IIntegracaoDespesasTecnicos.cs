using CalculoDespesas.Domain.Compras;

namespace CalculoDespesas.Infrastructure.Compras;

public interface IIntegracaoDespesasTecnicos
{
    bool Configurada { get; }
    Task<(bool Ok, string Mensagem)> TestarConexaoAsync(CancellationToken ct);
    Task<List<DespesaTecnicoExternaDto>> BuscarPorProjetoAsync(string codigoProjeto, CancellationToken ct);
}
