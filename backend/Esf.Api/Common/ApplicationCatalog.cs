using Esf.Api.Domain;

namespace Esf.Api.Common;

/// <summary>
/// Perguntas fixas da inscricao de voluntarios: a fonte unica do formulario publico (a tela recebe esta lista), da
/// validacao do envio e da nota de encaixe por area (ApplicationScoring). As chaves vao para o banco: nao renomeie
/// uma chave em uso; troque so o texto.
/// </summary>
public static class ApplicationCatalog
{
    public record Item(string Key, string Label, ApplicationArea? Area = null);

    public record Pair(string Key, string Left, string Right);

    public record Cause(string Key, string Name, string Description, string Color);

    public static readonly string[] EducationLevels = { "Ensino médio", "Técnico", "Graduação", "Pós-graduação" };

    public static readonly string[] EducationStatuses = { "Concluída", "Em andamento" };

    public static readonly string[] Sources =
        { "Instagram", "LinkedIn", "Site", "Indicação de alguém", "Evento ou palestra", "Outro" };

    /// <summary>Tarefas do passo 2: tres por area, intercaladas. A area nao aparece para o candidato.</summary>
    public static readonly Item[] Tasks =
    {
        new("visita", "visitar o local de um projeto para medir, fotografar e entender o problema", ApplicationArea.Projetos),
        new("selecao", "entrevistar candidatos e ajudar a escolher quem entra no ESF", ApplicationArea.Pessoas),
        new("redes", "contar nas redes sociais o que um projeto mudou na vida das pessoas", ApplicationArea.Comunicacao),
        new("financas", "cuidar do dinheiro de um projeto: orçamento, gastos e comprovantes", ApplicationArea.Administrativo),
        new("desenho", "desenhar a solução técnica: plantas, detalhes e modelo 3D", ApplicationArea.Projetos),
        new("acolher", "acolher quem acabou de chegar e acompanhar como cada voluntário está", ApplicationArea.Pessoas),
        new("parcerias", "conseguir empresas parceiras que doem material, serviço ou dinheiro", ApplicationArea.Comunicacao),
        new("contratos", "revisar um contrato e apontar o que pode dar problema", ApplicationArea.Administrativo),
        new("obra", "acompanhar a obra junto com quem está construindo", ApplicationArea.Projetos),
        new("treinamento", "montar um treinamento para a equipe aprender algo novo", ApplicationArea.Pessoas),
        new("eventos", "organizar um evento: lugar, convidados e equipe do dia", ApplicationArea.Comunicacao),
        new("organizacao", "manter em dia as planilhas, os documentos e os prazos da ONG", ApplicationArea.Administrativo)
    };

    /// <summary>Rotulo curto de cada tarefa (resumo na ficha e na pagina de acompanhamento).</summary>
    public static readonly Dictionary<string, string> TaskShort = new()
    {
        ["visita"] = "Visita técnica", ["selecao"] = "Seleção", ["redes"] = "Redes sociais",
        ["financas"] = "Finanças do projeto", ["desenho"] = "Desenho técnico", ["acolher"] = "Acolher voluntários",
        ["parcerias"] = "Parcerias", ["contratos"] = "Contratos", ["obra"] = "Acompanhar obra",
        ["treinamento"] = "Treinamento", ["eventos"] = "Eventos", ["organizacao"] = "Organização da ONG"
    };

    /// <summary>Pares do passo 3 (escala de 0 a 4: 0 = todo o lado esquerdo, 2 = tanto faz).</summary>
    public static readonly Pair[] Pairs =
    {
        new("campo", "No campo, com a mão na massa", "No computador, com calma"),
        new("escopo", "Fazer muito bem uma parte", "Coordenar o todo"),
        new("publico", "Falar com gente de fora", "Trabalhar dentro da equipe"),
        new("criar", "Criar algo do zero", "Melhorar o que já existe"),
        new("ritmo", "Entregas com começo e fim", "Uma rotina que se repete")
    };

    /// <summary>Papel no grupo (ate dois), cada um ligado a uma area.</summary>
    public static readonly Item[] GroupRoles =
    {
        new("organiza", "Organiza e divide as tarefas", ApplicationArea.Pessoas),
        new("ideias", "Puxa as ideias", ApplicationArea.Comunicacao),
        new("tecnica", "Resolve a parte técnica", ApplicationArea.Projetos),
        new("pessoas", "Cuida das pessoas", ApplicationArea.Pessoas),
        new("registra", "Registra e documenta", ApplicationArea.Administrativo),
        new("fora", "Fala com quem é de fora", ApplicationArea.Comunicacao),
        new("apresenta", "Apresenta o resultado", ApplicationArea.Comunicacao)
    };

