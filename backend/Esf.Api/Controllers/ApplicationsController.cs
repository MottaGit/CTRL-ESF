using Esf.Api.Common;
using Esf.Api.Domain;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esf.Api.Controllers;

/// <summary>Candidaturas de voluntarios do nucleo: so administrador ou quem tem a permissao de recrutamento.</summary>
[ApiController]
[Authorize(Policy = Policies.Recruitment)]
[Route("api/applications")]
public class ApplicationsController : ControllerBase
{
    private readonly ApplicationService _applications;

    public ApplicationsController(ApplicationService applications) => _applications = applications;

    [HttpGet]
    public async Task<ActionResult<List<ApplicationListItemDto>>> List([FromQuery] ApplicationStage? stage, [FromQuery] string? search)
        => Ok(await _applications.ListAsync(stage, search));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApplicationDetailDto>> Get(Guid id) => Ok(await _applications.GetAsync(id));

    /// <summary>Muda a etapa (menos aprovar), marca a conversa e deixa um recado para a pessoa.</summary>
    [HttpPost("{id:guid}/stage")]
    public async Task<ActionResult<ApplicationDetailDto>> ChangeStage(Guid id, ChangeApplicationStageRequest request)
        => Ok(await _applications.ChangeStageAsync(id, request));

    /// <summary>Aprova e cria o voluntario (ou reativa o que tem o mesmo e-mail).</summary>
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ApproveApplicationResultDto>> Approve(Guid id, ApproveApplicationRequest request)
        => Ok(await _applications.ApproveAsync(id, request));

    /// <summary>Link de inscricao do nucleo (ligado ou pausado) e quantas inscricoes novas ha.</summary>
    [HttpGet("form")]
    public async Task<ActionResult<ApplicationFormSettingsDto>> Form() => Ok(await _applications.GetFormSettingsAsync());

    [HttpPut("form")]
    public async Task<ActionResult<ApplicationFormSettingsDto>> UpdateForm(UpdateApplicationFormRequest request)
        => Ok(await _applications.UpdateFormSettingsAsync(request));

    /// <summary>Troca o codigo do link (o antigo para de funcionar).</summary>
    [HttpPost("form/new-link")]
    public async Task<ActionResult<ApplicationFormSettingsDto>> NewFormLink() => Ok(await _applications.NewFormLinkAsync());
}
