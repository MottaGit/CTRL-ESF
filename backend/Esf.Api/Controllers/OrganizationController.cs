using Esf.Api.Common;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Esf.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/organization")]
public class OrganizationController : ControllerBase
{
    private readonly OrganizationService _organization;

    public OrganizationController(OrganizationService organization) => _organization = organization;

    /// <summary>Dados institucionais do nucleo de quem esta logado.</summary>
    [HttpGet]
    public async Task<ActionResult<OrganizationDto>> Get() => Ok(await _organization.GetAsync());

    /// <summary>Nome, CNPJ e e-mail de cada nucleo (sem login): quem responde pelos dados, na politica de privacidade.</summary>
    [HttpGet("contacts")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.PublicPages)]
    public async Task<ActionResult<List<OrganizationContactDto>>> Contacts() => Ok(await _organization.ListContactsAsync());

    [HttpPut]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<OrganizationDto>> Update(SaveOrganizationRequest request)
        => Ok(await _organization.UpdateAsync(request));

    [HttpPost("logo")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<OrganizationDto>> UploadLogo(IFormFile file)
        => Ok(await _organization.UpdateLogoAsync(file));

    /// <summary>Imagem da assinatura de quem assina pela organizacao, usada nos certificados (privada).</summary>
    [HttpPost("signature")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<OrganizationDto>> UploadSignature(IFormFile file)
        => Ok(await _organization.UpdateSignatureAsync(file));

    [HttpDelete("signature")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<OrganizationDto>> RemoveSignature()
        => Ok(await _organization.UpdateSignatureAsync(null));
}