    public static readonly string[] LeadDone =
        { "Ainda não", "Só em trabalho de aula", "Sim, um grupo pequeno", "Sim, uma equipe ou área" };

    public static readonly string[] LeadInterest = { "Sim, desde já", "Daqui a um tempo", "Prefiro não" };

    /// <summary>Habilidades do passo 4, em grupos (um por area). Nivel: 1 ja fiz, 2 faco bem, 3 posso ensinar.</summary>
    public static readonly Item[] Skills =
    {
        new("cad", "Desenho técnico e projeto (CAD, 3D)", ApplicationArea.Projetos),
        new("orcamento", "Orçamento e lista de materiais", ApplicationArea.Projetos),
        new("execucao", "Acompanhar ou executar obra", ApplicationArea.Projetos),
        new("cronograma", "Planejar cronograma e prazos", ApplicationArea.Projetos),
        new("entrevistas", "Entrevistar e selecionar", ApplicationArea.Pessoas),
        new("ensinar", "Ensinar ou dar oficina", ApplicationArea.Pessoas),
        new("mediar", "Mediar conversas difíceis", ApplicationArea.Pessoas),
        new("processos", "Organizar processos e documentar", ApplicationArea.Pessoas),
        new("design", "Criar artes e identidade visual", ApplicationArea.Comunicacao),
        new("video", "Fotografar e editar vídeo", ApplicationArea.Comunicacao),
        new("textos", "Escrever textos e roteiros", ApplicationArea.Comunicacao),
        new("social", "Cuidar de redes sociais", ApplicationArea.Comunicacao),
        new("negociar", "Negociar e fechar parcerias", ApplicationArea.Comunicacao),
        new("producao", "Produzir eventos", ApplicationArea.Comunicacao),
        new("planilhas", "Planilhas e controle de dados", ApplicationArea.Administrativo),
        new("financas", "Finanças e contabilidade", ApplicationArea.Administrativo),
        new("juridico", "Contratos e leis", ApplicationArea.Administrativo),
        new("editais", "Escrever e prestar contas de editais", ApplicationArea.Administrativo)
    };

    public static readonly string[] SkillLevels = { "", "já fiz", "faço bem", "posso ensinar" };

    /// <summary>Registros e recursos que importam (assinatura de ART/RRT, atos de advogado, ir as visitas).</summary>
    public static readonly Item[] Credentials =
    {
        new("crea", "Registro no CREA", ApplicationArea.Projetos),
        new("cau", "Registro no CAU", ApplicationArea.Projetos),
        new("oab", "Inscrição na OAB", ApplicationArea.Administrativo),
        new("contabil", "Formação em contabilidade", ApplicationArea.Administrativo),
        new("carro", "CNH e carro para ir às visitas")
    };

    /// <summary>Causas do passo 5: a pessoa escolhe exatamente duas, a primeira e a principal.</summary>
    public static readonly Cause[] Causes =
    {
        new("educacao", "Educação", "Acesso ao ensino, ciência, tecnologia e inclusão digital", "teal"),
        new("meio-ambiente", "Meio ambiente", "Natureza, clima, energia limpa e preparo para desastres", "green"),
        new("moradia", "Moradia", "Casa digna, água, saneamento, energia e mobilidade", "amber"),
        new("inclusao", "Inclusão", "Direitos humanos, diversidade, acessibilidade e menos desigualdade", "purple"),
        new("saude", "Saúde", "Saúde física e mental, alimentação e bem-estar", "red"),
        new("trabalho", "Trabalho e renda", "Emprego, empreendedorismo, capacitação e economia local", "blue"),
        new("animal", "Causa animal", "Proteção, acolhimento e combate aos maus-tratos", "orange"),
        new("cultura", "Cultura e esporte", "Arte, esporte, lazer e comunidades mais unidas", "pink")
    };

    public static readonly string[] Hours = { "2 a 4 h", "4 a 6 h", "6 a 9 h", "10 h ou +" };

    public static readonly string[] Modes = { "Presencial", "Tanto faz", "A distância" };

    /// <summary>Funcoes do organograma que cada area costuma ocupar (sugestao na ficha da equipe).</summary>
    public static readonly Dictionary<ApplicationArea, string> AreaRoles = new()
    {
        [ApplicationArea.Projetos] = "Voluntário técnico, Project Lead, Qualidade e Impacto",
        [ApplicationArea.Pessoas] = "Recrutamento e Onboarding, Treinamento e Engajamento, Processos",
        [ApplicationArea.Comunicacao] = "Conteúdo e Design, Parcerias e Editais, Eventos",
        [ApplicationArea.Administrativo] = "Controle Financeiro, Jurídico e Conformidade"
    };

    public static string AreaName(ApplicationArea area) => area switch
    {
        ApplicationArea.Comunicacao => "Comunicação",
        _ => area.ToString()
    };
}
