# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Visão geral

Plataforma de gestão de projetos sociais do Engenheiros Sem Fronteiras (ESF): projetos, tarefas, voluntários,
indicadores, arquivos, relatórios em PDF e planilhas, com vários núcleos (Porto Alegre, Curitiba…) numa instalação só
e uma área de gestão nacional. Monólito: React + TypeScript (Vite) → ASP.NET Core 10 Web API → EF Core 10 → PostgreSQL 16.

O [README.md](README.md) é a especificação funcional, detalhada tela a tela (regras, rotas da API, perfis,
configuração). Consulte-o antes de mexer numa funcionalidade e atualize-o na mesma mudança.

Tudo é em português do Brasil: domínio, rotas da interface, mensagens, commits.

## Comandos

Backend (.NET 10):

```bash
cd backend && dotnet build
cd backend && dotnet test                                              # todos os testes
cd backend && dotnet test --filter "FullyQualifiedName~NucleoIsolationTests"   # uma classe
cd backend && dotnet test --filter "FullyQualifiedName~ProjectHoursTests.MemberLogsOwnHoursAndCoordinationSeesThem"
cd backend && ESF_TEST_POSTGRES="Host=...;Username=...;Password=..." dotnet test   # os mesmos testes num Postgres (o CI faz)
cd backend && ESF_TEST_BLOB="UseDevelopmentStorage=true" dotnet test --filter StoredFileTests   # com o Azurite no ar
cd backend && ESF_UPDATE_OPENAPI=1 dotnet test --filter OpenApiContractTests  # atualiza frontend/openapi.json (DTO mudou)
cd backend/Esf.Api && dotnet run                                       # API em :5080 (precisa de PostgreSQL)
cd backend/Esf.Api && dotnet ef migrations add NomeDaMigration         # nova migração (dotnet-ef 10 global)
```

Frontend (não há ESLint, Prettier nem testes de componente; a validação é typecheck + build + testes de tela + navegador):

```bash
cd frontend && npm run typecheck   # tsc --noEmit (strict, noUnusedLocals/Parameters), das telas e dos testes de tela
cd frontend && npm run build       # tsc + vite build (gera também o /sw.js)
cd frontend && npm run dev         # :5173, proxy de /api e /uploads para :5080
cd frontend && npm run e2e         # testes de tela (Playwright, Edge ou Chrome da máquina) com a plataforma no ar em :5173
cd frontend && npm run e2e -- tarefas --headed   # um arquivo só, vendo o navegador
cd frontend && npm run types       # src/types/openapi.ts a partir de openapi.json (depois do teste do contrato)
```

Tudo junto: `docker compose up --build` (front :5173, API :5080/swagger, Postgres :5432, usuário `esf`). O compose
lê de um `.env` na raiz (fora do git, sem `.env.example`): `POSTGRES_PASSWORD`, `JWT_KEY` (mín. 32 caracteres, senão a
API não sobe) e `SEED_DEMO_PASSWORD`. Ele roda a API como `Development`.

A API aplica as migrações sozinha ao iniciar (`Database.Migrate()` com novas tentativas) e, com o banco vazio, o
`DbSeeder` cria a demonstração (dois núcleos e gestão nacional; senha `Esf@2026`; datas contadas a partir do dia da
criação). Para recriar: `docker compose down -v`. `Seed:Enabled` vem `true` no `appsettings.json`: num banco de
produção vazio, desligue antes de subir. Os acessos de demonstração também estão em
`components/access/DemoAccounts.tsx`, que a tela de login mostra só no `npm run dev` (o build de produção não leva o
arquivo): mudou o seed, mude lá.

## Arquitetura do backend (`backend/Esf.Api`)

- **Camadas:** `Controllers/` (HTTP, rotas, `[Authorize(Policy = ...)]`, sem regra) → `Services/` (regras; não
  conhecem HTTP) → `Data/EsfDbContext`. Entrada e saída só por `Dtos/`; a conversão fica em `Services/Mapping.cs` e
  entidades nunca saem na API. Serviço novo do núcleo precisa ser registrado à mão em `Program.cs` (`AddScoped`); o de um módulo
  opcional, no arquivo do módulo.
