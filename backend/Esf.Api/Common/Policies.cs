namespace Esf.Api.Common;

/// <summary>
/// Autorizacao: dois niveis de politica sobre os tres perfis de cada nucleo, mais a gestao nacional. As regras ficam no
/// Program.cs; as de Recruitment e Mcp, nos modulos delas (Modules/).
/// Administrador: tudo no nucleo. Coordenador: gestao de projetos e dados. Usuario: participa e atualiza execucao.
/// </summary>
public static class Policies
{
    /// <summary>Criar/editar/arquivar projetos, voluntarios e indicadores.</summary>
    public const string ManageProjects = "ManageProjects";

    /// <summary>Gestao de usuarios e dados institucionais.</summary>
    public const string AdminOnly = "AdminOnly";

    /// <summary>Gestao nacional: nucleos, indicadores nacionais e numeros consolidados (sem dados pessoais dos nucleos).</summary>
    public const string National = "National";

    /// <summary>Candidaturas de voluntarios: administrador do nucleo ou quem tem a permissao de recrutamento.</summary>
    public const string Recruitment = "Recruitment";

    /// <summary>Servidor MCP (/mcp): so com chave de acesso para IA (AiKeyAuthentication), nunca com o JWT da tela.</summary>
    public const string Mcp = "Mcp";
}
