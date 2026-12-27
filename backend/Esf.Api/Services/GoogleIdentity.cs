using Esf.Api.Common;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace Esf.Api.Services;

/// <summary>
/// Quem o Google diz que a pessoa e. <paramref name="Subject"/>: numero fixo da conta (o e-mail pode mudar de dono).
/// <paramref name="OwnsEmail"/>: o Google responde pelo e-mail (Gmail, ou dominio de um Google Workspace).
/// </summary>
public record GoogleAccount(string Subject, string Email, bool OwnsEmail);

/// <summary>Confere o que o botao "Entrar com Google" devolveu. So existe com <see cref="GoogleLoginOptions.ClientId"/>.</summary>
public interface IGoogleIdentity
{
    /// <summary>A conta, ou null se a credencial for invalida, vencida ou de outro aplicativo.</summary>
    Task<GoogleAccount?> VerifyAsync(string credential);
}

public class GoogleIdentity : IGoogleIdentity
{
    private readonly GoogleJsonWebSignature.ValidationSettings _settings;

    public GoogleIdentity(IOptions<GoogleLoginOptions> options)
    {
        // Sem conferir para quem a credencial foi feita, a de qualquer outro site com login do Google entraria aqui.
        _settings = new GoogleJsonWebSignature.ValidationSettings { Audience = new[] { options.Value.ClientId! } };
    }

    public async Task<GoogleAccount?> VerifyAsync(string credential)
    {
        try
        {
            // Confere a assinatura do Google, o prazo, o emissor e o aplicativo.
            var payload = await GoogleJsonWebSignature.ValidateAsync(credential, _settings);
            if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email)) return null;
            return Account(payload.Subject, payload.Email, payload.HostedDomain);
        }
        catch (InvalidJwtException)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            throw new AppException("Não foi possível falar com o Google agora. Tente de novo ou entre com e-mail e senha.",
                StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>
    /// Uma conta Google pode usar um e-mail de outro servico (Hotmail): ele foi conferido so quando a conta foi criada, e o
    /// Google nao garante que ainda seja da mesma pessoa.
    /// </summary>
    public static GoogleAccount Account(string subject, string email, string? hostedDomain)
    {
        var address = email.Trim().ToLowerInvariant();
        return new GoogleAccount(subject, address, address.EndsWith("@gmail.com") || !string.IsNullOrEmpty(hostedDomain));
    }
}