- **Módulos opcionais (`Modules/`):** Relatórios, Planilhas, Página pública, Candidaturas, Google Drive e IA. Cada um é
  um arquivo que registra tudo o que usa (serviços, política, limite de pedidos, rotinas) e entra com uma linha no
  `Program.cs`. O núcleo nunca cita um módulo: ele oferece encaixes em `Services/ModuleHooks.cs` (`IExternalFolders`,
  `IAccessDeactivated`, `IVolunteerAnonymized`, `IHourlyRoutine`) e em `Services/JobHandlers.cs` (`IJobHandler`), que o módulo atende. O
  `ModuleBoundaryTests` lê o código e reprova quem quebra isso; é lá que fica a lista dos arquivos de cada módulo (arquivo
  novo de módulo entra nela), os módulos que um usa do outro (`Uses`) e o que ainda prende o núcleo (`KnownTies`:
  tabelas no `EsfDbContext`, seed e histórico). Não aumente `KnownTies`: crie um encaixe. A "página pública" é só a do
  programa; as rotas públicas da inscrição ficam em `PublicApplicationsController`, das Candidaturas.
- **Erros:** os serviços lançam `AppException` (`NotFound`, `Conflict`, `Forbidden`); o `ErrorHandlingMiddleware` e o
  `InvalidModelStateResponseFactory` devolvem sempre `{ message, errors }`, e o frontend mostra o `message`. As
  mensagens em inglês que o próprio ASP.NET gera (JSON em formato errado) não viram `message`: dê sempre um
  `ErrorMessage` em português aos atributos de validação.
- **Núcleos (multi-tenant):** `Organization` é o núcleo. No fim de `OnModelCreating` do `EsfDbContext` há um filtro
  global por núcleo em cada tabela, usando `CurrentOrganizationId` (claim `org` do JWT). `Volunteer`, `ProjectProgram`,
  `Project`, `Sector` e `Tag` implementam `IOrganizationOwned` e recebem o núcleo sozinhos no `SaveChanges`; `User` e `AuditEntry`
  também guardam `OrganizationId`, preenchido à mão (`User` fica sem núcleo na conta só nacional); as demais filtram
  pela navegação até o pai (`x.Project!.OrganizationId`…). Ao criar entidade nova:
  inclua o filtro e um caso em `Esf.Api.Tests` (`TwoNucleos` tem um registro de cada tabela em dois núcleos). Sem o
  filtro, `EveryTableIsFilteredByNucleo` reprova; tabela que não é de núcleo nenhum entra na lista dele, com o motivo.
  `AllOrganizations = true` só para rotinas internas (seed, a fila ao pegar a próxima tarefa) e números agregados da
  gestão nacional;
  `IgnoreQueryFilters` só no login, na conferência da sessão (`SessionValidation`: roda antes de haver núcleo), no
  link de acesso, na chave de IA (`AiKeyAuthentication`: é ela que diz o núcleo),
  no token do OAuth (`OAuthService`: o código ou o token de renovação dizem o núcleo, depois fixado em
  `OrganizationOverride`), na checagem de e-mail único (e-mail é único na plataforma) e
  na página pública do programa (`PublicProgramService`: acha o programa pelo código do link e fixa
  `OrganizationOverride`, para o resto passar pelo filtro).
- **Perfis:** `Administrador`, `Coordenador`, `Usuario` (por núcleo) + permissão de gestão nacional (claim `nacional`,
  pode ser conta sem núcleo). Políticas: `ManageProjects` (admin/coord), `AdminOnly`, `National`; os nomes ficam em
  `Common/Policies.cs` e as regras em `Program.cs` (`AddAuthorization`), então política nova mexe nos dois (as dos
  módulos, `Recruitment` e `Mcp`, são registradas pelo próprio módulo). A gestão
  nacional só vê números agregados, nunca dados pessoais dos núcleos.
