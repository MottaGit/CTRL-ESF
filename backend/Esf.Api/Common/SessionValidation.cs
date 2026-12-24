using System.Security.Claims;
using Esf.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Common;

/// <summary>
/// Confere a sessao da tela (JWT) no banco a cada pedido: desativar ou excluir o acesso, trocar a senha e mudar o
/// perfil valem na hora, sem esperar as 12 h do token. O token so diz quem e a pessoa e a versao da sessao
/// (User.SessionVersion); perfil, nucleo e permissoes sao os de agora.
/// </summary>
public static class SessionValidation
{
    /// <summary>Quem esta pedindo, com as claims de agora. Null: a sessao nao vale mais (a tela pede para entrar de novo).</summary>
    public static async Task<ClaimsPrincipal?> ValidateAsync(EsfDbContext db, ClaimsPrincipal? token)
    {
        if (!Guid.TryParse(token?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)) return null;
        // Token de antes desta conferencia: sem a claim, vale como a versao 0 (ninguem perde a sessao na atualizacao).
        if (!int.TryParse(token!.FindFirst(CurrentUser.SessionClaim)?.Value ?? "0", out var version)) return null;

        // Ainda nao ha nucleo (e este usuario que diz qual e): mesma excecao do login.
        var user = await db.Users.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null || !user.IsActive || user.SessionVersion != version) return null;
        // Sem nucleo so a conta da gestao nacional.
        if (user.OrganizationId is null && !user.IsNational) return null;

        return new ClaimsPrincipal(new ClaimsIdentity(JwtTokenService.ClaimsOf(user), "Sessao"));
    }
}
