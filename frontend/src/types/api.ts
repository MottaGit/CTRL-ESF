/*
 * Tipos da API com os nomes usados nas telas. O que a API devolve vem do contrato gerado (openapi.ts, a partir dos
 * DTOs do backend: os campos e o que cada um quer dizer estao em backend/Esf.Api/Dtos); escritos a mao aqui ficam so o
 * que a tela envia (Save...Payload), os filtros e o que a API devolve fora do contrato (resultado da importacao de
 * planilha, que vem em JSON dentro da tarefa).
 */
import type * as G from './openapi';

export type UserRole = G.UserRole;

export type ProjectStatus = G.ProjectStatus;

export type ActivityStatus = G.ActivityStatus;

/** Na tela, Alta e "Urgente" e o resto e normal (Baixa nao e mais usada). */
export type ActivityPriority = G.ActivityPriority;

/** Setor do nucleo (nome e cor), na tarefa e no voluntario. A lista fica em Configuracoes > Setores. */
export type Sector = G.SectorDto;

/** Setor na lista de Configuracoes, com quantos voluntarios e tarefas estao nele. */
export type SectorListItem = G.SectorListItemDto;

/** Etiqueta do nucleo (nome e cor), varias por tarefa e por projeto. */
export type Tag = G.TagDto;

/** Etiqueta na lista do nucleo, com quantas tarefas e projetos a usam. */
export type TagListItem = G.TagListItemDto;

export type VolunteerStatus = G.VolunteerStatus;

export type ProgramStatus = G.ProgramStatus;

export type User = G.UserDto;

/** Um nucleo na gestao nacional: dados basicos, numeros gerais e quem administra. */
export type Nucleo = G.NucleoDto;

export type NucleoAdmin = G.NucleoAdminDto;

/** Nucleo criado ou administrador incluido: o link de primeiro acesso (null quando a pessoa ja tinha acesso). */
export type NucleoAdminResult = G.NucleoAdminResultDto;

export interface SaveNucleoPayload {
  name: string;
  city: string | null;
  state: string | null;
  adminName?: string;
  adminEmail?: string;
}

/**
 * Indicador somado pela regra unica (visao do programa, PDF, pagina publica, painel nacional): so os valores
 * informados. total null: nenhum projeto informou (nao e zero); informed de projects projetos informaram.
 */
export interface SummedValue {
  total: number | null;
  informed: number;
  projects: number;
}

/**
 * Painel nacional: numeros de todos os nucleos, sem dados pessoais. Tarefas, registros e horas valem no periodo;
 * projetos, voluntarios ativos e indicadores sao a situacao de hoje. Projetos ativos: em planejamento, em andamento ou
 * pausados; concluidos e indicadores contam tambem os arquivados. volunteerHours e a estimativa (6 h/semana).
 */
export type NationalPanel = G.NationalPanelDto;

export type NationalPanelRow = G.NationalNucleoRowDto;

/** Quem faz parte da gestao nacional (conta so nacional ou acesso de alguem de um nucleo). */
export type NationalPerson = G.NationalPersonDto;

export type NationalPersonResult = G.NationalPersonResultDto;

export type LoginResponse = G.LoginResponse;
export type LoginOptions = G.LoginOptionsDto;

/** Link de acesso recem-gerado: o codigo so volta nesta resposta. */
export type AccessLink = G.AccessLinkDto;

/** Um voluntario do acesso em lote: o link dele, ou por que nao saiu. */
export type GrantManyAccessItem = G.GrantManyAccessItemDto;

/** O que a pagina publica do link mostra antes de a pessoa criar a senha. */
export type AccessLinkInfo = G.AccessLinkInfoDto;

export type Program = G.ProgramDto;

/** Parceiro do programa. Nome e papel aparecem na pagina publica e no PDF; contato e observacoes, so no nucleo. */
export type ProgramPartner = G.ProgramPartnerDto;

/** A lista inteira; itens com id null sao novos e os que faltarem sao apagados. */
export interface SaveProgramPartnersPayload {
  partners: Array<Omit<ProgramPartner, 'id'> & { id: string | null }>;
}