- **Sessão da tela:** o token vale 12 h, mas a cada pedido o `SessionValidation` (`Common/`, ligado no
  `OnTokenValidated` do `Program.cs`) relê o usuário e refaz as claims com o que está no banco: acesso desativado cai
  na hora e perfil novo já vale. `User.SessionVersion` vai na claim `sessao`; `EndSessions()` soma um e derruba os
  tokens abertos (troca de senha, senha nova pelo link, `Deactivate()`). Claim nova do login entra em
  `JwtTokenService.ClaimsOf`, usada nos dois lugares. Desative sempre por `Deactivate()`, nunca com `IsActive = false`
  direto. A senha mínima é `Common/PasswordRules` ↔ `frontend/src/utils/password.ts`. O link de acesso cria a senha,
  então quem o gera poderia entrar como a pessoa: permissão nova no `User` entra também em `AccessService.PowerProblem`.
- **Entrar com o Google:** `AuthService.LoginWithGoogleAsync`, com `IGoogleIdentity` (`Services/GoogleIdentity.cs`,
  registrado só com `GoogleLogin:ClientId`; nos testes, um falso). Nunca cria acesso: acha o `User` pelo e-mail e grava em
  `GoogleSubject` a conta da primeira vez. Por isso o e-mail do acesso vale tanto quanto a senha: troque sempre por
  `User.ChangeEmail` (que zera a conta Google) e depois de conferir `PowerProblem`. "Ainda não entrou" é
  `User.AwaitingFirstAccess` (sem senha **e** sem conta Google; em consulta, escreva as duas condições), não só senha vazia.
- **Saúde:** `/api/health` confere o banco (503 se não alcança) e é o que o `vigia.yml` chama (a cada 4 a 8 h: o
  GitHub pula agendamentos); `/` só diz que o processo está de pé.
- **Datas:** o banco guarda em UTC e o servidor roda em UTC (que vira o dia às 21 h de Brasília). "Hoje" é
  `Mapping.Today` (dia de Brasília); para mostrar, `TextHelpers.BrasiliaTime`/`BrasiliaDay`; para filtrar um período
  em dias, `TextHelpers.BrasiliaDayStartUtc`. Nunca `ToLocalTime()`, `DateTime.UtcNow.Date` nem
  `DateOnly.FromDateTime(DateTime.UtcNow)`.
- **Histórico de alterações:** o `AuditInterceptor` (em `Services/AuditTrail.cs`) grava `AuditEntries` no mesmo
  `SaveChanges`, só quando há pessoa logada. Só entram as entidades e campos listados em `AuditTrail.Fields`; dados
  pessoais ficam em `MaskedFields` (registra que mudou, sem o valor). Campo novo que deve aparecer no histórico precisa
  entrar nesse dicionário, e o que mudar de nome muda lá também (`AuditTrailTests` reprova nome que não existe).
- **Histórico dos indicadores:** à parte do de alterações, o `SaveChanges` do `EsfDbContext` grava uma
  `IndicatorValueChange` sempre que o valor de um indicador muda (data = `ValueUpdatedAt`). O relatório em PDF lê dele o
  valor no fim do período e a mudança no período (`Services/IndicatorHistory.cs`); quem grava valor não precisa fazer nada.
- **Tarefas em segundo plano:** o que demora (relatório em PDF, exportar e importar planilha) entra na fila `BackgroundJobs` pelo `JobQueue` e a
  rota responde 202 com a tarefa; o `JobWorker` (`BackgroundService` na própria API) processa uma de cada vez,
  chamando o `IJobHandler` daquele tipo num escopo em que o `ICurrentUser` é quem pediu (`JobUser` via
  `CurrentUserOverride`). O frontend usa `runFileJob`/`waitForJob` (`api/jobs.ts`). Tipo novo de tarefa: valor em
  `BackgroundJobKind`, uma classe `IJobHandler` no módulo (o que faz e o aviso do sininho) registrada com
  `AddJobHandler`, e o tipo em `types/api.ts`. O
  histórico de alterações pega quem age por `EsfDbContext.CurrentUserId`, nunca pelo `HttpContext`.
