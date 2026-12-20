using Esf.Api.Common;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esf.Api.Controllers;

/// <summary>
/// Etiquetas do nucleo. Qualquer pessoa do nucleo ve e cria (direto no campo da tarefa ou do projeto); renomear,
/// trocar a cor e excluir e da coordenacao (Configuracoes > Etiquetas).
/// </summary>
[ApiController]
[Authorize]
[Route("api/tags")]
public class TagsController : ControllerBase
{
    private readonly TagService _tags;

    public TagsController(TagService tags) => _tags = tags;

    [HttpGet]
    public async Task<ActionResult<List<TagListItemDto>>> List() => Ok(await _tags.ListAsync());

    [HttpPost]
    public async Task<ActionResult<TagListItemDto>> Create(SaveTagRequest request)
    {
        var tag = await _tags.CreateAsync(request);
        return Created($"/api/tags/{tag.Id}", tag);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageProjects)]
    public async Task<ActionResult<TagListItemDto>> Update(Guid id, SaveTagRequest request) =>
        Ok(await _tags.UpdateAsync(id, request));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageProjects)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _tags.DeleteAsync(id);
        return NoContent();
    }
}
