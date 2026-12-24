using System.Text.Json;
using Esf.Api.Common;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Dtos;
using Esf.Api.Services;

namespace Esf.Api.Spreadsheets;

/// <summary>Tarefa da fila: exportar a planilha.</summary>
public class SpreadsheetExportJobHandler : IJobHandler
{
    private readonly SpreadsheetService _spreadsheets;

    public SpreadsheetExportJobHandler(SpreadsheetService spreadsheets) => _spreadsheets = spreadsheets;

    public async Task<JobOutcome> RunAsync(BackgroundJob job, byte[]? input)
    {
        var (content, fileName) = await _spreadsheets.ExportAsync(JobQueue.ReadPayload<ExportSpreadsheetRequest>(job));
        return new JobOutcome(content, fileName);
    }

    public JobNotice NoticeFor(BackgroundJob job) => new(NotificationType.SpreadsheetFinished,
        "Sua planilha ficou pronta.", "Não foi possível gerar a planilha", "Configurações › Planilhas");
}

/// <summary>Tarefa da fila: conferir (sem gravar) ou importar a planilha enviada.</summary>
public class SpreadsheetImportJobHandler : IJobHandler
{
    private readonly SpreadsheetImportService _import;

    public SpreadsheetImportJobHandler(SpreadsheetImportService import) => _import = import;

    public async Task<JobOutcome> RunAsync(BackgroundJob job, byte[]? input)
    {
        var request = JobQueue.ReadPayload<SpreadsheetImportJob>(job);
        if (input is null) throw new AppException("O arquivo enviado não foi encontrado. Envie de novo.");
        var result = await _import.ImportAsync(input, request.Confirm);
        return new JobOutcome(ResultJson: JsonSerializer.Serialize(result, JobQueue.Json));
    }

    // A conferencia (sem gravar) so vale com a janela aberta: sem aviso.
    public JobNotice? NoticeFor(BackgroundJob job) => JobQueue.ReadPayload<SpreadsheetImportJob>(job).Confirm
        ? new JobNotice(NotificationType.SpreadsheetFinished,
            "A importação da planilha terminou.", "A importação da planilha não terminou", "Configurações › Planilhas")
        : null;
}
