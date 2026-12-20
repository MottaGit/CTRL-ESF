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

    /// <summary>Forma de contribuir: o nome curto, o que se faz nela e a area (que nao aparece para o candidato).</summary>
    public record Way(string Key, string Name, string Description, ApplicationArea Area);

    /// <summary>Passo 2: formas de contribuir, duas por area, intercaladas. A pessoa escolhe de uma a tres.</summary>
    public static readonly Way[] Ways =
    {
        new("campo", "Ir a campo", "Visitar comunidades, medir, fotografar e acompanhar a obra", ApplicationArea.Projetos),
        new("pessoas", "Cuidar das pessoas", "Receber quem chega, acompanhar e treinar os voluntários", ApplicationArea.Pessoas),
        new("historias", "Contar as histórias", "Fotos, vídeos, textos e redes sociais dos projetos", ApplicationArea.Comunicacao),
        new("dinheiro", "Cuidar do dinheiro", "Orçamento, gastos, comprovantes e prestação de contas", ApplicationArea.Administrativo),
        new("solucao", "Projetar a solução", "Desenhar, orçar e planejar o que vai ser construído", ApplicationArea.Projetos),
        new("selecao", "Montar as equipes", "Divulgar vagas, entrevistar e organizar quem faz o quê", ApplicationArea.Pessoas),
        new("parcerias", "Buscar parceiros", "Empresas, doações, editais e eventos que trazem recursos", ApplicationArea.Comunicacao),
        new("ordem", "Manter a ONG em ordem", "Documentos, contratos, prazos e planilhas em dia", ApplicationArea.Administrativo)
    };

    /// <summary>Quantas formas de contribuir a pessoa pode escolher.</summary>
    public const int MaxWays = 3;

    /// <summary>
    /// Passo 2, "Na prática": o que o voluntariado pede de fato, para alinhar antes da conversa. Toda resposta vale;
    /// a equipe ve o "Depende" e o "Não" na ficha.
    /// </summary>
    public static readonly Item[] Commitments =
    {
        new("reuniao", "Uma reunião por semana com a sua equipe, quase sempre à noite e on-line"),
        new("campo", "Ir a uma comunidade de vez em quando, às vezes no fim de semana"),
        new("entregas", "Assumir uma entrega com prazo e avisar a equipe se travar"),
        new("permanencia", "Ficar pelo menos 6 meses")
    };

    public static readonly string[] CommitmentAnswers = { "Sim", "Depende", "Não" };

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
