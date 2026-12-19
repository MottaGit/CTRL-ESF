using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>"Seguir" e "Deixar de seguir" uma tarefa ou um projeto, pela pessoa logada (o voluntario vinculado).</summary>
public class FollowService
{
    private readonly EsfDbContext _db;
    private readonly ICurrentUser _currentUser;

    public FollowService(EsfDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<FollowDto> GetProjectAsync(Guid projectId)
    {
        if (!await _db.Projects.AnyAsync(p => p.Id == projectId)) throw AppException.NotFound("Projeto");
        var volunteerId = await MyVolunteerIdAsync();
        return new FollowDto(volunteerId.HasValue
                             && await _db.ProjectFollowers.AnyAsync(f => f.ProjectId == projectId && f.VolunteerId == volunteerId));
    }

    public async Task<FollowDto> SetProjectAsync(Guid projectId, bool following)
    {
        if (!await _db.Projects.AnyAsync(p => p.Id == projectId)) throw AppException.NotFound("Projeto");
        var volunteerId = await RequireVolunteerAsync();

        if (following) await Following.FollowProjectAsync(_db, projectId, volunteerId);
        else
            _db.ProjectFollowers.RemoveRange(await _db.ProjectFollowers
                .Where(f => f.ProjectId == projectId && f.VolunteerId == volunteerId).ToListAsync());
        await _db.SaveChangesAsync();
        return new FollowDto(following);
    }

    public async Task<FollowDto> SetActivityAsync(Guid activityId, bool following)
    {
        // A arquivada tambem pode ser seguida ou largada (ela volta ao ser restaurada).
        _db.IncludeArchivedActivities = true;
        if (!await _db.Activities.AnyAsync(a => a.Id == activityId)) throw AppException.NotFound("Tarefa", feminine: true);
        var volunteerId = await RequireVolunteerAsync();

        if (following) await Following.FollowActivityAsync(_db, activityId, volunteerId);
        else
            _db.ActivityFollowers.RemoveRange(await _db.ActivityFollowers
                .Where(f => f.ActivityId == activityId && f.VolunteerId == volunteerId).ToListAsync());
        await _db.SaveChangesAsync();
        return new FollowDto(following);
    }

    private async Task<Guid?> MyVolunteerIdAsync()
    {
        var userId = _currentUser.RequireId();
        return await _db.Users.Where(u => u.Id == userId).Select(u => u.VolunteerId).FirstOrDefaultAsync();
    }

    private async Task<Guid> RequireVolunteerAsync() =>
        await MyVolunteerIdAsync()
        ?? throw new AppException("Seu acesso não está vinculado a um voluntário: peça à coordenação para fazer o vínculo.");
}
