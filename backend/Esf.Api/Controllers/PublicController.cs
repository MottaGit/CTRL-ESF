using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Esf.Api.Controllers;

/// <summary>Paginas publicas (sem login), abertas por um link que a coordenacao liga e desliga.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/public")]
public class PublicController : ControllerBase
{
    private readonly PublicProgramService _programs;
    private readonly ApplicationService _applications;

    public PublicController(PublicProgramService programs, ApplicationService applications)
    {
        _programs = programs;
        _applications = applications;
    }

    /// <summary>Pagina publica de um programa, pelo codigo do link.</summary>
    [HttpGet("programs/{token}")]
    [EnableRateLimiting(PublicProgramService.RateLimitPolicy)]
    public async Task<ActionResult<PublicProgramDto>> Program(string token) => Ok(await _programs.GetAsync(token));

    /// <summary>Formulario de inscricao de voluntarios do nucleo, pelo codigo do link.</summary>
    [HttpGet("applications/form/{token}")]
    [EnableRateLimiting(PublicProgramService.RateLimitPolicy)]
    public async Task<ActionResult<ApplicationFormDto>> ApplicationForm(string token) => Ok(await _applications.GetFormAsync(token));

    /// <summary>Envia a inscricao. Devolve o codigo e o segredo do link de acompanhamento.</summary>
    [HttpPost("applications/form/{token}")]
    [EnableRateLimiting(ApplicationService.SubmitRateLimitPolicy)]
    public async Task<ActionResult<ApplicationCreatedDto>> SubmitApplication(string token, SubmitApplicationRequest request)
        => Ok(await _applications.SubmitAsync(token, request));

    /// <summary>Acompanhamento da candidatura, pelo segredo do link da propria pessoa.</summary>
    [HttpGet("applications/status/{secret}")]
    [EnableRateLimiting(PublicProgramService.RateLimitPolicy)]
    public async Task<ActionResult<ApplicationStatusDto>> ApplicationStatus(string secret)
        => Ok(await _applications.GetStatusAsync(secret));

    [HttpPut("applications/status/{secret}/contact")]
    [EnableRateLimiting(ApplicationService.SubmitRateLimitPolicy)]
    public async Task<ActionResult<ApplicationStatusDto>> UpdateApplicationContact(string secret, UpdateApplicationContactRequest request)
        => Ok(await _applications.UpdateContactAsync(secret, request));

    [HttpPost("applications/status/{secret}/withdraw")]
    [EnableRateLimiting(ApplicationService.SubmitRateLimitPolicy)]
    public async Task<ActionResult<ApplicationStatusDto>> WithdrawApplication(string secret)
        => Ok(await _applications.WithdrawAsync(secret));
}
