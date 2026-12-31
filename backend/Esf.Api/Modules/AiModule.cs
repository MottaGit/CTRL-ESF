using System.Threading.RateLimiting;
using Esf.Api.Common;
using Esf.Api.Mcp;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;

namespace Esf.Api.Modules;

/// <summary>
/// IAs conectadas: chaves de acesso, servidor MCP (/mcp) e login OAuth. Com Mcp:Enabled=false o /mcp e o /oauth nao
/// existem.
/// </summary>
public static class AiModule
{
    public static IServiceCollection AddAiModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<McpOptions>(configuration.GetSection(McpOptions.SectionName));
        services.AddScoped<AiAccessKeyService>();
        services.AddScoped<AiAssistantService>();
        services.AddScoped<IAccessDeactivated, AiAccessKeyService>();
        services.AddScoped<OAuthService>();
        if (IsEnabled(configuration)) services.AddEsfMcp();

        // Chave de acesso para IA: so no servidor MCP, pela politica Mcp (o esquema padrao, JWT da tela, nao vale la).
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, AiKeyAuthenticationHandler>(AiKeyAuthentication.Scheme, null);
        services.AddAuthorization(AiKeyAuthentication.AddMcpPolicy);
        // Qualquer origem: o acesso e por token, nunca por cookie.
        services.AddCors(McpSetup.AddPublicCorsPolicy);

        services.Configure<RateLimiterOptions>(options =>
        {
            // Servidor MCP: por chave (a IA pode encadear varias consultas num pedido so da pessoa).
            options.AddPolicy(McpOptions.RateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                http.User.FindFirst(AiKeyAuthentication.KeyIdClaim)?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "anonimo",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
            // Login OAuth (registro e token): por endereco. Folgado, porque os servidores do claude.ai e do ChatGPT
            // renovam os tokens de muita gente a partir dos mesmos enderecos.
            options.AddPerAddress(McpOptions.OAuthRateLimitPolicy, 120, TimeSpan.FromMinutes(1));
        });
        return services;
    }

    public static void MapAiModule(this WebApplication app)
    {
        if (!IsEnabled(app.Configuration)) return;
        app.MapEsfMcp();
        // Login OAuth das IAs (claude.ai, ChatGPT...): metadados, registro e token.
        app.MapEsfOAuth();
    }

    private static bool IsEnabled(IConfiguration configuration) => configuration.GetValue("Mcp:Enabled", true);
}