- **Google Drive do núcleo (mão única):** à parte da fila, mudar programa, projeto, registro ou arquivo grava no mesmo
  `SaveChanges` um aviso em `DriveSyncRequests` (`QueueDriveSync` no `EsfDbContext`); o `DriveSyncWorker` (outro
  `BackgroundService`) roda a `DriveSyncService`, que vira os avisos em `DriveItems` e acerta um item por vez no Drive.
  Nada do Drive volta para a plataforma, e excluir projeto ou programa não apaga nada lá. O Google fica atrás de
  `IDriveClient` (`Drive/`; `GoogleDriveClient` com a chave `GoogleDrive:ServiceAccountJson`); nos testes,
  `FakeDriveClient`. Termos e autorizações de imagem nunca vão para o Drive.
- **Gravação parcial (projeto, tarefa, voluntário, programa e indicador):** o `PATCH` recebe um `PartialRequest`
  (`Dtos/PartialRequest.cs`) e muda só os campos que vieram no JSON: vazio limpa, ausente não mexe (`Has`). Nunca regrave
  o registro inteiro com o que está na tela: ela pode estar aberta há horas e desfaria o que outra pessoa mudou. No
  formulário, `changedFields` (`utils/changedFields.ts`) separa o que a pessoa trocou desde que abriu; campos que formam
  um valor só (dia e mês do aniversário, latitude e longitude) vão juntos. Conferência que envolve dois campos (início e
  previsão) usa o que fica no banco, não só o que veio. No projeto e na tarefa, as etiquetas vão como marcadas e
  desmarcadas (`changedTags`) e o status tem rota própria; no indicador nacional só o valor muda. O `Save...Request`
  deles é só para criar.
- **Tarefa arquivada:** `Activity.ArchivedAt` preenchido. O filtro global da `Activity` esconde a arquivada (e, pela
  navegação, o checklist, os comentários, os seguidores e as contas dela) de toda consulta; só quem liga
  `IncludeArchivedActivities` a vê (lista "Arquivadas", abrir e restaurar). Excluir de vez só vale para a arquivada.
- **Setores e etiquetas:** os dois são listas do núcleo com nome e cor (chave da paleta de `ProgramAppearance`).
  `Sector` (`SectorService`, `/api/sectors`): um por voluntário e um por tarefa (`SectorId` opcional; excluir o setor
  deixa os dois sem setor), com `AutoInclude` para o nome e a cor virem sempre junto; núcleo novo recebe
  `SectorDefaults`. Na tarefa nova sem projeto e sem setor, vale o setor de quem cria. `Tag` (`TagService`,
  `/api/tags`): várias por tarefa (`ActivityTags`) e por projeto (`ProjectTags`), gravadas por `TagService.ApplyAsync`
  a partir de `TagIds` ao criar; na tarefa e no projeto que já existem, por `ChangeAsync`, com o que foi marcado e
  desmarcado. Qualquer pessoa cria, renomeia, troca a cor e exclui etiqueta (painel da tarefa, como no Trello); tudo nos setores pede `ManageProjects`. Não há mais tipo "visita": é uma tarefa com a etiqueta "Visita" (a migração
  `VisitaViraEtiqueta` converteu as antigas).
- **Avisos (sininho, sem e-mail):** vão para voluntários (`NotificationService`). Quem segue fica em
  `ActivityFollowers`/`ProjectFollowers` (`Services/Following.cs`, `FollowService`): quem cria, comenta ou é
  responsável segue a tarefa, o responsável pelo projeto segue o projeto. O `HourlyWorker` (`BackgroundService`, de
  hora em hora, `AllOrganizations`) roda as `IHourlyRoutine` registradas: a `ReminderRoutine` cria os lembretes de prazo
  e o aviso de atraso (a chave única `(VolunteerId, Key)` impede aviso repetido) e apaga os avisos vencidos, e a das
  Candidaturas apaga os dados pessoais vencidos. Uma com erro não impede as outras.
