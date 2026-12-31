using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

public class UserService
{
    private readonly EsfDbContext _db;
    private readonly IEnumerable<IAccessDeactivated> _onDeactivated;

    public UserService(EsfDbContext db, IEnumerable<IAccessDeactivated> onDeactivated)
    {
        _db = db;
        _onDeactivated = onDeactivated;
    }

    public async Task<List<UserDto>> ListAsync(bool onlyActive = false)
    {
        // O acesso de quem foi anonimizado so existe para o historico.
        var query = _db.Users.AsNoTracking().Where(u => !u.IsServiceAccount && !u.Email.EndsWith(User.AnonymizedEmailDomain));
        if (onlyActive) query = query.Where(u => u.IsActive);

        return await query
            .OrderBy(u => u.Name)
            .Select(u => new UserDto(u.Id, u.Name, u.Email, u.Role, u.IsActive, u.CreatedAt,
                u.VolunteerId, u.Volunteer != null ? u.Volunteer.Name : null,
                u.Volunteer != null && u.Volunteer.PhotoStoredName != null
                    ? Mapping.UploadsUrlPrefix + "/" + u.Volunteer.PhotoStoredName
                    : null,
                u.TermsVersion != PrivacyTerms.CurrentVersion,
                u.PasswordHash == "" && u.GoogleSubject == null,
                u.OrganizationId,
                u.IsNational,
                u.CanRecruit,
                _db.AccessLinks.Where(l => l.UserId == u.Id && l.UsedAt == null).Max(l => (DateTime?)l.ExpiresAt)))
            .ToListAsync();
    }

    /// <summary>
    /// Perfil e situacao do acesso. Nome e e-mail vem do cadastro do voluntario (e mudam la); um acesso antigo, sem
    /// voluntario, pode ser ligado a um aqui e passa a usar o nome e o e-mail dele.
    /// </summary>
    public async Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request, Guid currentUserId)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && !u.IsServiceAccount)
                   ?? throw AppException.NotFound("Usuário");

        if (id == currentUserId && !request.IsActive)
            throw new AppException("Você não pode desativar o próprio acesso.");

        if (request.VolunteerId.HasValue && request.VolunteerId != user.VolunteerId)
        {
            await EnsureVolunteerAvailableAsync(request.VolunteerId, id);
            var volunteer = await _db.Volunteers.FirstAsync(v => v.Id == request.VolunteerId.Value);
            var email = volunteer.Email?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(email))
                throw new AppException("Cadastre o e-mail do voluntário antes: ele é o login.");
            // O e-mail e o login em toda a plataforma: nao pode repetir nem em outro nucleo.
            if (await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.Id != id && u.Email.ToLower() == email))
                throw AppException.Conflict("Já existe um acesso com o e-mail deste voluntário.");

            // O e-mail e o login: trocar o de alguem da gestao nacional daria a permissao dela a quem e so do nucleo.
            if (user.IsNational && user.Email != email && !await _db.Users.AnyAsync(u => u.Id == currentUserId && u.IsNational))
                throw AppException.Forbidden("Este acesso também é da gestão nacional: só ela pode trocar o e-mail dele.");

            user.VolunteerId = volunteer.Id;
            user.Name = volunteer.Name;
            user.ChangeEmail(email);
        }

        // Desativou: cada modulo encerra o que a pessoa tinha (as chaves de IA deixam de valer de vez).
        if (user.IsActive && !request.IsActive)
        {
            foreach (var module in _onDeactivated)
                await module.OnAccessDeactivatedAsync(_db, id, currentUserId);
            user.Deactivate();
        }

        user.Role = request.Role!.Value;
        user.IsActive = request.IsActive;
        if (request.CanRecruit.HasValue) user.CanRecruit = request.CanRecruit.Value;

        await _db.SaveChangesAsync();
        return await GetDtoAsync(id);
    }

    public async Task DeleteAsync(Guid id, Guid currentUserId)
    {
        if (id == currentUserId)
            throw new AppException("Você não pode excluir o próprio usuário.");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id && !u.IsServiceAccount)
                   ?? throw AppException.NotFound("Usuário");

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
    }

    private async Task<UserDto> GetDtoAsync(Guid id)
    {
        var user = await _db.Users.AsNoTracking().Include(u => u.Volunteer).FirstOrDefaultAsync(u => u.Id == id)
                   ?? throw AppException.NotFound("Usuário");
        return Mapping.ToDto(user);
    }

    /// <summary>O voluntario precisa existir e nao pode estar vinculado a outro acesso.</summary>
    private async Task EnsureVolunteerAvailableAsync(Guid? volunteerId, Guid? userId)
    {
        if (!volunteerId.HasValue) return;

        if (!await _db.Volunteers.AnyAsync(v => v.Id == volunteerId.Value))
            throw AppException.NotFound("Voluntário");

        if (await _db.Users.AnyAsync(u => u.VolunteerId == volunteerId.Value && u.Id != userId))
            throw AppException.Conflict("Este voluntário já está vinculado a outro usuário.");
    }
}