/** Pagina publica do programa, como a coordenacao configura (o codigo so vem com ela ligada). */
export type ProgramPublicPage = G.ProgramPublicPageDto;

/**
 * Pagina publica do programa (sem login): so os dados liberados. Nada de endereco, pessoas, tarefas, registros, fotos
 * ou arquivos.
 */
export type PublicProgram = G.PublicProgramDto;

export type PublicNucleo = G.PublicNucleoDto;

export type PublicPartner = G.PublicPartnerDto;

export type PublicProgramTotals = G.PublicProgramTotalsDto;

export type PublicIndicator = G.PublicIndicatorDto;

export type PublicProject = G.PublicProjectDto;

export type ProgramResult = G.ProgramResultDto;

export type TemplateActivity = G.TemplateActivityDto;

export type TemplateIndicator = G.TemplateIndicatorDto;

/** Indicador nacional: definido pela gestao nacional; os nucleos escolhem nos projetos e nos modelos. */
export type NationalIndicator = G.NationalIndicatorDto;

export interface SaveNationalIndicatorPayload {
  name: string;
  unit: string | null;
  description: string | null;
}

/** Modelo de projeto: as tarefas e os indicadores que um projeto novo do programa ja recebe. */
export type ProgramTemplate = G.ProgramTemplateDto;

/** O modelo inteiro; itens com id null sao novos e os que faltarem sao apagados. */
export interface SaveProgramTemplatePayload {
  activities: Array<Omit<TemplateActivity, 'id'> & { id: string | null }>;
  indicators: Array<Omit<TemplateIndicator, 'id'> & { id: string | null }>;
}

export type ProjectListItem = G.ProjectListItemDto;

export type Activity = G.ActivityDto;

/** Passo do checklist; pode ter quem cuida e prazo. */
export type ChecklistItem = G.ChecklistItemDto;

/** Passo de checklist da pessoa logada, na lista "Para fazer" do Inicio. */
export type MyChecklistItem = G.MyChecklistItemDto;

/** Seguir tarefa ou projeto: estado para a pessoa logada. */
export type FollowState = G.FollowDto;

/** O que fica dentro da atividade: checklist, anexos, comentarios, quem criou e se a pessoa segue. */
export type ActivityDetails = G.ActivityDetailsDto;

export type Mention = G.MentionDto;

export type ActivityComment = G.CommentDto;

/** Quem pode ser mencionado com @ (tem acesso); inTeam: esta na equipe do projeto. */
export type Mentionable = G.MentionableDto;

export interface SaveCommentPayload {
  text: string;
  mentionedVolunteerIds: string[];
}

export type Indicator = G.IndicatorDto;

export type VolunteerProject = G.VolunteerProjectDto;

export type Volunteer = G.VolunteerDto;

/** Acesso de um voluntario: perfil, se esta ativo e se ainda espera o primeiro acesso (sem senha). */
export type VolunteerAccess = G.VolunteerAccessDto;

/** Um periodo do historico de status (endsOn null: o status atual). */
export type VolunteerStatusPeriod = G.VolunteerStatusPeriodDto;

/** Horas de voluntariado; o historico so vem para a coordenacao e para o proprio voluntario. */
export type VolunteerHours = G.VolunteerHoursDto;

export interface SaveStatusPeriodPayload {
  status: VolunteerStatus;
  startsOn: string;
  /** null: continua ate hoje. */
  endsOn: string | null;
}

/** Situacao e tarefas em aberto (projetos em planejamento ou andamento), para escolher o responsavel. */
export type VolunteerLoad = G.VolunteerLoadDto;

export type WeekDay = G.WeekDay;

/** Turno do dia, na grade de disponibilidade. */
export type Shift = G.Shift;

export type TransportMode = G.TransportMode;

export type AvailabilitySlot = G.AvailabilitySlotDto;

/** Bairro, deslocamento e turnos livres (so a coordenacao e a propria pessoa veem). */
export type VolunteerAvailability = G.VolunteerAvailabilityDto;

export interface SaveAvailabilityPayload {
  district: string | null;
  city: string | null;
  /** Centro aproximado do bairro, achado no mapa pelo navegador (null: nao achado). */
  latitude: number | null;
  longitude: number | null;
  transport: TransportMode | null;
  slots: AvailabilitySlot[];
}

