using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Esf.Api.Services;

public class IndicatorService
{
    private readonly EsfDbContext _db;

    public IndicatorService(EsfDbContext db) => _db = db;

    public async Task<List<IndicatorDto>> ListByProjectAsync(Guid projectId)
    {
        if (!await _db.Projects.AnyAsync(p => p.Id == projectId))
            throw AppException.NotFound("Projeto");

        var indicators = await _db.Indicators
            .AsNoTracking()
            .Where(i => i.ProjectId == projectId)
            .OrderBy(i => i.NationalIndicatorId == null)
            .ThenBy(i => i.CreatedAt)
            .ThenBy(i => i.Name)
            .ToListAsync();

        return indicators.Select(Mapping.ToDto).ToList();
    }

    public async Task<IndicatorDto> CreateAsync(Guid projectId, SaveIndicatorRequest request)
    {
        if (!await _db.Projects.AnyAsync(p => p.Id == projectId))
            throw AppException.NotFound("Projeto");

        var indicator = new Indicator { ProjectId = projectId, CreatedAt = DateTime.UtcNow };
        await FillNewAsync(indicator, request);

        _db.Indicators.Add(indicator);
        await _db.SaveChangesAsync();

        return Mapping.ToDto(indicator);
    }

    /// <summary>Muda so os campos que vieram: corrigir o nome nao devolve o valor antigo que estava na tela, e vice-versa.</summary>
    public async Task<IndicatorDto> UpdateAsync(Guid id, UpdateIndicatorRequest request)
    {
        var indicator = await _db.Indicators.FirstOrDefaultAsync(i => i.Id == id) ?? throw AppException.NotFound("Indicador");
        if (indicator.NationalIndicatorId.HasValue && (request.Has(nameof(request.Name)) || request.Has(nameof(request.Unit))))
            throw new AppException("O nome e a unidade do indicador nacional vêm da gestão nacional: só o valor pode mudar.");

        if (request.Has(nameof(request.Name)))
            indicator.Name = TextOrNull(request.Name) ?? throw new AppException("Informe o nome do indicador.");
        if (request.Has(nameof(request.Unit))) indicator.Unit = TextOrNull(request.Unit);
        if (request.Has(nameof(request.Value))) SetValue(indicator, request.Value);
        await _db.SaveChangesAsync();

        return Mapping.ToDto(indicator);
    }

    public async Task DeleteAsync(Guid id)
    {
        var indicator = await _db.Indicators.FirstOrDefaultAsync(i => i.Id == id) ?? throw AppException.NotFound("Indicador");
        if (await IsMandatoryAsync(indicator))
            throw new AppException(
                "Indicador nacional é obrigatório em todo projeto e não pode ser excluído. Se o número ainda não foi apurado, deixe o valor em branco.");

        _db.Indicators.Remove(indicator);
        await _db.SaveChangesAsync();
    }

    /// <summary>Ligado a um nacional ativo: fica no projeto e continua ligado (arquivado deixa de ser obrigatorio).</summary>
    private Task<bool> IsMandatoryAsync(Indicator indicator) =>
        indicator.NationalIndicatorId is { } nationalId
            ? _db.NationalIndicators.AnyAsync(n => n.Id == nationalId && !n.IsArchived)
            : Task.FromResult(false);

    /// <summary>
    /// Indicador novo. Nacional escolhido: nome e unidade vem dele, e cada projeto o tem uma vez so (senao a soma nacional
    /// contaria duas vezes). Sem nacional: indicador especifico do projeto, com o nome e a unidade informados.
    /// </summary>
    private async Task FillNewAsync(Indicator indicator, SaveIndicatorRequest r)
    {
        SetValue(indicator, r.Value);

        if (r.NationalIndicatorId.HasValue)
        {
            var national = await NationalIndicatorService.FindForUseAsync(_db, r.NationalIndicatorId.Value, currentlyLinked: null);
            if (await _db.Indicators.AnyAsync(i => i.ProjectId == indicator.ProjectId && i.NationalIndicatorId == national.Id))
                throw AppException.Conflict("Este projeto já tem este indicador nacional.");

            indicator.NationalIndicatorId = national.Id;
            indicator.Name = national.Name;
            indicator.Unit = national.Unit;
            return;
        }

        indicator.Name = r.Name.Trim();
        indicator.Unit = TextOrNull(r.Unit);
    }

    /// <summary>So muda a data quando o numero muda (corrigir o nome nao "atualiza" o resultado).</summary>
    private static void SetValue(Indicator indicator, decimal? value)
    {
        if (indicator.Value != value) indicator.ValueUpdatedAt = DateTime.UtcNow;
        indicator.Value = value;
    }

    private static string? TextOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