- **Servidor MCP (IAs):** `/mcp` é uma rota da própria API (`Mcp/McpSetup.cs`, SDK `ModelContextProtocol.AspNetCore`,
  sem estado), só com chave de IA (`AiAccessKey`, esquema `AiKeyAuthentication`, política `Mcp`; o JWT da tela não
  entra lá e a chave não entra no `/api`). A chave vira as mesmas claims do JWT com perfil e núcleo lidos do banco a
  cada pedido, e o nome dela vai para `AuditEntries.Via` ("via IA"). Ferramentas em `Mcp/McpReadTools.cs` e
  `Mcp/McpWriteTools.cs`: chamam os serviços da tela, devolvem os resumos de `Mcp/McpViews.cs` (de voluntário, só o
  nome e, em `listar_voluntarios`, setor e carga; DTO da tela não sai direto), convertem `AppException` em
  `McpException` (`McpRun.Do`) e, as que gravam, pedem `McpAccess.RequireWrite()` e `McpRun.Valid(...)` (os atributos que o controller conferiria). Nenhuma exclui. Como a
  regra de perfil fica no controller, ferramenta que grava espelha uma rota sem política; se a rota passar a exigir
  perfil, `McpWriteToolsTests` falha e a ferramenta precisa conferir também. Ferramenta nova: caso nos testes
  (`McpReadToolsTests`/`McpWriteToolsTests`) e, se mudar o que a IA pode fazer, o item "Conexão com IA" do README e os
  textos de `AiKeysSection`, `AuthorizePage`, Ajuda e política. `McpHttpTests` sobe o `/mcp` num Kestrel de verdade, o mesmo servidor da API.
- **Assistente do núcleo:** `AiAssistant` (um por núcleo: nome e orientações) e a conta que assina o que ele faz, um `User`
  com `IsServiceAccount` (perfil `Usuario`, sem senha nem voluntário; `User.NewServiceAccount`). O núcleo da API só conhece
  a conta de serviço: ela fica fora dos acessos, do login e dos links, e `Mapping.PersonName` põe "(IA)" no nome. Lista
  nova de `Users` para pessoas filtra `!IsServiceAccount`. A conexão é uma `AiAccessKey` da conta com `ConnectedByUserId`
  (o administrador que ligou): `OwnerStillAllowed` confere os dois a cada pedido. A claim `AssistantClaim` vira
  `McpAccess.IsAssistant`, que troca as instruções do servidor, libera `minhas_orientacoes` e liga as travas de
  `McpWriteTools` (tarefa repetida, cobrança sem resposta). O endereço `/mcp?assistente` é o mesmo servidor: serve para a
  IA tratar como outra conexão e para a tela Autorizar abrir com ele marcado (`McpUrls.IsAssistant`).
- **Login OAuth das IAs (claude.ai, ChatGPT):** a API é o próprio servidor de autorização (`Services/OAuthService.cs`;
  rotas públicas em `Mcp/OAuthEndpoints.cs`, fora do OpenAPI; a tela é `/autorizar` no site, via `OAuthController`).
  Registro dinâmico só com endereço de volta local ou em `Mcp:OAuthRedirectPrefixes`, código de 2 min e uso único com
  PKCE `S256`, `iss` na volta, token de 1 h e renovação que troca os tokens. A conexão é uma `AiAccessKey` com
  `Kind = OAuth` (o `TokenHash` é o do token de acesso), então o `/mcp` confere chave e token do mesmo jeito.
  Endereços públicos sempre por `McpUrls` (`Mcp:PublicUrl`, `Mcp:FrontendUrl`); erros do protocolo saem como
  `{ error, error_description }` (`OAuthException`, texto sem acento, como pede o RFC). `McpHttpTests` faz o fluxo inteiro
  com o cliente OAuth do SDK: mexeu no login, rode-o.
- **Endereço de quem acessa:** a API fica atrás de proxy; `app.UseForwardedHeaders()` (configurado em
  `Common/ClientAddress.cs`, chaves `ForwardedHeaders:*`) põe o endereço real em `Connection.RemoteIpAddress`. Use
  esse, nunca o `X-Forwarded-For` cru (o navegador pode inventar).
