using CalculoDespesas.Domain;
using CalculoDespesas.Infrastructure.Localidade;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CalculoDespesas.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Comercial")]
[Route("api/v1/localidades")]
public class LocalidadesController(LocalidadeService servico) : ControllerBase
{
    [HttpGet("ufs")]
    public IReadOnlyList<InfoUf> Ufs() => Localidades.Ufs;

    [HttpGet("ufs/{uf}/municipios")]
    public Task<List<string>> Municipios(string uf, CancellationToken ct) => servico.MunicipiosAsync(uf, ct);

    [HttpGet("cep/{cep}")]
    public async Task<ActionResult<EnderecoCep>> Cep(string cep, CancellationToken ct) =>
        await servico.BuscarCepAsync(cep, ct) is { } e ? e : NotFound(new { erro = "CEP não encontrado." });

    [HttpGet("classificar")]
    public object Classificar([FromQuery] string uf, [FromQuery] string cidade) =>
        new { classificacao = Localidades.Classificar(uf, cidade) };
}
