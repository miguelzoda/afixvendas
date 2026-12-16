using System.Data;
using CalculoDespesas.Domain.Compras;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CalculoDespesas.Infrastructure.Compras;

/// <summary>
/// Adaptador estritamente SOMENTE-LEITURA para as tabelas legadas TBLDES001 (relatórios),
/// TBLDES010 (despesas + KM CDDESPESA=6) e TBLDES007 (tipos) do banco afixotk001.
/// Nunca executa INSERT, UPDATE ou DELETE no ERP.
/// </summary>
public class AfixDespesasSqlReader(
    IConfiguration config,
    ILogger<AfixDespesasSqlReader> log) : IIntegracaoDespesasTecnicos
{
    private string? ConnectionString => config.GetConnectionString("AfixDespesasReadOnly") is { Length: > 0 } cs
        ? cs.Trim()
        : null;

    public bool Configurada => !string.IsNullOrWhiteSpace(ConnectionString);

    private SqlConnection CriarConexaoReadOnly()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
            throw new InvalidOperationException("ConnectionStrings:AfixDespesasReadOnly não configurada.");

        var builder = new SqlConnectionStringBuilder(ConnectionString)
        {
            ApplicationIntent = ApplicationIntent.ReadOnly,
            ConnectTimeout = 8,
        };
        return new SqlConnection(builder.ConnectionString);
    }

    public async Task<(bool Ok, string Mensagem)> TestarConexaoAsync(CancellationToken ct)
    {
        if (!Configurada)
            return (false, "Conexão ConnectionStrings:AfixDespesasReadOnly não configurada.");

        try
        {
            await using var conn = CriarConexaoReadOnly();
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM TBLDES007 WITH (NOLOCK)";
            cmd.CommandTimeout = 8;
            var res = await cmd.ExecuteScalarAsync(ct);
            return (true, $"Conexão somente-leitura OK com afixotk001 (TBLDES007: {res} tipo(s)).");
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Falha ao testar conexão somente-leitura com AFIX Despesas (afixotk001).");
            return (false, $"Falha na leitura do afixotk001: {ex.Message}");
        }
    }

    public async Task<List<DespesaTecnicoExternaDto>> BuscarPorProjetoAsync(string codigoProjeto, CancellationToken ct)
    {
        if (!Configurada || string.IsNullOrWhiteSpace(codigoProjeto))
            return [];

        var codigo = codigoProjeto.Trim();
        var lista = new List<DespesaTecnicoExternaDto>();

        await using var conn = CriarConexaoReadOnly();
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandTimeout = 15;
        cmd.CommandText = """
            SELECT TOP 500
                CAST(d.CDRELAT AS NVARCHAR(40)) + '-' + CAST(COALESCE(d.SQITEM, d.ID, ROW_NUMBER() OVER (ORDER BY d.DTDESPESA)) AS NVARCHAR(40)) AS IdExterno,
                COALESCE(d.DTDESPESA, r.DTINICIO, GETUTCDATE()) AS DataDespesa,
                TRY_CAST(d.CDDESPESA AS INT) AS CodigoDespesa,
                COALESCE(t.DSDESPESA, 'Despesa App') AS TipoDescricao,
                COALESCE(NULLIF(LTRIM(RTRIM(d.DSOBS)), ''), t.DSDESPESA, 'Despesa App Técnicos') AS Descricao,
                CAST(COALESCE(d.VLDESPESA, 0) AS DECIMAL(18,2)) AS Valor,
                CAST(r.CDFUNC AS NVARCHAR(60)) AS Funcionario,
                CAST(r.CDRELAT AS NVARCHAR(40)) AS NumeroRelatorio
            FROM TBLDES010 d WITH (NOLOCK)
            INNER JOIN TBLDES001 r WITH (NOLOCK) ON r.CDRELAT = d.CDRELAT
            LEFT JOIN TBLDES007 t WITH (NOLOCK) ON t.CDDESPESA = d.CDDESPESA
            WHERE (r.CDPROJETO = @codigo OR r.NMPROJETO LIKE @codigoLike OR r.DSRELAT LIKE @codigoLike)
              AND COALESCE(d.VLDESPESA, 0) > 0
            ORDER BY d.DTDESPESA DESC;
            """;

        var p1 = cmd.CreateParameter();
        p1.ParameterName = "@codigo";
        p1.DbType = DbType.String;
        p1.Value = codigo;
        cmd.Parameters.Add(p1);

        var p2 = cmd.CreateParameter();
        p2.ParameterName = "@codigoLike";
        p2.DbType = DbType.String;
        p2.Value = $"%{codigo}%";
        cmd.Parameters.Add(p2);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var idExt = reader.IsDBNull(0) ? Guid.NewGuid().ToString("N") : reader.GetString(0);
            var dt = reader.IsDBNull(1) ? DateTime.UtcNow : reader.GetDateTime(1);
            int? codDesp = reader.IsDBNull(2) ? null : reader.GetInt32(2);
            var tipo = reader.IsDBNull(3) ? "Despesa App" : reader.GetString(3);
            var desc = reader.IsDBNull(4) ? tipo : reader.GetString(4);
            var val = reader.IsDBNull(5) ? 0m : reader.GetDecimal(5);
            var func = reader.IsDBNull(6) ? null : reader.GetString(6);
            var rel = reader.IsDBNull(7) ? null : reader.GetString(7);

            lista.Add(new DespesaTecnicoExternaDto(idExt, dt, codDesp, tipo, desc, val, func, rel));
        }

        return lista;
    }
}