- **Arquivos:** nunca em disco, que some a cada deploy. Todo arquivo tem uma linha em `StoredFiles`; o conteúdo entra
  nela (`Content`) no mesmo `SaveChanges` do registro e a `StoredFileWorker` o leva para o Azure Blob Storage e deixa
  `Content` nulo. Então `Content` nulo é "está no Blob", não "vazio": leia sempre pelo `FileStorageService`, nunca a
  coluna direto. Sem conta configurada (`Storage:BlobServiceUrl`; `IFileBlobs` não registrado), fica tudo no banco.
  Excluir preenche `DeletedAt`: o filtro global esconde na hora e a rotina apaga o Blob e a linha minutos depois; não
  remova a linha direto, senão o arquivo fica esquecido no Blob. Nos testes, `FakeFileBlobs`. Saem
  públicos em `/uploads/{nome}` (nome imutável, cache longo); documentos assinados são privados e só baixam com login.
  Cada foto ganha em segundo plano a miniatura (`.t.jpg`) e a versão do PDF (`.r.jpg`), por `ProjectFile.PreviewState`
  (`Reports/ImagePreviews.cs`); lugar novo que mostra foto em lista usa `thumbnailUrl ?? url`. Apagar arquivo sempre
  pelo `FileStorageService`, que leva as versões junto.
- **Busca sem acento:** funções do Postgres `esf_fold`/`esf_fold_html` (migração `AddSearchFunctions`), mapeadas como
  `EsfDbContext.Fold`/`FoldHtml`; só funcionam dentro de consultas.
- **Texto formatado:** registros de andamento são HTML limpo no servidor (`Services/RichText.cs`, HtmlSanitizer) e
  desenhado no PDF por `Reports/RichTextPdf.cs`; o editor é TipTap.
- **PDF e planilhas:** QuestPDF em `Reports/` (relatório, certificado, termos). ClosedXML em `Spreadsheets/`;
  `SpreadsheetLayout.cs` é a fonte única do formato, usada para gerar e para ler. A importação só cria, nunca altera.
- **Enums** trafegam como string (`JsonStringEnumConverter`).

## Arquitetura do frontend (`frontend/src`)

- Como a tela deve ser (layout, hierarquia, espaçamento, componentes e interação): [frontend/CLAUDE.md](frontend/CLAUDE.md).
  Leia antes de criar ou mudar uma tela.
- Sem framework de UI e sem biblioteca de estado. Páginas em `pages/`, componentes por área em `components/`,
  estado global só em `context/` (`AuthContext`, `ToastContext`).
- Toda chamada à API passa por `api/endpoints.ts` → `api/client.ts` (`http.request`/`http.download`): token em
  `localStorage` (`esf.token`), 401 dispara logout, erro vira `ApiError` com a mensagem do backend.
- Tipos da API: `types/openapi.ts` é gerado do contrato (`frontend/openapi.json`, o OpenAPI dos DTOs) por
  `npm run types`; `types/api.ts` dá os nomes das telas (`export type Volunteer = G.VolunteerDto`) e só escreve à mão
  o que a tela envia (`Save...Payload`), filtros e o que vem fora do contrato. Mudou um DTO, uma rota ou um enum: rode
  `ESF_UPDATE_OPENAPI=1 dotnet test --filter OpenApiContractTests` em `backend` e `npm run types` em `frontend` (o CI
  reprova se um dos dois ficou para trás). DTO novo de resposta ganha um apelido em `api.ts`. Rótulos dos enums e
  formatação de datas ficam em `utils/format.ts`.
- Permissões na tela: `useAuth()` → `canManage`, `isAdmin`, `isNational`.
- Tela que busca de novo quando um filtro ou o id muda usa `useLatestRequest` (`utils/useLatestRequest.ts`): só a
  resposta do pedido mais recente vale (senão uma resposta lenta do filtro anterior sobrescreve a nova).
- Busca da tela na URL (`?busca=`): sempre por `useSearchInUrl` (`utils/useSearchInUrl.ts`). Gravar o endereço por conta
  própria depois de um tempo desfaz o clique de quem já está indo para outra tela.
- Janelas: `components/ui/Modal.tsx`. Janela de formulário nova recebe `guardChanges` (clique fora e Esc perguntam
  antes de descartar o que foi digitado). O texto do registro de andamento vira rascunho no aparelho
  (`utils/drafts.ts`, apagado no "Sair"). No celular, a janela que não é estreita ocupa a tela e põe uma entrada no
  histórico, que o "voltar" tira; quem já controla pelo endereço (a tarefa da tela Tarefas, `?tarefa=id`) passa
  `history={false}`.
