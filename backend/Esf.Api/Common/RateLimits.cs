using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Esf.Api.Common;

public static class RateLimits
{
    /// <summary>
    /// Leitura das paginas publicas (programa, formulario e acompanhamento da inscricao): um limite so para todas,
    /// definido no Program.cs.
    /// </summary>
    public const string PublicPages = "public-page";

    /// <summary>Limite por endereco de quem acessa (o real, ver ClientAddress).</summary>
    public static void AddPerAddress(this RateLimiterOptions options, string policy, int permits, TimeSpan window) =>
        options.AddPolicy(policy, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "anonimo",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window }));
}
