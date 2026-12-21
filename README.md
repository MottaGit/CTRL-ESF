# CTRL ESF

Plataforma de gestão dos núcleos da **Engenheiros Sem Fronteiras (ESF)**. Reúne num só lugar os projetos sociais de
cada núcleo (andamento, tarefas, voluntários, indicadores, arquivos e relatórios) e dá à gestão nacional uma visão
consolidada de todos eles.

É uma aplicação web online, hospedada no **Microsoft Azure**. Basta um navegador, no computador ou no celular, e um
acesso liberado pelo núcleo.

## Principais funcionalidades

- **Início:** as tarefas, os itens de checklist, os projetos e os aniversariantes de quem está logado.
- **Projetos:** status, prazo, responsável, equipe, localização e mapa. Cada projeto tem registros de andamento (texto
  e fotos), tarefas, indicadores, horas lançadas e arquivos.
- **Agenda:** ícone de calendário no topo de toda tela (também no celular). Mês ou semana com os prazos das
  tarefas e o início e a previsão de término dos projetos abertos (atrasado em vermelho); "Minhas" mostra só as tarefas
  e os projetos da pessoa, e uma etiqueta filtra as duas coisas. Arrastar uma tarefa para outro dia muda o prazo (com
  Desfazer), o "+" de um dia cria uma tarefa com aquele prazo, e as sem prazo ficam embaixo para ganhar um dia. Como
  não tem item no menu, mostra acima do título a tela de onde foi aberta, e o próprio ícone volta para ela.
  Endereço `/agenda` (`?de`, `?escala=semana`, `?dia`, `?etiqueta`, `?tarefa`); o antigo
  `/tarefas?visao=calendario` leva para lá.
- **Programas:** agrupam projetos parecidos (ex.: banheiros, hortas comunitárias), com modelo de projeto, parceiros,
  metas e resultados somados. O programa é opcional; o projeto sem programa escolhe o próprio ícone e cor.
- **Tarefas:** dos projetos e dos setores do núcleo, em lista ou quadro (kanban, com criação rápida no fim da
  coluna), com responsável, prazo, etiquetas, checklist (cada item com responsável e prazo, e "Virar tarefa"), anexos,
  comentários com menção e linha do tempo do que mudou. Filtros na URL: `?setor` e `?etiqueta` (pelo id; o
  `?setor=Nome` dos links antigos ainda vale), além de projeto, programa, responsável e recorte.
  "Nova tarefa" em qualquer tela (tecla C); responsável, prazo e urgência mudam pelo "⋯" da linha ou do cartão.
  Tarefa se arquiva (com Desfazer) e volta pelo filtro "Arquivadas"; só a coordenação exclui de vez, e só a
  arquivada. A aba Tarefas do projeto resume e abre a tela Tarefas filtrada pelo projeto.
  Tarefa aberta: título, descrição, checklist, anexos e atividade à esquerda; à direita, status e "Concluir" no topo
  e as propriedades em linhas (Responsável, Prazo, Projeto, Setor, Etiquetas, Prioridade), cada uma editada no lugar
  e gravada na hora. Projeto e setor são campos separados: a tarefa pode ter os dois, só um ou nenhum (a nova sem
  projeto vai para o setor de quem cria). "Seguir" fica no cabeçalho, ao lado do "⋯".
- **Etiquetas e setores:** cada núcleo tem a própria lista de etiquetas (nome e cor), e uma tarefa ou um projeto
  pode ter várias. O campo Etiquetas da tarefa e do projeto abre um painel
  (como o do Trello) com todas as do núcleo: busca, marca e desmarca, e qualquer pessoa cria uma nova ali, com a cor,
  ou renomeia, troca a cor e exclui pelo lápis de cada uma. A etiqueta aparece nos cartões e nas listas
  e filtra Tarefas, Projetos e Agenda. Visita à obra ou à família é uma tarefa com a etiqueta "Visita". Os setores
  (Comunicação, Pessoas…) são as equipes do núcleo, também com cor: cada voluntário e cada tarefa sem projeto ficam
  num deles (ou em nenhum). A coordenação cria, renomeia, troca a cor e exclui setores em Configurações › Setores (e as
  etiquetas também em › Etiquetas, além do painel da tarefa); excluir tira de quem usava, sem apagar tarefa, projeto nem pessoa. Núcleo novo
  começa com os sete setores de antes (Projetos, Jurídico, Pessoas, Comunicação, Qualidade, Financeiro e Gestão).
