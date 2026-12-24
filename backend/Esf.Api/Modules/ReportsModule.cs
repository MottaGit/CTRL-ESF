using Esf.Api.Domain;
using Esf.Api.Reports;
using Esf.Api.Services;

namespace Esf.Api.Modules;

/// <summary>Relatorios em PDF dos projetos, gerados na fila.</summary>
public static class ReportsModule
{
    public static IServiceCollection AddReportsModule(this IServiceCollection services)
    {
        services.AddScoped<ReportService>();
        services.AddJobHandler<ReportJobHandler>(BackgroundJobKind.Report);
        return services;
    }
}
