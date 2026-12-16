using CalculoDespesas.Domain;
using CalculoDespesas.Domain.Geo;
using CalculoDespesas.Infrastructure.Localidade;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalculoDespesas.Api.Controllers;

public record MunicipioBuscaDto(
    int Ibge,
    string Nome,
    string Uf,
    double Lat,
    double Lon,
    bool Capital,
    string AeroportoIata,
    string AeroportoNome,
    decimal KmAeroporto);

[ApiController]
[Authorize(Roles = "Admin,Comercial,Compras")]
[Route("api/v1/localidades")]
public class LocalidadesController(LocalidadeService servico) : ControllerBase
{
    [HttpGet("ufs")]
    public IReadOnlyList<InfoUf> Ufs() => Localidades.Ufs;

    [HttpGet("ufs/{uf}/municipios")]
    public Task<List<string>> Municipios(string uf, CancellationToken ct) => servico.MunicipiosAsync(uf, ct);

    [HttpGet("buscar")]
    public List<MunicipioBuscaDto> Buscar([FromQuery] string? termo, [FromQuery] string? uf, [FromQuery] int limite = 20)
    {
        return BaseIbgeOffline.Pesquisar(termo, uf, limite)
            .Select(m =>
            {
                var aero = CatalogoAeroportosBrasil.MaisProximo(m.Lat, m.Lon);
                return new MunicipioBuscaDto(
                    m.Ibge, m.Nome, m.Uf, m.Lat, m.Lon, m.Cap,
                    aero.Aeroporto.Iata, aero.Aeroporto.Nome, aero.KmEstradaEstimado);
            })
            .ToList();
    }

    [HttpGet("cep/{cep}")]
    public async Task<ActionResult<EnderecoCep>> Cep(string cep, CancellationToken ct) =>
        await servico.BuscarCepAsync(cep, ct) is { } e ? e : NotFound(new { erro = "CEP não encontrado." });

    [HttpGet("classificar")]
    public object Classificar([FromQuery] string uf, [FromQuery] string cidade) =>
        new { classificacao = Localidades.Classificar(uf, cidade) };
}
