using Esf.Api.Common;
using Esf.Api.Dtos;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Esf.Api.Controllers;

/// <summary>Configuracoes › Assistente: a conta com que um agente de IA trabalha sozinho no nucleo.</summary>
[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/ai-assistant")]
public class AiAssistantController : ControllerBase
{
    private readonly AiAssistantService _assistant;
    private readonly McpOptions _options;

    public AiAssistantController(AiAssistantService assistant, IOptions<McpOptions> options)
    {
        _assistant = assistant;
        _options = options.Value;
    }

    [HttpGet]
    public Task<AiAssistantDto> Get() => _assistant.GetAsync(Url());

    /// <summary>Muda so o que veio (nome, orientacoes); na primeira vez, cria o assistente.</summary>
    [HttpPatch]
    public async Task<AiAssistantDto> Update(UpdateAiAssistantRequest request)
    {
        await _assistant.SaveAsync(request);
        return await _assistant.GetAsync(Url());
    }

    // Mesmo servidor com outro final: a IA de quem ja se conectou como pessoa aceita como uma segunda conexao.
    private new string Url() => Mcp.McpUrls.From(_options, Request).AssistantMcp;
}
