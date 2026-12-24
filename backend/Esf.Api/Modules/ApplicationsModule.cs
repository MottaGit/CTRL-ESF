using Esf.Api.Common;
using Esf.Api.Domain;
using Esf.Api.Services;
using Microsoft.AspNetCore.RateLimiting;

namespace Esf.Api.Modules;

/// <summary>Candidaturas: inscricao de voluntarios (formulario publico) e recrutamento.</summary>
public static class ApplicationsModule
{
    public static IServiceCollection AddApplicationsModule(this IServiceCollection services)
    {
        services.AddScoped<ApplicationService>();
        // Dados pessoais de quem nao entrou, apagados depois do prazo de guarda.
        services.AddScoped<IHourlyRoutine, ApplicationRetentionRoutine>();
        // Voluntario anonimizado: a candidatura pela qual ele entrou tambem perde os dados pessoais.
        services.AddScoped<IVolunteerAnonymized, ApplicationService>();

        // O administrador do nucleo, ou quem recebeu a permissao de recrutamento.
        services.AddAuthorization(options => options.AddPolicy(Policies.Recruitment, policy => policy.RequireAssertion(context =>
            context.User.HasClaim(c => c.Type == CurrentUser.OrganizationClaim)
            && (context.User.IsInRole(nameof(UserRole.Administrador)) || context.User.HasClaim(c => c.Type == CurrentUser.RecruitmentClaim)))));

        // Envio e mudancas pelo link de acompanhamento: poucos por endereco.
        services.Configure<RateLimiterOptions>(options =>
            options.AddPerAddress(ApplicationService.SubmitRateLimitPolicy, 5, TimeSpan.FromMinutes(10)));
        return services;
    }
}