- **Voluntários:** cadastro por setor, situação e competências, histórico de entrada e saída, horas de voluntariado,
  termo de adesão assinado online e certificado em PDF.
- **Inscrição de voluntários:** um link contínuo por núcleo (`/inscricao/{código}`), sem data de fim: a equipe só
  pausa, retoma ou troca o link (o antigo deixa de funcionar). O formulário tem seis passos: contato, formação
  (do ensino médio ao doutorado) e bairro; até duas das oito frentes em ordem de preferência, horas por semana, turnos
  livres e o compromisso de 6 meses (Sim / Depende / Não); jeito de trabalhar (cinco pares) e os dois papéis que a
  pessoa costuma ter num grupo; habilidades em três níveis (já fiz, faço bem, posso ensinar) e se já liderou; duas
  causas, voluntariado anterior e o que gosta de fazer fora do trabalho; e duas perguntas abertas. Guarda rascunho no
  aparelho e devolve um link
  secreto de acompanhamento (`/candidatura/{segredo}`): a pessoa vê a etapa (Inscrição → Triagem → Entrevista →
  Resultado), o recado da equipe e a data da conversa, corrige e-mail e WhatsApp e pode desistir. Ela nunca vê nota.
  A equipe abre **Candidaturas** (menu, com o número de novas): lista por etapa (`?etapa`) e busca (`?busca`), e a
  ficha com "Onde encaixa" (Projetos, Pessoas, Comunicação, Administrativo, em % do máximo possível, com os motivos),
  jeito, compromisso, respostas e histórico (as inscrições antigas mantêm o que responderam às perguntas que saíram:
  liderar no ESF, registros profissionais, presencial ou a distância). "Aprovar e criar cadastro" cria o voluntário (ou reativa quem já tinha o mesmo
  e-mail). Quem não entra é anonimizado 12 meses depois. Veem a tela o Administrador e quem tem a caixa "Cuida das
  candidaturas de voluntários" no usuário (Configurações › Usuários).
- **Indicadores:** números de resultado de cada projeto, incluindo os indicadores nacionais, obrigatórios em todos.
- **Arquivos:** documentos e fotos de cada projeto e autorização de imagem dos beneficiários.
- **Relatórios em PDF:** por programa, período e projetos, em versão resumida ou completa.
- **Página pública do programa:** link só de leitura para parceiros e financiadores.
- **Gestão nacional:** painel com os números agregados de todos os núcleos, sem acesso a dados pessoais.
- **Planilhas:** exportação e importação de projetos e voluntários em Excel.
- **Google Drive:** cópia automática dos arquivos e registros para o Drive compartilhado do núcleo.
- **Conexão com IA:** Claude ou ChatGPT podem consultar e atualizar a plataforma, com as permissões de quem conectou.
- **Avisos:** no sininho, sem e-mail. Cada pessoa segue tarefas e projetos (quem cria, comenta ou é responsável segue
  a tarefa sozinho; o responsável pelo projeto segue o projeto) e recebe os comentários, conclusões, bloqueios e
  tarefas novas deles. Uma rotina do servidor, de hora em hora, cria os lembretes de prazo (hoje e amanhã) e o aviso
  de atraso, mesmo para quem não abre a plataforma.
- **Também:** busca geral, histórico de alterações, uso no celular (janelas em tela cheia, que o "voltar" do aparelho
  fecha), consulta sem internet, aviso de versão nova (faixa com "Atualizar" quando a plataforma é publicada com a
  aba aberta) e privacidade conforme a LGPD (aceite dos termos e anonimização de voluntários).