export type ProjectVolunteer = G.ProjectVolunteerDto;

export type ProjectUpdate = G.ProjectUpdateDto;

/** Tipo do registro (opcional): com fotos, vira a pasta "AAAA-MM-DD – Tipo" no Google Drive. */
export type ProjectUpdateKind = G.ProjectUpdateKind;

/** Uma pagina dos registros de um projeto (do mais recente para o mais antigo) e quantos ele tem ao todo. */
export type ProjectUpdatePage = G.ProjectUpdatePageDto;

export type ProjectFile = G.ProjectFileDto;

export type ProjectDetail = G.ProjectDetailDto;

/** Voluntario ativo sem nenhuma tarefa em aberto (Inicio da coordenacao). */
export type IdleVolunteer = G.IdleVolunteerDto;

/** Numeros do usuario logado (so quando o acesso esta vinculado a um voluntario). */
export type MyActivities = G.MyActivitiesDto;

/** Um projeto da pessoa logada no Inicio. */
export type HomeProject = G.HomeProjectDto;
export type HomeStep = G.HomeStepDto;

/** Resumo da organizacao (mostrado para a coordenacao). */
export type OrgSummary = G.OrgSummaryDto;

/** Tela Inicio. */
export type Dashboard = G.DashboardDto;

/** Primeiros passos do nucleo novo; o ultimo (o primeiro projeto) fecha o quadro. */
export type SetupStatus = G.SetupDto;

export type SignedDocumentKind = G.SignedDocumentKind;

/** Termo de adesao ou autorizacao de uso de imagem assinado (so a coordenacao ve). */
export type SignedDocument = G.SignedDocumentDto;

/** Texto do termo de adesao (o mesmo do PDF). */
export type VolunteerTermText = G.VolunteerTermText;

/** Termo de adesao do voluntario logado. */
export type MyTerm = G.MyTermDto;

export interface SignTermPayload {
  fullName: string;
  cpf: string;
  imageAuthorized: boolean | null;
  accepted: boolean;
}

/** O que gerou o aviso do sininho. */
export type NotificationType = G.NotificationType;

export type AppNotification = G.NotificationDto;

/** linked=false: o acesso nao esta vinculado a um voluntario (sem avisos). */
export type NotificationList = G.NotificationsDto;

export type UnreadNotifications = G.UnreadNotificationsDto;

export type Organization = G.OrganizationDto;

/** Contato do nucleo que a politica de privacidade mostra sem login. */
export type OrganizationContact = G.OrganizationContactDto;

/* ---------- payloads de escrita ---------- */

/** Projeto novo. */
export interface SaveProjectPayload {
  name: string;
  description: string | null;
  /** Vazio: projeto sem programa. */
  programId: string | null;
  ownerVolunteerId: string | null;
  objective: string | null;
  beneficiaries: string | null;
  targetAudience: string | null;
  notes: string | null;
  address: string | null;
  district: string | null;
  city: string | null;
  state: string | null;
  latitude: number | null;
  longitude: number | null;
  startDate: string;
  endDateForecast: string | null;
  status: ProjectStatus;
  /** Dia em que foi concluido ou cancelado (so vale para esses dois status). */
  closedOn?: string | null;
  /** Icone e cor proprios (chaves de utils/programs.ts), mostrados so enquanto o projeto nao tem programa. */
  icon?: string | null;
  color?: string | null;
  /** Usa o modelo do programa. */
  useTemplate?: boolean;
  /** Etiquetas marcadas no projeto. */
  tagIds?: string[] | null;
}

/**
 * Mudanca num projeto que ja existe: mande so o que a pessoa trocou (null limpa o campo). O status muda por
 * projectsApi.updateStatus.
 */
export interface ProjectChanges extends Partial<Omit<SaveProjectPayload, 'status' | 'useTemplate' | 'tagIds'>> {
  /** Etiquetas marcadas e desmarcadas agora; as outras do projeto ficam. */
  addTagIds?: string[];
  removeTagIds?: string[];
}

