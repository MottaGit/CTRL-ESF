using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Esf.Api.Services;

namespace Esf.Api.Reports;

/// <summary>Tarefa da fila: relatorio em PDF.</summary>
public class ReportJobHandler : IJobHandler
{
    private readonly ReportService _reports;

    public ReportJobHandler(ReportService reports) => _reports = reports;

    public async Task<JobOutcome> RunAsync(BackgroundJob job, byte[]? input)
    {
        var (content, fileName) = await _reports.GenerateAsync(JobQueue.ReadPayload<ReportRequest>(job), job.RequestedByName);
        return new JobOutcome(content, fileName);
    }

    public JobNotice NoticeFor(BackgroundJob job) => new(NotificationType.ReportFinished,
        "Seu relatório ficou pronto.", "Não foi possível gerar o relatório", "Relatórios");
}
