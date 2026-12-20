using Esf.Api.Data;

namespace Esf.Api.Services;

/// <summary>
/// Rotina de hora em hora dentro da propria API: cria os lembretes de prazo e os avisos de tarefa atrasada de todos os
/// nucleos (NotificationService.GenerateRemindersAsync), mesmo de quem nao abriu a plataforma. Comeca um minuto depois
/// de a API subir, para nao disputar com as migracoes.
/// </summary>
public class ReminderWorker : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<ReminderWorker> _logger;

    public ReminderWorker(IServiceScopeFactory scopes, ILogger<ReminderWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstRun, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<EsfDbContext>();
                // Rotina interna: ve todos os nucleos (cada aviso vai so para gente do nucleo da tarefa).
                db.AllOrganizations = true;
                var created = await scope.ServiceProvider.GetRequiredService<NotificationService>()
                    .GenerateRemindersAsync(Mapping.Today);
                if (created > 0) _logger.LogInformation("Lembretes de prazo criados: {Count}", created);
                // Candidaturas de quem nao entrou: dados pessoais apagados depois do prazo de guarda.
                var anonymized = await ApplicationService.AnonymizeExpiredAsync(db, DateTime.UtcNow);
                if (anonymized > 0) _logger.LogInformation("Candidaturas anonimizadas: {Count}", anonymized);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro na rotina de lembretes de prazo.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