/** Tarefa nova. */
export interface SaveActivityPayload {
  /** Vazio: a tarefa e so do setor. */
  projectId: string | null;
  /** Setor que cuida da tarefa (vazio: sem setor; na tarefa sem projeto, vale o de quem cria). */
  sectorId: string | null;
  title: string;
  description: string | null;
  assignedVolunteerId: string | null;
  status: ActivityStatus;
  priority: ActivityPriority;
  dueDate: string | null;
  blockedReason: string | null;
  /** Etiquetas marcadas na tarefa. */
  tagIds?: string[] | null;
}

/**
 * Mudanca numa tarefa que ja existe: mande so o que a pessoa trocou (null limpa o campo). O que nao vai no pedido fica
 * como esta no servidor, onde outra pessoa pode ter mudado. O status muda por activitiesApi.updateStatus.
 */
export interface ActivityChanges
  extends Partial<
    Pick<
      SaveActivityPayload,
      'projectId' | 'sectorId' | 'title' | 'description' | 'assignedVolunteerId' | 'priority' | 'dueDate'
    >
  > {
  /** Etiquetas marcadas e desmarcadas agora; as outras da tarefa ficam. */
  addTagIds?: string[];
  removeTagIds?: string[];
}

/** Voluntario novo. */
export interface SaveVolunteerPayload {
  name: string;
  email: string | null;
  phone: string | null;
  /** Vazio: sem setor. */
  sectorId: string | null;
  skills: string | null;
  notes: string | null;
  status: VolunteerStatus;
  birthDay: number | null;
  birthMonth: number | null;
  /** Desde quando esta no nucleo (vazio: hoje). */
  activeSince?: string | null;
}

/** Mudanca num voluntario que ja existe: mande so o que a pessoa trocou (null limpa o campo). */
export interface VolunteerChanges extends Partial<Omit<SaveVolunteerPayload, 'activeSince'>> {
  /** Saindo do nucleo (Inativo ou Ex-membro): desativa tambem o acesso. */
  deactivateAccess?: boolean;
  /** Saindo do nucleo (Inativo ou Ex-membro): as tarefas em aberto ficam sem responsavel. */
  releaseTasks?: boolean;
}

/** Etiqueta ou setor: nome e uma das cores de utils/programs.ts. */
export interface SaveLabelPayload {
  name: string;
  color: string;
}

export interface SaveProgramPayload {
  name: string;
  icon: string;
  color: string;
}

/** Mudanca num programa que ja existe: mande so o que a pessoa trocou (null apaga o texto da ficha). */
export interface ProgramChanges {
  name?: string;
  status?: ProgramStatus;
  icon?: string;
  color?: string;
  description?: string | null;
  objective?: string | null;
  audience?: string | null;
}

export interface SaveIndicatorPayload {
  name: string;
  unit: string | null;
  /** null: ainda nao informado. */
  value: number | null;
  /** Indicador nacional: nome e unidade passam a vir dele. */
  nationalIndicatorId: string | null;
}

/** Mudanca num indicador que ja existe: mande so o que a pessoa trocou (no nacional, so o valor pode mudar). */
export type IndicatorChanges = Partial<Pick<SaveIndicatorPayload, 'name' | 'unit' | 'value'>>;

/** Edicao de um acesso: nome e e-mail vem do cadastro do voluntario. */
export interface SaveUserPayload {
  role: UserRole;
  isActive: boolean;
  /** So para acesso antigo, sem voluntario: liga ao cadastro. */
  volunteerId: string | null;
  /** Ve e cuida das candidaturas (o administrador sempre pode). */
  canRecruit: boolean;
}

export interface SaveOrganizationPayload {
  name: string;
  legalName: string | null;
  cnpj: string | null;
  mission: string | null;
  about: string | null;
  email: string | null;
  phone: string | null;
  website: string | null;
  city: string | null;
  state: string | null;
  signatoryName: string | null;
  signatoryRole: string | null;
  signatoryNote: string | null;
}

/** Certificado de voluntariado: periodo e carga semanal; o CPF so vai para o PDF. */
/** Periodo completo (do historico), periodo especifico ou por projeto. */
export type CertificateKind = G.CertificateKind;