- Tarefas entre telas (`utils/taskEvents.ts`): `requestNewTask` abre "Nova tarefa" (a tela Tarefas atende com os
  filtros dela; nas outras, o `NewTaskHost` do `AppLayout`) e `emitTasksChanged`/`useTasksChanged` avisam as telas
  abertas para recarregar depois de criar, restaurar ou virar item em tarefa. A tarefa aberta pelo endereço
  (`?tarefa=id`, com o "voltar" fechando) é o `useTaskInUrl` (`components/tasks/`), usado por Tarefas e Agenda.
- Filtros, abas e visões ficam na query string da URL; links antigos são mantidos com redirecionamentos (ver README).
- CSS em `styles/`, um arquivo por área (`layout.css`, `components.css`, `widgets.css`, `responsive.css`…), todos
  importados por `globals.css` numa ordem que importa (no empate vale a regra de depois); tokens em `:root`
  (`base.css`): letra só pelos `--fs-*` (8 tamanhos), cantos só pelos `--radius-*` (ou 50% num círculo), cores só
  pelos tokens. O tema escuro são os mesmos tokens em `:root[data-theme="dark"]` (`utils/theme.ts` troca; o
  `index.html` aplica antes do primeiro desenho): token de cor novo entra nos dois. Nos componentes, espaço e arranjo por classe (`utilities.css`: `mt-8`, `mb-16`, `stack`, `row`…, ou
  uma classe com nome no arquivo da área), não por `style={{...}}`; `style` só para valor calculado (largura de barra,
  cor do programa).
  Regra nova vai no arquivo da área, antes do `responsive.css` se ele ajusta. No celular, tabelas viram cartões com as classes
  `table--cards`/`cell--*`; campos têm letra de 16px e 44px de altura (no iPhone, letra menor amplia a tela).
- Ícones em `components/ui/Icons.tsx` (SVG); os dos programas são Lucide, em `utils/programs.ts`.
- Carregado sob demanda (`lazy`): todas as telas menos login e Início (`App.tsx`, com `Suspense` no `AppLayout`), o
  mapa Leaflet, o quadro de tarefas (dnd-kit) e o editor TipTap. Tela nova entra pelo `page(...)` do `App.tsx`.
- O site publicado é o nginx de `frontend/nginx.conf.template`, que também repassa a API e comprime tudo que é texto. Tipo
  novo de resposta em texto entra em `gzip_types`; o fluxo do `/mcp` não. O CI confere na imagem do site.
- Uso sem internet: `frontend/service-worker.js` vira `/sw.js` no build, por um plugin em `vite.config.ts` (só no build
  de produção, não no `npm run dev`); `offline/offline.ts` liga a faixa "Sem internet" pelo cabeçalho `X-Esf-Offline`.

## Nomes: código × interface

| No código | Na interface |
| --- | --- |
| `Activity`, tabela `Activities`, `/api/activities` | **Tarefa** (o nome mudou só na tela e no histórico) |
| `ActivityStatus.AFazer` | Não iniciada |
| `ActivityPriority.Alta` / `Media` | "Urgente" / normal (`Baixa` não é mais usada) |
| `ProjectUpdate`, `/api/projects/{id}/updates` | **registro** de andamento (aba "Andamento", ação "Registrar andamento") |
| `Organization` | núcleo |
| `ProjectProgram`, tabela `Programs` | programa |

- Há duas contas de horas que nunca se somam: horas gerais (dias como Ativo no `VolunteerStatusChange` × 6 h/semana) e
  horas lançadas por projeto (`ProjectHourEntry`).
- Indicador com valor vazio é "não informado", diferente de zero: não soma e não vai para o PDF. Os indicadores
  nacionais são obrigatórios em todo projeto.

## O que precisa andar junto

