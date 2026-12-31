# CTRL ESF

Plataforma de gestão dos núcleos da **Engenheiros Sem Fronteiras (ESF)**. Reúne num só lugar os projetos sociais de
cada núcleo (andamento, tarefas, voluntários, indicadores, arquivos e relatórios) e dá à gestão nacional uma visão
consolidada de todos eles.

É uma aplicação web online, hospedada no **Microsoft Azure**. Basta um navegador, no computador ou no celular, e um
acesso liberado pelo núcleo.

**Como foi construído:** [arquitetura](#arquitetura) · [fluxos de dados](#fluxos-de-dados) ·
[decisões técnicas](#decisões-técnicas)

## Principais funcionalidades

- **Início:** o dia de quem está logado. No topo, uma frase com as tarefas vencidas ou a próxima a vencer; a
  coordenação lê ali também as tarefas atrasadas e bloqueadas e os projetos parados do núcleo, cada número com link para
  a lista. **Para fazer** junta as tarefas e os itens de checklist da pessoa, pelo prazo. **Diário dos seus projetos**
  mostra, do registro mais recente para o mais antigo, o que foi escrito por último em cada projeto (com a foto, se
  houver), quem escreveu e quando; embaixo, uma faixa com um trecho por tarefa, na cor da situação, e em palavras quantas
  estão concluídas, o que está atrasado ou bloqueado e o término previsto. O nome aparece sem o programa na frente
  ("Banheiro Direito da Gente - Sra. Beatriz" vira "Sra. Beatriz"). Ao lado, os aniversários e, para a coordenação, quem
  está sem tarefa.
- **Menu lateral:** as seções e, embaixo, "Seus projetos": até 6 dos que estão em planejamento ou andamento e em que a
  pessoa é responsável ou está na equipe (os outros em "Todos os seus"). Configurações fica no pé, só para a coordenação.
- **Tema claro ou escuro:** no menu da conta (a foto, no canto de cima): Claro, Escuro ou Do aparelho, que é o padrão e
  acompanha o celular ou o computador. A escolha fica no aparelho e vale também para o login e as páginas públicas.
  Impressão e PDF saem sempre claros.
- **Projetos:** status, prazo, responsável, equipe, localização e mapa. Cada projeto tem registros de andamento (texto
  e fotos), tarefas, indicadores, horas lançadas e arquivos. A busca da tela, como a geral, não diferencia acento nem
  maiúscula ("agua" acha "Água").
- **Duas pessoas no mesmo cadastro:** ao editar projeto, tarefa, voluntário, programa ou indicador, só o que a pessoa
  mudou é gravado. Quem salva por último não desfaz o que a outra escreveu em outro campo.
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
  e gravada na hora. Só o campo trocado é gravado, então duas pessoas podem mexer na mesma tarefa sem uma desfazer o
  que a outra mudou. Projeto e setor são campos separados: a tarefa pode ter os dois, só um ou nenhum (a nova sem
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
  termo de adesão assinado online e certificado em PDF. As observações, o bairro, o deslocamento e os turnos só
  aparecem para a coordenação e para a própria pessoa.
- **Acessos:** a pessoa entra por um link de primeiro acesso (7 dias, uma vez), em que cria a senha (mínimo de 8
  caracteres). A coordenação dá o acesso um a um, na página do voluntário, ou em lote, em Configurações › Acessos ›
  Acesso em lote: escolhe as pessoas e sai um link para cada, com o motivo ao lado de quem ficou sem (sem e-mail,
  e-mail já usado). O perfil de administrador só se dá um a um, e ninguém gera link para um acesso com mais permissão
  que o próprio (administrador, candidaturas ou gestão nacional), porque com o link se cria a senha; a mesma regra
  vale para trocar o e-mail de um acesso, que é o login. Desativar o acesso, trocar a senha ou mudar o perfil vale na
  hora, em todos os aparelhos.
- **Entrar com o Google:** opcional, ao lado do e-mail e senha na tela de entrada e no link de primeiro acesso. Entra
  só quem a coordenação já deu acesso, pelo mesmo e-mail do cadastro; ninguém ganha conta sozinho. Serve de primeiro
  acesso, sem criar senha (a política é aceita em seguida). O e-mail precisa ser um Gmail ou de um domínio no Google
  Workspace. A primeira conta Google usada fica ligada ao acesso: outra com o mesmo e-mail é recusada até a pessoa usar
  um link novo ou o e-mail do cadastro mudar.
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
  e-mail). Quem não entra é anonimizado 12 meses depois da última mudança de etapa, mesmo que a candidatura tenha ficado
  parada. Veem a tela o Administrador e quem tem a caixa "Cuida das
  candidaturas de voluntários" no usuário (Configurações › Acessos).
- **Indicadores:** números de resultado de cada projeto, incluindo os indicadores nacionais, obrigatórios em todos.
- **Arquivos:** documentos e fotos de cada projeto e autorização de imagem dos beneficiários.
- **Relatórios em PDF:** por programa, período e projetos, em versão resumida ou completa.
- **Página pública do programa:** link só de leitura para parceiros e financiadores.
- **Gestão nacional:** painel com os números agregados de todos os núcleos, sem acesso a dados pessoais.
- **Planilhas:** exportação e importação de projetos e voluntários em Excel.
- **Google Drive:** cópia automática dos arquivos e registros para o Drive compartilhado do núcleo.
- **Conexão com IA:** Claude ou ChatGPT podem consultar e atualizar a plataforma, com as permissões de quem conectou.
  Nas tarefas, a IA faz quase tudo o que a tela faz: cria já com checklist (cada passo com responsável e prazo) e
  etiquetas, muda situação, prazo, responsável, setor e projeto, comenta mencionando pessoas, arquiva e restaura. Para
  escolher o responsável, vê os voluntários ativos com o setor e a quantidade de tarefas, sem contato nem outro dado
  pessoal; e lê os avisos do sininho de quem conectou. Também registra andamento, lança horas e atualiza indicadores.
  Não exclui nada, não mexe no cadastro de projetos e pessoas e não envia fotos.
- **Assistente do núcleo:** uma conta que só uma IA usa, para um agente que trabalha sozinho (cria as tarefas da rotina,
  lembra prazos, cobra nos comentários) sem falar em nome de ninguém: assina "Assistente ESF (IA)". Fica em Configurações
  › Assistente, só para administradores: nome, orientações (o que fazer e não fazer, que ele lê ao começar cada rodada) e
  as IAs ligadas a ele. Quando ele roda, quem define é a IA (no Claude, uma tarefa agendada). Para ligar, o administrador
  usa o endereço da página (o do servidor MCP com `?assistente`) e, na tela Autorizar, escolhe agir como o assistente; ou
  cria uma chave. Ninguém entra na plataforma com essa conta, ela não é voluntário e tem as permissões de um Usuário. A
  ligação cai se quem a fez perder o acesso ou deixar de ser administrador. Duas travas não dependem da IA: não cria
  tarefa com o mesmo título de uma em aberto no mesmo projeto ou setor, e não comenta de novo no mesmo dia numa tarefa em
  que ninguém respondeu.
- **Avisos:** no sininho, sem e-mail. Cada pessoa segue tarefas e projetos (quem cria, comenta ou é responsável segue
  a tarefa sozinho; o responsável pelo projeto segue o projeto) e recebe os comentários, conclusões, bloqueios e
  tarefas novas deles. Uma rotina do servidor, de hora em hora, cria os lembretes de prazo (hoje e amanhã) e o aviso
  de atraso, mesmo para quem não abre a plataforma.
- **Também:** busca geral, histórico de alterações, uso no celular (janelas em tela cheia, que o "voltar" do aparelho
  fecha), consulta sem internet, aviso de versão nova (faixa com "Atualizar" quando a plataforma é publicada com a
  aba aberta) e privacidade conforme a LGPD (aceite dos termos, política pública em `/privacidade` com o contato de
  cada núcleo e anonimização de voluntários, que leva junto a candidatura e o acesso).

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

## Arquitetura

![Arquitetura do CTRL ESF: o esf-web recebe os acessos e repassa para a esf-api, que grava no PostgreSQL e copia para o Google Drive](docs/arquitetura.svg)

São três peças: o site, a API e o banco. Só o `esf-web` recebe tráfego da internet; a API fica numa rede interna, atrás
dele. A tela e as IAs entram por portas diferentes e chegam aos mesmos serviços, então uma regra de negócio existe num
lugar só.

| Onde | O que fica ali |
| --- | --- |
| `backend/Esf.Api/Controllers` | rotas HTTP, permissões e validação da entrada, sem regra de negócio |
| `backend/Esf.Api/Services` | regras de negócio e rotinas em segundo plano |
| `backend/Esf.Api/Modules` | os módulos opcionais, um arquivo cada, com tudo o que registram |
| `backend/Esf.Api/Data` | `EsfDbContext`, migrações e dados de demonstração |
| `backend/Esf.Api/Mcp`, `Drive`, `Reports`, `Spreadsheets` | conversa com o que é de fora: IAs, Google Drive, PDF e Excel |
| `frontend/src/pages`, `components` | telas e componentes, separados por área |
| `frontend/src/api`, `types` | chamadas à API e tipos gerados do contrato dela |

## Fluxos de dados

### Salvar uma alteração

Toda gravação feita na tela segue este caminho. O exemplo é renomear um projeto.

```mermaid
sequenceDiagram
    participant T as Tela (React)
    participant C as Controller
    participant S as ProjectService
    participant D as EsfDbContext
    participant B as PostgreSQL

    T->>C: PATCH /api/projects/{id} com o JWT e só o que mudou
    C->>C: confere o token, o perfil e os campos
    C->>S: UpdateAsync
    S->>D: busca o projeto
    D->>B: SELECT só no núcleo que está no token
    S->>D: SaveChanges
    D->>B: projeto + histórico + aviso do Drive
    S-->>C: projeto atualizado (DTO)
    C-->>T: 200, ou erro no formato { message, errors }
```

O projeto, a linha do histórico e o aviso para o Drive entram na mesma transação: ou tudo é gravado, ou nada. E um
projeto de outro núcleo não aparece nem na busca: a resposta é a mesma de um projeto que não existe (404).

### Gerar um relatório ou uma planilha

Um PDF com muitas fotos demora. A API anota o pedido, responde na hora e monta o arquivo por trás.

```mermaid
sequenceDiagram
    participant T as Tela (React)
    participant A as API
    participant B as PostgreSQL
    participant W as Fila de tarefas<br/>(JobWorker)

    T->>A: POST /api/reports/projects
    A->>B: grava a tarefa na fila
    A-->>T: 202 com o id da tarefa
    A->>W: acorda a fila
    W->>B: pega a próxima tarefa
    loop a cada 1,5 s
        T->>A: GET /api/jobs/{id}
        A-->>T: na fila, gerando ou pronta
    end
    W->>W: monta o PDF como quem pediu
    W->>B: guarda o arquivo por 7 dias
    T->>A: GET /api/jobs/{id}/download
    A-->>T: PDF
```

Se a pessoa fechou a tela, o resultado vira um aviso no sininho. Se o servidor reiniciar no meio, a tarefa volta para a
fila.

### Copiar para o Google Drive

A cópia é de mão única e nunca atrasa quem está usando a plataforma.

```mermaid
sequenceDiagram
    participant S as Serviços
    participant B as PostgreSQL
    participant R as Rotina do Drive
    participant G as Google Drive

    S->>B: grava a foto e o aviso, juntos
    R->>B: lê os avisos e monta a lista de itens pendentes
    R->>G: procura o item pela etiqueta e cria só se faltar
    alt deu certo
        R->>B: guarda o id do item no Drive
    else Google fora do ar ou sem acesso
        R->>B: agenda nova tentativa, com intervalo cada vez maior
    end
```

### Conectar uma IA

Claude e ChatGPT usam o protocolo MCP. A pessoa autoriza numa tela da plataforma, sem entregar a senha ao aplicativo.

```mermaid
sequenceDiagram
    participant I as Claude ou ChatGPT
    participant A as API
    participant P as Pessoa<br/>(tela Autorizar)
    participant B as PostgreSQL

    I->>A: POST /mcp sem token
    A-->>I: 401 com o endereço do login
    I->>A: registra o aplicativo
    I->>P: abre a tela Autorizar
    P->>A: autoriza só consultar, ou consultar e gravar
    A-->>I: código de uso único, válido por 2 minutos
    I->>A: troca o código pelo token (PKCE)
    I->>A: POST /mcp com o token
    A->>B: confere a conexão, o perfil e o núcleo da pessoa
    A->>B: usa os serviços da tela e grava o histórico "via IA"
    A-->>I: resultado
```

## Decisões técnicas

**Um monólito, com um banco só.** Projetos, tarefas, voluntários e relatórios mudam juntos, e uma transação cobre tudo.
Há uma API para publicar e um banco para cuidar. Custo: a separação entre os módulos não é uma barreira que o compilador
imponha, então quem a garante são os testes.

**As regras do núcleo da API não conhecem os módulos opcionais.** Relatórios, planilhas, página pública, candidaturas,
Google Drive e IA se registram em uma linha cada no `Program.cs`. Quando o núcleo precisa de algo deles, como o link da
pasta do Drive, chama uma interface que o módulo atende; sem o módulo, segue funcionando. Um teste lê o código e reprova
qualquer citação fora de uma lista curta de exceções. Custo: as tabelas desses módulos ainda ficam no mesmo
`EsfDbContext`, e as telas deles se removem à parte.

**A separação entre núcleos fica no `EsfDbContext`, não em cada consulta.** Um filtro global do EF Core limita tudo ao
núcleo de quem está logado, então esquecer um `where` não expõe dados de outra cidade. Custo: login, links públicos e
rotinas internas precisam desligar o filtro de propósito. Os testes montam dois núcleos e conferem o que cada um
enxerga, e uma tabela nova sem o filtro reprova.

**A fila de tarefas mora no PostgreSQL.** Não há Redis nem outro serviço para hospedar. Cada tarefa em uso tem um prazo
que o servidor renova; se ele cair, o prazo vence e outra tentativa começa. Custo: as tarefas rodam dentro da API, uma de
cada vez, para dois relatórios grandes não somarem memória.

**O aviso para o Drive é gravado junto com a mudança (*transactional outbox*).** Chamar o Google durante o salvamento
deixaria a plataforma presa a ele, e chamar depois poderia perder a cópia numa queda. Custo: a cópia chega alguns
segundos mais tarde.

**Fotos e documentos entram pelo banco e moram no Azure Blob Storage.** O envio grava o arquivo e o registro que aponta
para ele na mesma transação, ou nenhum entra. Segundos depois, uma rotina leva o conteúdo para o Blob, cerca de sete
vezes mais barato por GB, e o banco e o backup dele ficam pequenos. Com o Blob fora do ar, o envio continua funcionando e
o arquivo espera no banco. Sem uma conta configurada (desenvolvimento, docker compose), tudo fica no banco. Custo: os
arquivos têm uma proteção à parte da do banco, e a leitura passa pela API, que confere quem pode ver.

**O contrato da API gera os tipos do frontend.** O OpenAPI sai dos DTOs em C# e vira TypeScript. Se alguém muda um campo
e esquece de atualizar o contrato ou os tipos, o CI reprova. Custo: dois comandos a mais a cada mudança de DTO.

**As IAs usam os mesmos serviços da tela.** As regras e o filtro por núcleo valem igual, nenhuma ferramenta exclui dados
e o histórico mostra o que foi feito "via IA". A chave da IA é conferida no banco a cada pedido, então revogar vale na
hora.

**O login da tela é um JWT de 12 horas, conferido no banco a cada pedido.** O token diz quem é a pessoa; se o acesso está
ativo, o perfil e o núcleo vêm do banco. Cada usuário tem um número de sessão que muda ao trocar a senha ou desativar o
acesso, e o token com o número antigo deixa de valer. Custo: uma consulta pela chave primária em cada pedido.

**O Google só confirma quem é a pessoa.** O botão devolve uma credencial assinada pelo Google; a API confere a assinatura
e o aplicativo, acha o acesso pelo e-mail e emite o mesmo JWT do login com senha. O que fica guardado é o número da conta
Google, não só o e-mail, que pode mudar de dono. Custo: a tela de entrada carrega um script do Google.

**A consulta funciona sem internet.** Quem visita uma obra nem sempre tem sinal. Um service worker guarda o aplicativo e
as últimas respostas, e uma faixa avisa que os dados são de uma cópia. Custo: alterações continuam exigindo conexão.

**Os mesmos testes rodam em memória e num PostgreSQL de verdade.** Na máquina, a rodada em memória é rápida. No CI, a
segunda rodada pega o que a memória não confere: migrações, chaves, tamanhos e SQL. Depois a imagem Docker sobe num banco
vazio e um script chama as rotas principais. O deploy automático só acontece com tudo verde.

**Poucos testes de tela, só nos fluxos que param o trabalho.** Um navegador entra, cria e conclui uma tarefa, muda a mesma
tarefa com duas pessoas, registra andamento, gera o PDF e confere as telas no celular, com banco, API e site de verdade.
Regra de negócio continua testada no backend, que é mais rápido e não quebra quando um botão muda de lugar. Custo: mudar
o texto de um desses botões pede ajustar o teste.

## Desenvolvimento

Requisitos: .NET SDK 10, Node.js 24+ e um PostgreSQL acessível.

```bash
cd backend/Esf.Api && dotnet run              # API em http://localhost:5080
cd frontend && npm install && npm run dev     # site em http://localhost:5173
cd backend && dotnet test                     # testes
cd frontend && npm run e2e                    # testes de tela, com a plataforma no ar (Edge no Windows, Chrome no resto)
```

Ao iniciar, a API aplica as migrações do banco. Com o banco vazio, cria dados de demonstração (desligue com
`Seed__Enabled=false` em produção). No `npm run dev`, a tela de login lista as contas de demonstração e preenche a
escolhida; o site publicado nunca as mostra. As convenções de código e os detalhes de cada módulo estão em
[CLAUDE.md](CLAUDE.md).

## Deploy no Azure

A hospedagem é o Azure Container Apps (`esf-api` interna e `esf-web` pública), com PostgreSQL Flexible Server e
Container Registry, todos no grupo `rg-ctrl-esf`. O workflow [`deploy-azure.yml`](.github/workflows/deploy-azure.yml)
publica sozinho quando o CI da `main` fica verde: constrói as duas imagens no registry (marcadas com o commit) e troca
a imagem dos dois apps. Também roda a mão em Actions › Deploy Azure. O nginx do `esf-web` entrega as páginas, repassa a
API e comprime os dois (gzip): a tela de entrada baixa cerca de 130 KB de scripts e estilos, em vez de 500 KB.

Algumas vezes por dia, o workflow [`vigia.yml`](.github/workflows/vigia.yml) abre o site e a rota `/api/health`, que
responde 503 quando a API não alcança o banco. Se continuar fora do ar depois de alguns minutos de tentativas, a execução falha
e o GitHub avisa por e-mail. Usa o mesmo login do deploy. O agendamento é de hora em hora, mas o GitHub pula execuções:
na prática, roda a cada 4 a 8 horas.

O próprio Azure avisa por e-mail (Azure Monitor, grupo de ações `esf-avisos`) quando um destes alertas dispara, e de
novo quando o problema passa:

| Alerta | Dispara quando |
| --- | --- |
| `esf-banco-fora-do-ar` | o banco fica 5 minutos sem responder |
| `esf-banco-disco-cheio` | o disco passa de 80%, na média de 1 hora |
| `esf-banco-memoria-alta` | a memória passa de 85%, na média de 15 minutos |
| `esf-banco-muitas-conexoes` | mais de 35 das 50 conexões em uso, na média de 15 minutos |
| `esf-banco-credito-de-cpu` | restam menos de 60 créditos de processamento (o normal é 317) |
| `esf-api-erro-interno` | a API responde qualquer erro 5xx |
| `esf-api-reiniciou` | a API reinicia sozinha |
| `esf-api-memoria-alta` | a memória passa de 80%, na média de 15 minutos |

Para mudar quem recebe: no portal, Monitor › Alertas › Grupos de ações › `esf-avisos`. O Azure manda um código para o
endereço novo e não entrega nenhum aviso antes de ele ser confirmado, em até 30 minutos (passou disso, use "Reenviar").
Mudou o tamanho do banco: reveja os limites de conexões e de créditos.

Os arquivos ficam na conta de armazenamento `esfctrlarq49f72f`, contêiner `arquivos`, fechado ao público e sem chave de
acesso: a API entra com a identidade dela no Azure. O que é apagado ou regravado pode ser recuperado por 14 dias, o mesmo
prazo do backup do banco. Restaurou o banco para um dia anterior: recupere também os arquivos apagados desde então. Para
montar de novo:

```bash
RG=rg-ctrl-esf; CONTA=esfctrlarq49f72f
az provider register -n Microsoft.Storage --wait
az storage account create -g $RG -n $CONTA -l brazilsouth --sku Standard_LRS --kind StorageV2 --https-only true \
  --min-tls-version TLS1_2 --allow-blob-public-access false --allow-shared-key-access false
az storage account blob-service-properties update -g $RG -n $CONTA --enable-delete-retention true \
  --delete-retention-days 14 --enable-container-delete-retention true --container-delete-retention-days 14
az storage container-rm create -g $RG --storage-account $CONTA -n arquivos --public-access off
az role assignment create --role "Storage Blob Data Contributor" --assignee-principal-type ServicePrincipal \
  --assignee-object-id $(az containerapp show -g $RG -n esf-api --query identity.principalId -o tsv) \
  --scope $(az storage account show -g $RG -n $CONTA --query id -o tsv)
az containerapp update -g $RG -n esf-api --set-env-vars Storage__BlobServiceUrl=https://$CONTA.blob.core.windows.net
```

A última linha liga: os arquivos que estão no banco passam sozinhos para o Blob. Depois disso, não a desfaça nem volte
para uma versão da API anterior a esta: os arquivos que já saíram do banco deixariam de abrir. Um banco novo na mesma
conta usa outro contêiner (`Storage__BlobContainer`).

O banco e a conta de armazenamento têm uma trava contra exclusão (`nao-apagar-banco` e `nao-apagar-arquivos`). Para
apagar um deles de propósito, tire a trava antes, em Bloqueios (Locks), na página do recurso.

Voltar um backup nunca mexe no banco atual: o Azure cria outro servidor com os dados de um instante dos últimos 14 dias.
Testado em 26/12/2026: pronto em 8 minutos, com todos os dados, e a API subiu com ele. O horário é em UTC (Brasília + 3 h):

```bash
az postgres flexible-server restore -g rg-ctrl-esf -n NOME-NOVO --source-server esf-ctrl-db-49f72f \
  --restore-time 2026-12-27T01:30:00Z
```

Confira o servidor novo e, para passar a usá-lo, troque o endereço do banco (`Host`) no segredo de
`ConnectionStrings__Default` da `esf-api` e reinicie a revisão; usuário e senha são os mesmos. As regras de firewall, a
trava e os alertas do banco precisam ser conferidos no servidor novo. Se era só um teste, apague-o: ele é cobrado
enquanto existir.

O botão "Continuar com o Google" só aparece com o número do aplicativo (client ID) configurado. Para criar, no
[Google Cloud Console](https://console.cloud.google.com), em Google Auth Platform:

1. Em Branding e Audience, preencha o nome e o e-mail de contato e escolha **External** (Internal só deixa entrar quem é
   da mesma organização no Google). Não acrescente escopos: o botão usa só nome, e-mail e perfil, e com eles entra
   qualquer conta, mesmo com o aplicativo ainda em teste.
2. Em Clients, crie um do tipo **Web application**. Em Authorized JavaScript origins, ponha o endereço do site (com
   `https://` e sem barra no fim) e, para desenvolver, `http://localhost` e `http://localhost:5173`. Não há endereço
   de redirecionamento.
3. Copie o Client ID. Ele é público, vai para a tela; o "client secret" não é usado.

```bash
az containerapp update -g rg-ctrl-esf -n esf-api --set-env-vars GoogleLogin__ClientId=NUMERO.apps.googleusercontent.com
```

Para desligar, tire a variável (`--remove-env-vars GoogleLogin__ClientId`): quem entrava só pelo Google passa a precisar
de um link de acesso para criar a senha.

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