export interface CertificatePayload {
  kind: CertificateKind;
  /** Periodo escolhido ou do projeto (no periodo completo, vem do historico). */
  startDate: string | null;
  endDate: string | null;
  weeklyHours: number;
  cpf: string | null;
  projectId: string | null;
  projectSummary: string | null;
  activities: string | null;
  /** Por projeto: inclui as horas lancadas no periodo. */
  includeHours: boolean;
}

/** O que a janela do certificado ja mostra preenchido. */
export type CertificateOptions = G.CertificateOptionsDto;

/** Resumo: so os numeros somados e a tabela dos projetos. Completo: mais um capitulo por projeto. */
export type ReportFormat = G.ReportFormat;

export interface ReportPayload {
  projectIds: string[];
  format: ReportFormat;
  includeVolunteers: boolean;
  includeIndicators: boolean;
  includeUpdates: boolean;
  includePhotos: boolean;
  includeTasks: boolean;
  /** Periodo de referencia (aaaa-mm-dd); null numa ponta deixa aquele lado aberto. */
  from: string | null;
  to: string | null;
  note: string | null;
}

/** O que um projeto tem no periodo do relatorio: registros, fotos que entram no PDF e tarefas concluidas. */
export type ReportPeriodCount = G.ReportPeriodCountDto;

export interface ProjectFilters {
  search?: string;
  status?: ProjectStatus | '';
  programId?: string;
  /** So os projetos sem programa. */
  noProgram?: boolean;
  ownerVolunteerId?: string;
  /** "Meus projetos": responsavel ou na equipe. */
  memberVolunteerId?: string;
  onlyLate?: boolean;
  /** So os parados (em andamento, sem relato ha mais de 30 dias). */
  onlyStale?: boolean;
  /** So os projetos com esta etiqueta. */
  tagId?: string;
  includeArchived?: boolean;
  sort?: string;
}

/* ---------- historico de alteracoes ---------- */

/** Exported: alguem exportou a planilha (fica no historico porque leva dados pessoais). */
export type AuditAction = G.AuditAction;

export type AuditChange = G.AuditChange;

export type AuditEntry = G.AuditEntryDto;

export type AuditPage = G.AuditPageDto;

export interface AuditFilters {
  projectId?: string;
  userId?: string;
  entityType?: string;
  from?: string;
  to?: string;
  page?: number;
}

/** Busca geral do topo: poucos resultados de cada tipo. */
export type SearchResults = G.SearchResultsDto;

// ---------- IA conectada (servidor MCP) ----------

/** Chave de acesso para IA (Configuracoes › Conectar uma IA). O codigo so vem na criacao (CreatedAiKey). */
export type AiKey = G.AiKeyDto;

/** Leitura: so consultar. LeituraEscrita: consultar e gravar (nunca excluir). */
export type AiKeyScope = G.AiKeyScope;

/** Endereco do servidor MCP e as chaves. */
export type AiKeys = G.AiKeysDto;

export type CreatedAiKey = G.CreatedAiKeyDto;

/** Chave: colada na IA (Claude Code). OAuth: conector com login (claude.ai, app do Claude, ChatGPT). */
export type AiKeyKind = G.AiKeyKind;

export interface CreateAiKeyPayload {
  name: string;
  scope: AiKeyScope;
  /** A chave e do assistente do nucleo (so administrador). */
  asAssistant?: boolean;
}

/** Configuracoes › Assistente: a conta com que um agente de IA trabalha sozinho no nucleo. */
export type AiAssistant = G.AiAssistantDto;

/** So o que mudou (utils/changedFields). */
export interface UpdateAiAssistantPayload {
  name?: string;
  guidelines?: string;
}

/** Tela /autorizar: o que mostrar sobre o aplicativo de IA que pediu a conexao. */
export type OAuthAuthorizationInfo = G.OAuthAuthorizationInfoDto;

export type OAuthRedirect = G.OAuthRedirectDto;

/** Parametros do pedido do aplicativo (vem no endereco da tela), repassados a API. */
export interface OAuthAuthorizationPayload {
  responseType: string | null;
  clientId: string | null;
  redirectUri: string | null;
  state: string | null;
  codeChallenge: string | null;
  codeChallengeMethod: string | null;
  scope: string | null;
  resource: string | null;
}