- Texto da política de privacidade em `pages/PrivacyPage.tsx` ↔ `Common/PrivacyTerms.CurrentVersion`. Mudar a versão
  obriga todos a aceitar de novo; não mude por simples troca de palavra. A política diz quem vê cada dado e o que a
  anonimização apaga: mudou o `withPrivate` do `Mapping.ToDto`, o que vai para o Drive ou para a IA, a retenção ou o
  `AnonymizeAsync`, confira o texto.
- Cláusulas do termo de adesão ↔ `Reports/DocumentTemplates.VolunteerTermVersion`.
- Mudou um botão ou uma tela: confira a resposta correspondente em `pages/HelpPage.tsx`.
- Mudou comportamento: atualize o README.md.

## Testes e validação

- `backend/Esf.Api.Tests` (xUnit): os serviços são instanciados direto com o contexto e um `TestUser`
  (`ICurrentUser` com id, perfil e núcleo). Cobrem a separação entre núcleos, gestão nacional, acesso por link,
  planilhas, termo online, horas, certificado e a separação dos módulos (`ModuleBoundaryTests`, `ModuleHooksTests`). Rode antes de mexer em consultas ou no `EsfDbContext`. Banco novo de
  teste sempre por `TestDatabase.CreateAsync()` (ou `TwoNucleos`), nunca `UseInMemoryDatabase` direto, senão o teste
  não roda no Postgres do CI.
- Na máquina, os testes usam EF InMemory, que não roda migrações nem funções do Postgres (`esf_fold`, `ILIKE`) e não
  confere FK, único nem tamanho. Com `ESF_TEST_POSTGRES` (o CI define) rodam num Postgres real: banco modelo migrado
  uma vez e uma cópia por teste. `[PostgresFact]` só roda assim. `LastMigrationMatchesTheModel` roda sempre e pega
  entidade mudada sem migração. No Postgres, consulta com duas coleções ou mais (`Include` ou projeção) sem
  `AsSplitQuery()` reprova o teste (`MultipleCollectionIncludeWarning`): numa só, vira produto cartesiano.
- CI (`.github/workflows/ci.yml`, a cada push): testes em memória e no Postgres 16, a imagem Docker da API subida como
  no deploy (banco vazio, migrações + demonstração) com `.github/scripts/smoke-api.sh` chamando as rotas principais
  por perfil, e typecheck + build + imagem Docker do frontend. Rota ou tela nova importante: acrescente no script. Migração só conta como testada em
  Postgres depois do CI verde no commit; antes disso, diga que não foi.
- Testes de tela (`frontend/e2e`, Playwright): percorrem os fluxos principais num navegador de verdade: entrar e sair,
  criar e concluir tarefa, duas pessoas na mesma tarefa, registrar andamento, gerar o PDF, trocar de tela com a rede
  lenta e, no celular, o "voltar" e a largura de cada tela. Usam as contas do `DbSeeder` (`e2e/contas.ts`) e gravam dados, por isso só rodam em localhost.
  No CI (job "Telas"), contra o `docker compose` inteiro; se falhar, o que o navegador viu fica nos Artifacts.
  - São poucos de propósito: regra de negócio se testa no backend. Fluxo novo só entra se parar o trabalho das pessoas
    quando quebrar. Tela nova importante entra na lista de larguras do `celular.spec.ts`.
  - Ache os elementos pelo que a pessoa vê (papel, rótulo, texto), nunca por classe CSS. O que o teste cria leva
    `uniqueName`, porque o banco é o mesmo entre as rodadas. Ao escrever um, quebre a tela de propósito e veja reprovar.
- Frontend: typecheck, build, testes de tela e conferência no navegador em largura de computador e de celular.

## Convenções

- Comentários do código em português, sem acento. Texto visível (telas, PDFs, planilhas, mensagens de erro do
  `AppException` e dos atributos dos `Dtos/`) com acentuação correta. Logs ficam sem acento.
- `.editorconfig`: LF, 4 espaços em C#, 2 em TS/CSS/JSON.
- Commits no estilo Conventional Commits, em português sem acento, com escopo em português:
  `feat(tarefas): ...`, `fix(login): ...`. Quando um pedido é dividido em partes, numere: `feat(horas): 2/4 ...`.
  Branches `feat/...` e `fix/...` a partir da `main`.
