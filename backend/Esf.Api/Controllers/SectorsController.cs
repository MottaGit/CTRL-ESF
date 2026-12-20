using Esf.Api.Common;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esf.Api.Controllers;

/// <summary>Setores do nucleo. Todos veem; criar, renomear, trocar a cor e excluir e da coordenacao.</summary>
[ApiController]
[Authorize]
[Route("api/sectors")]
public class SectorsController : ControllerBase
{
    private readonly SectorService _sectors;

    public SectorsController(SectorService sectors) => _sectors = sectors;

    [HttpGet]
    public async Task<ActionResult<List<SectorListItemDto>>> List() => Ok(await _sectors.ListAsync());

    [HttpPost]
    [Authorize(Policy = Policies.ManageProjects)]
    public async Task<ActionResult<SectorListItemDto>> Create(SaveSectorRequest request)
    {
        var sector = await _sectors.CreateAsync(request);
        return Created($"/api/sectors/{sector.Id}", sector);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageProjects)]
    public async Task<ActionResult<SectorListItemDto>> Update(Guid id, SaveSectorRequest request) =>
        Ok(await _sectors.UpdateAsync(id, request));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageProjects)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _sectors.DeleteAsync(id);
        return NoContent();
    }
}
