using Esf.Api.Services;

namespace Esf.Api.Modules;

/// <summary>Pagina publica do programa, aberta pelo link que a coordenacao liga e desliga.</summary>
public static class PublicPageModule
{
    public static IServiceCollection AddPublicPageModule(this IServiceCollection services) =>
        services.AddScoped<PublicProgramService>();
}
