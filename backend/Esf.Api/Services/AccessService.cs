using System.Security.Cryptography;
using System.Text;
using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>
/// Acesso a plataforma por link: a administracao da acesso a um voluntario (ou gera um link novo para quem
/// esqueceu a senha), manda o link e a propria pessoa cria a senha. Ninguem define nem repassa senha de outra pessoa.
/// </summary>
public class AccessService
{
    /// <summary>Por quantos dias o link vale.</summary>
    public const int LinkValidDays = 7;

    /// <summary>Limite de tentativas nas rotas publicas do link (ver Program.cs).</summary>
    public const string RateLimitPolicy = "access-link";

    private readonly EsfDbContext _db;
    private readonly JwtTokenService _tokens;
    private readonly ICurrentUser _currentUser;

    public AccessService(EsfDbContext db, JwtTokenService tokens, ICurrentUser currentUser)
    {
        _db = db;
        _tokens = tokens;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Pela tela do nucleo: o administrador da qualquer perfil; o coordenador so Usuario ou Coordenador.
    /// </summary>
    public Task<AccessLinkDto> GrantFromNucleoAsync(Guid volunteerId, UserRole role)
    {
        if (!_currentUser.IsAdmin && role == UserRole.Administrador)
            throw AppException.Forbidden("Só um administrador pode dar o perfil de administrador.");
        return GrantAsync(volunteerId, role);
    }

    /// <summary>
    /// Pela tela do nucleo: ninguem gera link para um acesso com mais permissao que o proprio (PowerProblem).
    /// </summary>
    public async Task<AccessLinkDto> NewLinkFromNucleoAsync(Guid userId)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw AppException.NotFound("Usuário");
        if (PowerProblem(_currentUser, user) is { } problem) throw AppException.Forbidden(problem);
        return await NewLinkAsync(userId);
    }

    /// <summary>
    /// Quem gera o link consegue entrar como a pessoa (basta abrir e criar a senha), entao so vale para quem nao tem
    /// permissao que ele nao tem: perfil de administrador, candidaturas ou gestao nacional. Vale tambem para trocar o
    /// e-mail do acesso, que e o login ("Entrar com Google").
    /// </summary>
    public static string? PowerProblem(ICurrentUser current, User user)
    {
        if (user.Id == current.Id) return null;
        if (user.IsNational && !current.IsNational)
            return "Este acesso também é da gestão nacional: só ela gera o link, em Gestão nacional.";
        if (current.IsAdmin) return null;
        if (user.Role == UserRole.Administrador)
            return "Só outro administrador pode gerar um link novo para um administrador.";
        return user.CanRecruit ? "Só um administrador pode gerar o link de quem cuida das candidaturas." : null;
    }

