using Esf.Api.Domain;
using Esf.Api.Domain.Entities;

namespace Esf.Api.Services;

/// <summary>O que a tarefa produziu: um arquivo para baixar e/ou uma resposta em JSON.</summary>
public record JobOutcome(byte[]? File = null, string? FileName = null, string? ResultJson = null);

/// <summary>
/// Aviso no sininho de quem pediu e ja saiu da tela. Failed e o comeco da frase: o motivo entra depois dos dois pontos.
/// Context e a tela onde o resultado fica (quando nao ha nome de arquivo para mostrar).
/// </summary>
public record JobNotice(NotificationType Type, string Done, string Failed, string Context);

/// <summary>
/// O que um tipo de tarefa da fila faz e como avisa. Cada modulo registra os seus com AddJobHandler, e a fila
/// (JobQueue, JobWorker) nao conhece nenhum. Roda no escopo criado pelo JobWorker, em que o ICurrentUser e quem pediu:
/// os servicos usados sao os mesmos das rotas, com o mesmo filtro por nucleo e o mesmo historico.
/// </summary>
public interface IJobHandler
{
    Task<JobOutcome> RunAsync(BackgroundJob job, byte[]? input);

    /// <summary>Null: esta tarefa nao avisa.</summary>
    JobNotice? NoticeFor(BackgroundJob job);
}

public static class JobHandlerRegistration
{
    public static IServiceCollection AddJobHandler<THandler>(this IServiceCollection services, BackgroundJobKind kind)
        where THandler : class, IJobHandler => services.AddKeyedScoped<IJobHandler, THandler>(kind);
}