## Núcleos e perfis de acesso

Vários núcleos (Porto Alegre, Curitiba…) usam a mesma plataforma, e cada um só enxerga os próprios dados.

| Perfil | O que pode fazer |
| --- | --- |
| **Administrador** | tudo no núcleo, inclusive usuários, configurações e exclusão de projetos |
| **Coordenador** | criar e editar projetos, programas, voluntários, indicadores e setores; dar acesso a voluntários; excluir de vez tarefas arquivadas |
| **Usuário** | consultar o núcleo; criar, atualizar e arquivar tarefas; criar, renomear e excluir etiquetas; registros de andamento, indicadores e arquivos |
| **Recrutamento** (caixa no usuário) | Candidaturas: ler as inscrições, mudar a etapa, aprovar e cuidar do link (o Administrador já pode) |
| **Gestão nacional** | área Nacional: núcleos, indicadores nacionais e painel consolidado |

## Tecnologia

- **Frontend:** React + TypeScript (Vite)
- **Backend:** ASP.NET Core 10 Web API + Entity Framework Core 10
- **Banco de dados:** PostgreSQL 16
- **Hospedagem:** Microsoft Azure

## Desenvolvimento

Requisitos: .NET SDK 10, Node.js 24+ e um PostgreSQL acessível.

```bash
cd backend/Esf.Api && dotnet run              # API em http://localhost:5080
cd frontend && npm install && npm run dev     # site em http://localhost:5173
cd backend && dotnet test                     # testes
```

Ao iniciar, a API aplica as migrações do banco. Com o banco vazio, cria dados de demonstração (desligue com
`Seed__Enabled=false` em produção). Arquitetura e convenções de código estão em [CLAUDE.md](CLAUDE.md).

## Deploy no Azure

A hospedagem é o Azure Container Apps (`esf-api` interna e `esf-web` pública), com PostgreSQL Flexible Server e
Container Registry, todos no grupo `rg-ctrl-esf`. O workflow [`deploy-azure.yml`](.github/workflows/deploy-azure.yml)
publica sozinho quando o CI da `main` fica verde: constrói as duas imagens no registry (marcadas com o commit) e troca
a imagem dos dois apps. Também roda a mão em Actions › Deploy Azure.

Configuração única, no Cloud Shell do portal do Azure (login por OIDC, sem senha guardada no GitHub):

```bash
SUB=$(az account show --query id -o tsv)
APPID=$(az ad app create --display-name esf-ctrl-github-deploy --query appId -o tsv)
az ad sp create --id $APPID
az ad app federated-credential create --id $APPID --parameters '{"name":"github-main-ids","issuer":"https://token.actions.githubusercontent.com","subject":"repo:MottaGit@66978224/CTRL-ESF@1498568642:ref:refs/heads/main","audiences":["api://AzureADTokenExchange"]}'
az role assignment create --assignee $APPID --role Contributor --scope /subscriptions/$SUB/resourceGroups/rg-ctrl-esf
echo "AZURE_CLIENT_ID=$APPID  AZURE_TENANT_ID=$(az account show --query tenantId -o tsv)  AZURE_SUBSCRIPTION_ID=$SUB"
```

O GitHub se apresenta ao Azure com os números da conta e do repositório no subject
(`repo:MottaGit@66978224/CTRL-ESF@1498568642:ref:refs/heads/main`), e a credencial precisa ter esse mesmo texto; com
`repo:MottaGit/CTRL-ESF:...` o login falha com `AADSTS700213` ("No matching federated identity record"). O subject
certo aparece nessa mensagem de erro do passo "Login no Azure".

No GitHub, em Settings › Secrets and variables › Actions, crie os secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` e
`AZURE_SUBSCRIPTION_ID` com os valores impressos. Os nomes dos recursos ficam no bloco `env` do workflow. Variáveis da
API (banco, chave do login, endereços) vivem no próprio Container App, não no repositório.
