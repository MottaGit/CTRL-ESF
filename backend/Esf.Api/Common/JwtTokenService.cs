using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Esf.Api.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Esf.Api.Common;

public class JwtTokenService
{
    private readonly JwtOptions _options;

    public JwtTokenService(IOptions<JwtOptions> options) => _options = options.Value;

    public (string Token, DateTime ExpiresAt) Create(User user)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(_options.ExpiresMinutes);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key));
        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: ClaimsOf(user),
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    /// <summary>Quem a pessoa e, no token e a cada pedido (SessionValidation refaz com o que o banco diz agora).</summary>
    public static List<Claim> ClaimsOf(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(CurrentUser.SessionClaim, user.SessionVersion.ToString())
        };
        // Nucleo do acesso: e por ele que as consultas filtram os dados (ver EsfDbContext).
        if (user.OrganizationId.HasValue)
            claims.Add(new Claim(CurrentUser.OrganizationClaim, user.OrganizationId.Value.ToString()));
        if (user.IsNational)
            claims.Add(new Claim(CurrentUser.NationalClaim, "1"));
        if (user.CanRecruit && user.OrganizationId.HasValue)
            claims.Add(new Claim(CurrentUser.RecruitmentClaim, "1"));
        return claims;
    }
}