export interface OAuthDecisionPayload extends OAuthAuthorizationPayload {
  approve: boolean;
  grantedScope: AiKeyScope;
  /** A IA vai agir como o assistente do nucleo, e nao como a pessoa. */
  asAssistant: boolean;
}

// ---------- Google Drive do nucleo ----------

/** Configuracoes › Google Drive: a pasta ligada e como anda a rotina que cria as pastas e copia os arquivos. */
export type DriveStatus = G.DriveStatusDto;

// ---------- planilha (exportar e importar) ----------

/** O que entra na planilha exportada (ao menos um). */
export interface ExportSpreadsheetPayload {
  /** Aba Projetos, com o resumo dos programas. */
  projects: boolean;
  /** Aba Voluntarios (dados pessoais). */
  volunteers: boolean;
}

/** New: vai ser criado; Existing: ja esta na plataforma (ignorado); Error: nao entra. */
export type ImportRowResult = 'New' | 'Existing' | 'Error';

export interface ImportRow {
  /** Numero da linha no Excel. */
  row: number;
  label: string;
  detail: string | null;
  result: ImportRowResult;
  errors: string[];
  warnings: string[];
}

export interface ImportSheet {
  new: number;
  existing: number;
  errors: number;
  rows: ImportRow[];
}

/** Conferencia (applied = false) ou o que foi gravado (applied = true); aba ausente no arquivo vem null. */
export interface ImportResult {
  sourceNucleo: string | null;
  fileWarnings: string[];
  projects: ImportSheet | null;
  volunteers: ImportSheet | null;
  newPrograms: Array<{ name: string; archived: boolean }>;
  applied: boolean;
}

/** Um lancamento de horas num projeto. */
export type ProjectHourEntry = G.ProjectHourEntryDto;

/** Horas lancadas num projeto: total, por pessoa e os lancamentos (mais novos primeiro). */
export type ProjectHours = G.ProjectHoursDto;

export interface SaveHourEntryPayload {
  /** Vazio: as horas sao de quem esta logado. */
  volunteerId: string | null;
  date: string;
  hours: number;
  description: string | null;
}

/** Tarefa longa feita em segundo plano no servidor (relatório, planilha). */
export type BackgroundJobKind = G.BackgroundJobKind;

export type BackgroundJobStatus = G.BackgroundJobStatus;

export type BackgroundJob = G.BackgroundJobDto;

/** Inscricao de voluntarios: etapa da candidatura e area de encaixe. */
export type ApplicationStage = G.ApplicationStage;
export type ApplicationArea = G.ApplicationArea;

/** Formulario publico (/inscricao/{codigo}): o nucleo e as listas de opcoes. */
export type ApplicationForm = G.ApplicationFormDto;
export type ApplicationCatalog = G.ApplicationCatalogDto;
export type ApplicationAnswers = G.ApplicationAnswers;
export type SubmitApplicationPayload = G.SubmitApplicationRequest;
export type ApplicationCreated = G.ApplicationCreatedDto;

/** Acompanhamento publico (/candidatura/{segredo}). */
export type ApplicationStatus = G.ApplicationStatusDto;
export type UpdateApplicationContactPayload = G.UpdateApplicationContactRequest;

/** Telas da equipe de recrutamento. */
export type ApplicationListItem = G.ApplicationListItemDto;
export type ApplicationDetail = G.ApplicationDetailDto;
export type AreaFit = G.AreaFitDto;
export type ApplicationFormSettings = G.ApplicationFormSettingsDto;
export type ApproveApplicationResult = G.ApproveApplicationResultDto;

export interface ChangeApplicationStagePayload {
  stage: ApplicationStage;
  note: string | null;
  /** Data e hora da conversa (ISO), so na etapa Entrevista. */
  interviewAt: string | null;
  interviewPlace: string | null;
  /** Recado que a pessoa ve no link de acompanhamento. */
  messageToCandidate: string | null;
}

export interface ApproveApplicationPayload {
  sectorId: string | null;
  note: string | null;
}
