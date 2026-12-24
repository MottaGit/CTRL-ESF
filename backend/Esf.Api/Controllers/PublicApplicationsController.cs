using Esf.Api.Common;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Esf.Api.Controllers;

/// <summary>Inscricao de voluntarios (sem login): o formulario do nucleo e o acompanhamento da propria candidatura.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/public/applications")]
[Tags("Public")]
public class PublicApplicationsController : ControllerBase
{
    private readonly ApplicationService _applications;

    public PublicApplicationsController(ApplicationService applications) => _applications = applications;

    /// <summary>Formulario de inscricao de voluntarios do nucleo, pelo codigo do link.</summary>
    [HttpGet("form/{token}")]
    [EnableRateLimiting(RateLimits.PublicPages)]
    public async Task<ActionResult<ApplicationFormDto>> ApplicationForm(string token) => Ok(await _applications.GetFormAsync(token));

    /// <summary>Envia a inscricao. Devolve o codigo e o segredo do link de acompanhamento.</summary>
    [HttpPost("form/{token}")]
    [EnableRateLimiting(ApplicationService.SubmitRateLimitPolicy)]
    public async Task<ActionResult<ApplicationCreatedDto>> SubmitApplication(string token, SubmitApplicationRequest request)
        => Ok(await _applications.SubmitAsync(token, request));

    /// <summary>Acompanhamento da candidatura, pelo segredo do link da propria pessoa.</summary>
    [HttpGet("status/{secret}")]
    [EnableRateLimiting(RateLimits.PublicPages)]
    public async Task<ActionResult<ApplicationStatusDto>> ApplicationStatus(string secret)
        => Ok(await _applications.GetStatusAsync(secret));

    [HttpPut("status/{secret}/contact")]
    [EnableRateLimiting(ApplicationService.SubmitRateLimitPolicy)]
    public async Task<ActionResult<ApplicationStatusDto>> UpdateApplicationContact(string secret, UpdateApplicationContactRequest request)
        => Ok(await _applications.UpdateContactAsync(secret, request));

    [HttpPost("status/{secret}/withdraw")]
    [EnableRateLimiting(ApplicationService.SubmitRateLimitPolicy)]
    public async Task<ActionResult<ApplicationStatusDto>> WithdrawApplication(string secret)
        => Ok(await _applications.WithdrawAsync(secret));
}
