using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

public class AuthService
{
    private readonly EsfDbContext _db;
    private readonly JwtTokenService _tokens;
    private readonly IGoogleIdentity? _google;

    /// <param name="google">Ausente quando o "Entrar com Google" nao esta configurado.</param>
    public AuthService(EsfDbContext db, JwtTokenService tokens, IGoogleIdentity? google = null)
    {
        _db = db;
        _tokens = tokens;
        _google = google;
    }

    /// <summary>Limite de tentativas de login de cada endereco (ver Program.cs).</summary>
    public const string RateLimitPolicy = "login";

    /// <summary>Senhas erradas seguidas ate o acesso ser bloqueado.</summary>
    public const int MaxFailedAttempts = 10;

    /// <summary>Por quanto tempo o acesso fica bloqueado depois de MaxFailedAttempts erros.</summary>
    public const int LockoutMinutes = 15;

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        // Antes de entrar ainda nao se sabe o nucleo: o e-mail e unico em toda a plataforma.
        var user = await _db.Users.IgnoreQueryFilters().Include(u => u.Volunteer)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email);

        if (user is null || user.IsServiceAccount)
            throw new AppException("E-mail ou senha incorretos.", StatusCodes.Status401Unauthorized);

        // Bloqueado: nem confere a senha, para nao dar pista se ela esta certa.
        if (user.LockedUntil > DateTime.UtcNow) throw Locked(user.LockedUntil.Value);

        // Acesso criado por link e ainda sem senha: a pessoa entra pelo link de primeiro acesso (ou pelo Google).
        if (user.PasswordHash.Length == 0)
            throw new AppException(user.GoogleSubject is null
                    ? "Este acesso ainda não foi ativado. Use o link de primeiro acesso que você recebeu ou peça um novo à coordenação."
                    : "Você entra nesta plataforma pelo botão do Google e ainda não tem senha. Para criar uma, peça um link de acesso à coordenação.",
                StatusCodes.Status401Unauthorized);

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.FailedLoginCount = 0;
                user.LockedUntil = DateTime.UtcNow.AddMinutes(LockoutMinutes);
                await _db.SaveChangesAsync();
                throw Locked(user.LockedUntil.Value);
            }

            await _db.SaveChangesAsync();
            throw new AppException("E-mail ou senha incorretos.", StatusCodes.Status401Unauthorized);
        }

        if (!user.IsActive)
            throw new AppException("Este acesso está desativado. Fale com um administrador.", StatusCodes.Status403Forbidden);

        if (user.FailedLoginCount != 0 || user.LockedUntil.HasValue)
        {
            user.FailedLoginCount = 0;
            user.LockedUntil = null;
            await _db.SaveChangesAsync();
        }

        var (token, expiresAt) = _tokens.Create(user);
        return new LoginResponse(token, expiresAt, Mapping.ToDto(user));
    }

    /// <summary>
    /// "Entrar com Google": o Google confirma de quem e o e-mail, e entra quem ja tem um acesso com ele. Nao cria acesso.
    /// Serve tambem de primeiro acesso, sem precisar do link nem de senha (a politica de privacidade e aceita na tela
    /// seguinte). Nao passa pelo bloqueio de senha errada: aqui nao ha senha para adivinhar.
    /// </summary>
    public async Task<LoginResponse> LoginWithGoogleAsync(string credential)
    {
        if (_google is null) throw new AppException("O login com o Google não está ligado nesta plataforma.");

        var account = await _google.VerifyAsync(credential)
                      ?? throw new AppException("O Google não confirmou a sua conta. Tente de novo.", StatusCodes.Status401Unauthorized);

        // Antes de entrar ainda nao se sabe o nucleo: o e-mail e unico em toda a plataforma.
        var user = await _db.Users.IgnoreQueryFilters().Include(u => u.Volunteer)
                       .FirstOrDefaultAsync(u => u.Email.ToLower() == account.Email && !u.IsServiceAccount)
                   ?? throw AppException.Forbidden(
                       $"O e-mail {account.Email} não tem acesso à plataforma. Entre com o e-mail do seu cadastro ou peça à coordenação do núcleo para dar acesso a este.");

        if (!user.IsActive) throw AppException.Forbidden("Este acesso está desativado. Fale com um administrador.");

        if (user.GoogleSubject is null)
        {
            if (!account.OwnsEmail)
                throw AppException.Forbidden("A sua conta Google usa um e-mail de outro serviço. Entre com e-mail e senha.");

            // Primeiro acesso pelo Google: o link que ainda nao foi usado nao vale mais (ele criaria uma senha).
            if (user.AwaitingFirstAccess)
                _db.AccessLinks.RemoveRange(await _db.AccessLinks.IgnoreQueryFilters()
                    .Where(l => l.UserId == user.Id && l.UsedAt == null).ToListAsync());
            user.GoogleSubject = account.Subject;
            await _db.SaveChangesAsync();
        }
        else if (user.GoogleSubject != account.Subject)
        {
            // Mesmo e-mail, outra conta: o endereco pode ter passado para outra pessoa.
            throw AppException.Forbidden("Este acesso está ligado a outra conta Google. Peça um link de acesso novo à coordenação do seu núcleo.");
        }

        var (token, expiresAt) = _tokens.Create(user);
        return new LoginResponse(token, expiresAt, Mapping.ToDto(user));
    }

    private static AppException Locked(DateTime until)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes));
        return new AppException(
            $"Muitas tentativas com a senha errada. Por segurança, este acesso está bloqueado; tente de novo em {minutes} minuto(s).",
            StatusCodes.Status429TooManyRequests);
    }

    public async Task<UserDto> MeAsync(Guid userId)
    {
        var user = await _db.Users.AsNoTracking().Include(u => u.Volunteer).FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw AppException.NotFound("Usuário");
        return Mapping.ToDto(user);
    }

    /// <summary>Registra o aceite da versao vigente da politica de privacidade e dos termos de uso.</summary>
    public async Task<UserDto> AcceptTermsAsync(Guid userId)
    {
        var user = await _db.Users.Include(u => u.Volunteer).FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw AppException.NotFound("Usuário");

        user.TermsAcceptedAt = DateTime.UtcNow;
        user.TermsVersion = PrivacyTerms.CurrentVersion;
        await _db.SaveChangesAsync();
        return Mapping.ToDto(user);
    }

    /// <summary>
    /// Troca a senha e encerra as sessoes abertas nos outros aparelhos. Devolve um login novo, para quem trocou seguir
    /// no aparelho em que esta.
    /// </summary>
    public async Task<LoginResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request)
    {
        var user = await _db.Users.Include(u => u.Volunteer).FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw AppException.NotFound("Usuário");

        if (user.PasswordHash.Length == 0)
            throw new AppException("Você entra pelo Google e ainda não tem senha. Para criar uma, peça um link de acesso à coordenação do seu núcleo.");
        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            throw new AppException("A senha atual não confere.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.EndSessions();
        await _db.SaveChangesAsync();

        var (token, expiresAt) = _tokens.Create(user);
        return new LoginResponse(token, expiresAt, Mapping.ToDto(user));
    }
}
