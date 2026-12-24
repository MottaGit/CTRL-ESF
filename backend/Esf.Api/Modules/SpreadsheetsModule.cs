using Esf.Api.Domain;
using Esf.Api.Services;
using Esf.Api.Spreadsheets;

namespace Esf.Api.Modules;

/// <summary>Planilhas: exportar e importar programas, projetos e voluntarios, na fila.</summary>
public static class SpreadsheetsModule
{
    public static IServiceCollection AddSpreadsheetsModule(this IServiceCollection services)
    {
        services.AddScoped<SpreadsheetService>();
        services.AddScoped<SpreadsheetImportService>();
        services.AddJobHandler<SpreadsheetExportJobHandler>(BackgroundJobKind.SpreadsheetExport);
        services.AddJobHandler<SpreadsheetImportJobHandler>(BackgroundJobKind.SpreadsheetImport);
        return services;
    }
}
