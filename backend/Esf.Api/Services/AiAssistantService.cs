using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

/// <summary>
/// Assistente do nucleo (Configuracoes › Assistente, so administradores): criar, dar nome e escrever as orientacoes que
/// ele le ao trabalhar. As IAs ligadas a ele sao chaves e conexoes como as das pessoas (AiAccessKeyService).
/// </summary>
public class AiAssistantService
{
    private readonly EsfDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly AiAccessKeyService _keys;

    public AiAssistantService(EsfDbContext db, ICurrentUser currentUser, AiAccessKeyService keys)
    {
        _db = db;
        _currentUser = currentUser;
        _keys = keys;
    }

    public async Task<AiAssistantDto> GetAsync(string mcpUrl)
    {
        var assistant = await _db.AiAssistants.AsNoTracking().FirstOrDefaultAsync();
        if (assistant is null)
            return new AiAssistantDto(false, AiAssistant.DefaultName, null, null, null, mcpUrl, _keys.KeyLifetimeDays, []);

        var updatedBy = assistant.GuidelinesUpdatedByUserId is { } id
            ? await _db.Users.Where(u => u.Id == id).Select(u => u.Volunteer != null ? u.Volunteer.Name : u.Name).FirstOrDefaultAsync()
            : null;
        return new AiAssistantDto(true, assistant.Name, assistant.Guidelines, assistant.GuidelinesUpdatedAt, updatedBy, mcpUrl,
            _keys.KeyLifetimeDays, await _keys.ListOfAsync(assistant.UserId));
    }

    /// <summary>Muda so o que veio no pedido; se o nucleo ainda nao tem assistente, cria.</summary>
    public async Task SaveAsync(UpdateAiAssistantRequest request)
    {
        var organizationId = _currentUser.OrganizationId
                             ?? throw new AppException("O assistente é de um núcleo: entre com um acesso do núcleo.");

        var assistant = await _db.AiAssistants.Include(a => a.User).FirstOrDefaultAsync();
        if (assistant is null)
        {
            var account = User.NewServiceAccount(organizationId, AiAssistant.DefaultName);
            assistant = new AiAssistant { UserId = account.Id, User = account };
            _db.Users.Add(account);
            _db.AiAssistants.Add(assistant);
        }

        if (request.Has(nameof(request.Name)))
        {
            var name = string.Join(' ', (request.Name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (name.Length < 2) throw new AppException("Informe o nome do assistente.");
            // A conta e quem assina: comentarios e tarefas antigos passam a mostrar o nome novo.
            assistant.Name = assistant.User!.Name = name;
        }

        if (request.Has(nameof(request.Guidelines)))
        {
            var guidelines = string.IsNullOrWhiteSpace(request.Guidelines) ? null : request.Guidelines.Trim();
            if (guidelines != assistant.Guidelines)
            {
                assistant.Guidelines = guidelines;
                assistant.GuidelinesUpdatedAt = DateTime.UtcNow;
                assistant.GuidelinesUpdatedByUserId = _currentUser.RequireId();
            }
        }

        await _db.SaveChangesAsync();
    }
}
