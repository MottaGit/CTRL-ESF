using Esf.Api.Common;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Esf.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;
    private readonly ICurrentUser _currentUser;

    public AuthController(AuthService auth, ICurrentUser currentUser)
    {
        _auth = auth;
        _currentUser = currentUser;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthService.RateLimitPolicy)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
        => Ok(await _auth.LoginAsync(request));

    /// <summary>O que a tela de login oferece alem de e-mail e senha.</summary>
    [HttpGet("options")]
    [AllowAnonymous]
    public ActionResult<LoginOptionsDto> LoginOptions([FromServices] IOptions<GoogleLoginOptions> google)
        => Ok(new LoginOptionsDto(google.Value.Enabled ? google.Value.ClientId : null));

    /// <summary>Entra com a conta Google de quem ja tem acesso (o e-mail e o mesmo do cadastro).</summary>
    [HttpPost("google")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthService.RateLimitPolicy)]
    public async Task<ActionResult<LoginResponse>> LoginWithGoogle(GoogleLoginRequest request)
        => Ok(await _auth.LoginWithGoogleAsync(request.Credential));

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me()
        => Ok(await _auth.MeAsync(_currentUser.RequireId()));

    /// <summary>Aceite da politica de privacidade e dos termos de uso (pedido no primeiro acesso).</summary>
    [HttpPost("accept-terms")]
    [Authorize]
    public async Task<ActionResult<UserDto>> AcceptTerms()
        => Ok(await _auth.AcceptTermsAsync(_currentUser.RequireId()));

    /// <summary>Troca a senha: as sessoes dos outros aparelhos acabam e a resposta traz o login novo deste.</summary>
    [HttpPost("change-password")]
    [Authorize]
    public async Task<ActionResult<LoginResponse>> ChangePassword(ChangePasswordRequest request)
        => Ok(await _auth.ChangePasswordAsync(_currentUser.RequireId(), request));
}
