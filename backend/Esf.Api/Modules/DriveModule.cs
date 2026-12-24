using Esf.Api.Common;
using Esf.Api.Drive;
using Esf.Api.Services;

namespace Esf.Api.Modules;

/// <summary>Google Drive do nucleo (mao unica): pastas dos programas e projetos, por uma rotina propria por tras.</summary>
public static class DriveModule
{
    public static IServiceCollection AddDriveModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<GoogleDriveOptions>(configuration.GetSection(GoogleDriveOptions.SectionName));
        services.AddSingleton<IDriveClient, GoogleDriveClient>();
        services.AddScoped<DriveSyncService>();
        services.AddScoped<DriveSettingsService>();
        services.AddScoped<IExternalFolders, DriveFolders>();
        services.AddHostedService<DriveSyncWorker>();
        return services;
    }
}
