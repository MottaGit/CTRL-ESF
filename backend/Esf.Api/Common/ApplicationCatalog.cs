using Esf.Api.Domain;

namespace Esf.Api.Common;

/// <summary>
/// Perguntas fixas da inscricao de voluntarios: a fonte unica do formulario publico (a tela recebe esta lista), da
/// validacao do envio e da nota de encaixe por area (ApplicationScoring). As chaves vao para o banco: nao renomeie
/// uma chave em uso; troque so o texto. Chave que sai do catalogo some da ficha das inscricoes antigas.
/// </summary>
public static class ApplicationCatalog
{
    public record Item(string Key, string Label, ApplicationArea? Area = null);

    public record Pair(string Key, string Left, string Right);

    public record Cause(string Key, string Name, string Description, string Color);

    public static readonly string[] EducationLevels =
        { "Ensino médio", "Técnico", "Graduação", "Especialização ou MBA", "Mestrado", "Doutorado" };

    public static readonly string[] EducationStatuses = { "Em andamento", "Concluída" };

    public static readonly string[] Sources =
        { "Instagram", "LinkedIn", "Site", "Indicação de alguém", "Evento ou palestra", "Outro" };

    /// <summary>Frente de contribuicao: o nome, o que se faz nela e a area (que nao aparece para o candidato).</summary>
    public record Way(string Key, string Name, string Description, ApplicationArea Area);

    /// <summary>Passo 2: frentes, duas por area. A pessoa escolhe uma ou duas; a primeira e a principal.</summary>
    public static readonly Way[] Ways =
    {
        new("projetos", "Projetos e engenharia", "Projetos técnicos, estudos e soluções de engenharia.", ApplicationArea.Projetos),
        new("campo", "Campo e execução", "Visitas, levantamentos, acompanhamento e obras.", ApplicationArea.Projetos),
        new("educacao", "Educação e formação", "Oficinas, capacitações e atividades educativas.", ApplicationArea.Pessoas),
        new("comunidades", "Comunidades e mobilização", "Contato com comunidades, associações e voluntários.", ApplicationArea.Pessoas),
        new("gestao", "Gestão e organização", "Planejamento, equipes, processos e administração interna.", ApplicationArea.Administrativo),
        new("comunicacao", "Comunicação e eventos", "Design, conteúdo, redes sociais e organização de eventos.", ApplicationArea.Comunicacao),
        new("parcerias", "Parcerias e captação", "Empresas, instituições, editais e recursos.", ApplicationArea.Comunicacao),
        new("tecnologia", "Tecnologia e inovação", "Sistemas, programação, dados e automação.", ApplicationArea.Administrativo)
    };

    /// <summary>Quantas frentes a pessoa pode escolher.</summary>
    public const int MaxWays = 2;

    /// <summary>
    /// Passo 2, "Disponibilidade e compromisso": o que o voluntariado pede de fato. Toda resposta vale; a equipe ve o
    /// "Depende" e o "Não" na ficha.
    /// </summary>
    public static readonly Item[] Commitments =
    {
        new("permanencia", "Assumir um compromisso com o ESF por pelo menos 6 meses?")
    };

    public static readonly string[] CommitmentAnswers = { "Sim", "Depende", "Não" };

    /// <summary>Pares do passo 3 (escala de 0 a 4: 0 = todo o lado esquerdo, 2 = tanto faz).</summary>
    public static readonly Pair[] Pairs =
    {
        new("executar", "Executar na prática", "Planejar e analisar"),
        new("escopo", "Focar em uma tarefa", "Coordenar várias frentes"),
        new("publico", "Contato com comunidades e parceiros", "Apoio à equipe interna"),
        new("criar", "Criar soluções novas", "Aprimorar soluções existentes"),
        new("autonomia", "Seguir orientações definidas", "Ter autonomia para decidir")
    };

    /// <summary>Papel no grupo (exatamente dois), dois por area, inspirados nos papeis de equipe de Belbin.</summary>
    public static readonly Item[] GroupRoles =
    {
        new("organiza", "Organiza e divide as tarefas", ApplicationArea.Pessoas),
        new("ideias", "Traz ideias novas", ApplicationArea.Comunicacao),
        new("mao", "Põe a mão na massa", ApplicationArea.Projetos),
        new("tecnica", "Resolve a parte técnica", ApplicationArea.Projetos),
        new("riscos", "Analisa e aponta riscos", ApplicationArea.Administrativo),
        new("clima", "Cuida do clima do grupo", ApplicationArea.Pessoas),
        new("fora", "Faz contato com quem é de fora", ApplicationArea.Comunicacao),
        new("prazos", "Garante prazo e acabamento", ApplicationArea.Administrativo)
    };

    /// <summary>Quantos papeis no grupo a pessoa escolhe.</summary>
    public const int GroupRoleCount = 2;

    /// <summary>Experiencia de lideranca (passo 4). A primeira opcao e "nunca liderou".</summary>
    public static readonly string[] LeadDone =
    {
        "Ainda não tive essa experiência.",
        "Já coordenei atividades ou pequenos grupos.",
        "Já liderei equipes, projetos ou iniciativas."
    };

    /// <summary>Habilidades do passo 4, tres por area. Nivel: 1 ja fiz, 2 faco bem, 3 posso ensinar.</summary>
    public static readonly Item[] Skills =
    {
        new("cad", "Desenho técnico e CAD", ApplicationArea.Projetos),
        new("orcamento", "Orçamentos e planejamento", ApplicationArea.Projetos),
        new("execucao", "Execução e acompanhamento de obras", ApplicationArea.Projetos),
        new("processos", "Gestão de projetos e processos", ApplicationArea.Administrativo),
        new("planilhas", "Planilhas e análise de dados", ApplicationArea.Administrativo),
        new("financas", "Finanças e prestação de contas", ApplicationArea.Administrativo),
        new("entrevistas", "Entrevistas e facilitação de oficinas", ApplicationArea.Pessoas),
        new("mobilizacao", "Mobilização comunitária", ApplicationArea.Pessoas),
        new("negociar", "Negociação e parcerias", ApplicationArea.Pessoas),
        new("design", "Design gráfico", ApplicationArea.Comunicacao),
        new("video", "Fotografia e vídeo", ApplicationArea.Comunicacao),
        new("social", "Redação e redes sociais", ApplicationArea.Comunicacao)
    };

    public static readonly string[] SkillLevels = { "", "já fiz", "faço bem", "posso ensinar" };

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