    /// <summary>
    /// Acesso para varios voluntarios de uma vez, um link para cada. Quem ja tem o acesso criado e ainda nao entrou
    /// recebe um link novo, com o perfil que ja tinha. O que impede uma pessoa volta na linha dela e nao para as outras.
    /// O perfil de administrador se da um a um.
    /// </summary>
    public async Task<List<GrantManyAccessItemDto>> GrantManyFromNucleoAsync(IReadOnlyCollection<Guid> volunteerIds, UserRole role)
    {
        if (role == UserRole.Administrador)
            throw AppException.Forbidden("O perfil de administrador se dá um a um, em Novo acesso.");

        var ids = volunteerIds.Distinct().ToList();
        var volunteers = await _db.Volunteers.Where(v => ids.Contains(v.Id)).ToDictionaryAsync(v => v.Id);
        var users = await _db.Users.Where(u => u.VolunteerId != null && ids.Contains(u.VolunteerId.Value))
            .ToDictionaryAsync(u => u.VolunteerId!.Value);
        // O e-mail e o login em toda a plataforma: nao pode repetir nem em outro nucleo, nem entre os escolhidos.
        var emails = volunteers.Values.Select(LoginOf).OfType<string>().Distinct().ToList();
        var taken = (await _db.Users.IgnoreQueryFilters().Where(u => emails.Contains(u.Email.ToLower()))
            .Select(u => u.Email.ToLower()).ToListAsync()).ToHashSet();
        // Um link novo anula os que ainda nao foram usados.
        var waiting = users.Values.Where(u => u.AwaitingFirstAccess).Select(u => u.Id).ToList();
        var unused = (await _db.AccessLinks.Where(l => waiting.Contains(l.UserId) && l.UsedAt == null).ToListAsync())
            .ToLookup(l => l.UserId);

        var result = new List<GrantManyAccessItemDto>();
        foreach (var id in ids)
        {
            if (!volunteers.TryGetValue(id, out var volunteer))
            {
                result.Add(new GrantManyAccessItemDto(id, null, "Voluntário não encontrado."));
                continue;
            }

            users.TryGetValue(id, out var user);
            var problem = user is null ? GrantProblem(volunteer, taken) : BatchLinkProblem(user);
            if (problem is not null)
            {
                result.Add(new GrantManyAccessItemDto(id, null, problem));
                continue;
            }

            if (user is null)
            {
                user = NewUser(volunteer, role);
                _db.Users.Add(user);
                taken.Add(user.Email);
            }
            else
            {
                _db.AccessLinks.RemoveRange(unused[user.Id]);
            }
            result.Add(new GrantManyAccessItemDto(id, AddLink(user.Id), null));
        }

        await _db.SaveChangesAsync();
        return result;
    }

    /// <summary>O que impede dar acesso a este voluntario, que ainda nao tem (null: nada).</summary>
    private static string? GrantProblem(Volunteer volunteer, HashSet<string> takenEmails)
    {
        if (volunteer.AnonymizedAt.HasValue) return "Os dados deste voluntário foram anonimizados.";
        if (LoginOf(volunteer) is not { } email) return "Sem e-mail no cadastro: ele é o login.";
        return takenEmails.Contains(email) ? "Já existe um acesso com este e-mail." : null;
    }

    /// <summary>No lote, link novo so para quem ainda nao entrou: com ele, quem ja usa trocaria a senha sem ter pedido.</summary>
    private string? BatchLinkProblem(User user)
    {
        if (!user.IsActive) return "Este acesso está desativado.";
        return user.AwaitingFirstAccess ? PowerProblem(_currentUser, user) : "Já usa a plataforma.";
    }

    /// <summary>O login e o e-mail do cadastro, em minusculas (null: cadastro sem e-mail).</summary>
    private static string? LoginOf(Volunteer volunteer) =>
        string.IsNullOrWhiteSpace(volunteer.Email) ? null : volunteer.Email.Trim().ToLowerInvariant();

    private static User NewUser(Volunteer volunteer, UserRole role) => new()
    {
        OrganizationId = volunteer.OrganizationId,
        Name = volunteer.Name,
        Email = LoginOf(volunteer)!,
        // Sem senha ate a pessoa usar o link (o login recusa enquanto isso).
        PasswordHash = string.Empty,
        Role = role,
        IsActive = true,
        VolunteerId = volunteer.Id
    };

    /// <summary>Cria o acesso do voluntario (o login e o e-mail do cadastro) e o link de primeiro acesso.</summary>
    public async Task<AccessLinkDto> GrantAsync(Guid volunteerId, UserRole role)
    {
        var volunteer = await _db.Volunteers.FirstOrDefaultAsync(v => v.Id == volunteerId)
                        ?? throw AppException.NotFound("Voluntário");

        if (volunteer.AnonymizedAt.HasValue)
            throw new AppException("Os dados deste voluntário foram anonimizados.");
        if (await _db.Users.AnyAsync(u => u.VolunteerId == volunteerId))
            throw AppException.Conflict("Este voluntário já tem acesso. Para quem esqueceu a senha, gere um link novo.");

        var email = LoginOf(volunteer)
                    ?? throw new AppException("Cadastre o e-mail do voluntário antes de dar acesso: ele é o login.");
        // O e-mail e o login em toda a plataforma: nao pode repetir nem em outro nucleo.
        if (await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.Email.ToLower() == email))
            throw AppException.Conflict("Já existe um acesso com este e-mail.");

