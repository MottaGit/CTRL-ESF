using Esf.Api.Data;

namespace Esf.Api.Services;

/// <summary>
/// Roda de hora em hora, dentro da propria API, as rotinas registradas (IHourlyRoutine): os lembretes de prazo e as
/// que cada modulo trouxer. Comeca um minuto depois de a API subir, para nao disputar com as migracoes.
/// </summary>
public class HourlyWorker : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<HourlyWorker> _logger;

    public HourlyWorker(IServiceScopeFactory scopes, ILogger<HourlyWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstRun, stoppingToken);
            while (true)
            {
                await RunAllAsync();
                await Task.Delay(Interval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // servidor desligando
        }
    }

    /// <summary>Uma rotina com erro fica para a proxima hora e nao impede as outras.</summary>
    public async Task RunAllAsync()
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EsfDbContext>();
            // Rotinas internas: veem todos os nucleos.
            db.AllOrganizations = true;

            foreach (var routine in scope.ServiceProvider.GetServices<IHourlyRoutine>())
            {
                try
                {
                    await routine.RunAsync(db);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erro na rotina de hora em hora {Routine}.", routine.GetType().Name);
                }

                // O que uma rotina deixou pela metade nao pode ser gravado pela seguinte.
                db.ChangeTracker.Clear();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao preparar as rotinas de hora em hora.");
        }
    }
}

/// <summary>
/// Lembretes de prazo e avisos de tarefa atrasada de todos os nucleos, mesmo de quem nao abriu a plataforma (cada aviso
/// vai so para gente do nucleo da tarefa).
/// </summary>
public class ReminderRoutine : IHourlyRoutine
{
    private readonly NotificationService _notifications;
    private readonly ILogger<ReminderRoutine> _logger;

    public ReminderRoutine(NotificationService notifications, ILogger<ReminderRoutine> logger)
    {
        _notifications = notifications;
        _logger = logger;
    }

    public async Task RunAsync(EsfDbContext db)
    {
        var created = await _notifications.GenerateRemindersAsync(Mapping.Today);
        if (created > 0) _logger.LogInformation("Lembretes de prazo criados: {Count}", created);
        var expired = await NotificationService.DeleteExpiredAsync(db, DateTime.UtcNow);
        if (expired > 0) _logger.LogInformation("Avisos vencidos apagados: {Count}", expired);
    }
}
