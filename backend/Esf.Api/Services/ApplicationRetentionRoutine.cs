using Esf.Api.Data;

namespace Esf.Api.Services;

/// <summary>Candidaturas de quem nao entrou: dados pessoais apagados depois do prazo de guarda.</summary>
public class ApplicationRetentionRoutine : IHourlyRoutine
{
    private readonly ILogger<ApplicationRetentionRoutine> _logger;

    public ApplicationRetentionRoutine(ILogger<ApplicationRetentionRoutine> logger) => _logger = logger;

    public async Task RunAsync(EsfDbContext db)
    {
        var anonymized = await ApplicationService.AnonymizeExpiredAsync(db, DateTime.UtcNow);
        if (anonymized > 0) _logger.LogInformation("Candidaturas anonimizadas: {Count}", anonymized);
    }
}