        var user = NewUser(volunteer, role);
        _db.Users.Add(user);

        var link = AddLink(user.Id);
        await _db.SaveChangesAsync();
        return link;
    }

    /// <summary>Link novo para um acesso que ja existe (primeiro acesso perdido ou senha esquecida).</summary>
    public async Task<AccessLinkDto> NewLinkAsync(Guid userId)
    {
        // Conta de servico: ninguem entra com ela, entao nao ha link que crie uma senha.
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && !u.IsServiceAccount)
                   ?? throw AppException.NotFound("Usuário");
        if (!user.IsActive)
            throw new AppException("Este acesso está desativado. Reative antes de gerar um link.");

        // Um link novo anula os que ainda nao foram usados.
        _db.AccessLinks.RemoveRange(await _db.AccessLinks.Where(l => l.UserId == userId && l.UsedAt == null).ToListAsync());

        var link = AddLink(userId);
        await _db.SaveChangesAsync();
        return link;
    }

    public async Task<AccessLinkInfoDto> GetInfoAsync(string token)
    {
        var (_, user) = await FindValidAsync(token);
        return new AccessLinkInfoDto(user.Volunteer?.Name ?? user.Name, user.Email, user.PasswordHash.Length == 0);
    }

    /// <summary>A pessoa cria a senha (e aceita a politica): o link vale so esta vez, e ela ja sai logada.</summary>
    public async Task<LoginResponse> UseAsync(string token, UseAccessLinkRequest request)
    {
        var (link, user) = await FindValidAsync(token);
        if (!request.AcceptTerms)
            throw new AppException("Para entrar, aceite a política de privacidade e os termos de uso.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        user.TermsAcceptedAt = DateTime.UtcNow;
        user.TermsVersion = PrivacyTerms.CurrentVersion;
        // O link prova quem e a pessoa: se a conta Google dela mudou, a nova passa a valer.
        user.GoogleSubject = null;
        // Senha nova: quem estava logado com a anterior, em qualquer aparelho, precisa entrar de novo.
        user.EndSessions();
        link.UsedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var (jwt, expiresAt) = _tokens.Create(user);
        return new LoginResponse(jwt, expiresAt, Mapping.ToDto(user));
    }

    private AccessLinkDto AddLink(Guid userId)
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var link = new AccessLink
        {
            UserId = userId,
            TokenHash = Hash(token),
            ExpiresAt = DateTime.UtcNow.AddDays(LinkValidDays),
            CreatedByUserId = _currentUser.Id
        };
        _db.AccessLinks.Add(link);
        return new AccessLinkDto(userId, token, link.ExpiresAt);
    }

    private async Task<(AccessLink Link, User User)> FindValidAsync(string token)
    {
        var hash = Hash(token);
        // Rota publica: ainda nao ha login (nem nucleo); o codigo do link e que identifica a pessoa.
        var link = await _db.AccessLinks.IgnoreQueryFilters()
            .Include(l => l.User).ThenInclude(u => u!.Volunteer)
            .FirstOrDefaultAsync(l => l.TokenHash == hash);

        if (link?.User is null || link.UsedAt.HasValue || link.ExpiresAt < DateTime.UtcNow || !link.User.IsActive)
            throw new AppException(
                "Este link não vale mais: já foi usado, venceu ou foi trocado por um novo. Peça outro a quem te deu o acesso.",
                StatusCodes.Status410Gone);

        return (link, link.User);
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token ?? string.Empty)));
}
