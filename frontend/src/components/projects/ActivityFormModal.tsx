import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { activitiesApi, volunteersApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { useToast } from '../../context/ToastContext';
import type {
  Activity,
  ActivityKind,
  ActivityPriority,
  ActivityStatus,
  ProjectVolunteer,
  SaveActivityPayload,
  Shift,
  Volunteer,
  VolunteerLoad,
  VolunteerSector
} from '../../types/api';
import {
  ACTIVITY_STATUSES,
  SENSITIVE_DATA_HINT,
  SHIFTS,
  VOLUNTEER_SECTORS,
  activityStatusLabel,
  daysFromToday,
  emptyToNull,
  formatDateTime,
  sectorLabel,
  shiftLabel,
  visitWhenLabel,
  volunteerStatusLabel
} from '../../utils/format';
import { VisitBadge } from '../tasks/TaskPeople';
import { payloadOf, peopleOf, taskPath } from '../tasks/taskUtils';
import { Avatar } from '../ui/Avatar';
import { ActivityStatusSelect } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Field, Select, TextArea, TextInput } from '../ui/Field';
import { Alert, ConfirmDialog } from '../ui/Feedback';
import { IconArchive, IconBell, IconCalendar, IconCheck, IconEdit, IconLink, IconRestore, IconTrash } from '../ui/Icons';
import { InlineText } from '../ui/InlineEdit';
import { linkify } from '../ui/Linkify';
import { Menu, type MenuItem } from '../ui/Menu';
import { Modal } from '../ui/Modal';
import { ActivityExtras } from './ActivityExtras';
import { VisitPlanner } from './VisitPlanner';
import { BlockActivityDialog } from './BlockActivityDialog';
import { emitTasksChanged } from '../../utils/taskEvents';

/** Nome com a carga ao lado, na lista de responsaveis: "Ana Aumond · 3 em aberto", "Edu Grehs · afastado". */
function ownerOptionLabel(name: string, load: VolunteerLoad | undefined) {
  if (!load) return name;
  const extras = [
    load.status !== 'Ativo' ? volunteerStatusLabel(load.status).toLowerCase() : null,
    load.openActivities > 0 ? `${load.openActivities} em aberto` : null
  ].filter(Boolean);
  return extras.length > 0 ? `${name} · ${extras.join(' · ')}` : name;
}

/** Valor do campo "Onde": "p:<id do projeto>" ou "s:<setor>" (tarefa so do setor). */
function whereValue(projectId: string, sector: VolunteerSector) {
  return projectId ? `p:${projectId}` : `s:${sector}`;
}

/** Prazo com texto, nunca so a cor (regra C5): "atrasada há 3 dias", "vence hoje", "vence amanhã". */
function dueNote(dueDate: string | null | undefined, done: boolean) {
  if (!dueDate || done) return null;
  const days = daysFromToday(dueDate);
  if (days < 0) return { text: `atrasada há ${-days} ${days === -1 ? 'dia' : 'dias'}`, tone: 'late' as const };
  if (days === 0) return { text: 'vence hoje', tone: 'soon' as const };
  if (days === 1) return { text: 'vence amanhã', tone: 'soon' as const };
  return null;
}

interface ActivityFormModalProps {
  /** Projeto da tarefa; vazio na tarefa so do setor ou quando ele e escolhido no proprio formulario (ver `projects`). */
  projectId: string;
  /**
   * Com esta lista, a tarefa ganha o campo "Onde" (um projeto ou um setor, para a tarefa sem projeto). Sem ela
   * (pagina do projeto), o projeto fica fixo.
   */
  projects?: Array<{ id: string; name: string }>;
  /** Tarefa nova: setor que ja vem escolhido (o filtro da tela Tarefas). Sem ele, o de quem cria. */
  initialSector?: VolunteerSector;
  activity: Activity | null;
  /** Tarefa existente: abre para ler (padrao). "edit" so abre o formulario na visita; a tarefa comum se edita no lugar. */
  initialMode?: 'view' | 'edit';
  /** Equipe do projeto: primeira opcao para atribuir a tarefa. Sem ela, a janela busca a equipe. */
  team?: ProjectVolunteer[];
  /** Voluntarios ativos da organizacao (sem a lista, a janela busca). */
  volunteers?: Volunteer[];
  onClose: () => void;
  /**
   * Fechou depois de criar, mudar, assumir ou excluir a tarefa (a janela mesmo avisa o que foi feito): quem abriu
   * fecha e recarrega a lista.
   */
  onSaved: () => void;
  /** Status, checklist, anexos ou comentarios mudaram (chamado ao fechar): quem abriu atualiza a lista. */
  onExtrasChanged?: () => void;
  /** Veio de um aviso de comentario ou mencao: a janela abre ja nos comentarios. */
  focusComments?: boolean;
  /** Tarefa nova: ja comeca como visita. */
  initialKind?: ActivityKind;
  /** Tarefa nova: prazo que ja vem escolhido (ex.: o dia clicado no calendario). */
  initialDueDate?: string;
  /**
   * false: a janela nao poe entrada no historico do celular, porque quem abriu ja controla pelo endereco
   * (`?tarefa=id` na tela Tarefas, que o "voltar" tira sozinho).
   */
  manageHistory?: boolean;
}

/**
 * Janela da tarefa. A tarefa existente abre para ler e cada campo se edita no lugar (regra FO11): conteudo a esquerda
 * (descricao, checklist, anexos, comentarios) e propriedades a direita, com status e "Concluir" no topo. A visita, que
 * tem dia, turno e duas pessoas, ainda se edita pelo formulario. Tarefa nova abre direto no formulario curto.
 */
export function ActivityFormModal({
  projectId,
  projects,
  activity,
  initialMode,
  team,
  volunteers,
  onClose,
  onSaved,
  onExtrasChanged,
  focusComments = false,
  initialKind = 'Tarefa',
  initialSector,
  initialDueDate,
  manageHistory = true
}: ActivityFormModalProps) {
  const { user, canManage } = useAuth();
  const { notify, notifyError } = useToast();
  // Status, checklist, anexos e comentarios gravam na hora; ao fechar sem salvar, quem abriu ainda precisa saber.
  const extrasChanged = useRef(false);
  // Criar e mudar um campo nao fecham a janela: ao fechar, quem abriu recarrega.
  const [saved, setSaved] = useState(false);
  function close() {
    if (saved) onSaved();
    else {
      if (extrasChanged.current) onExtrasChanged?.();
      onClose();
    }
  }

  const openedToRead = Boolean(activity) && (initialMode !== 'edit' || activity?.kind !== 'Visita');
  const [mode, setMode] = useState<'view' | 'edit'>(openedToRead ? 'view' : 'edit');
  /** Copia da tarefa que a leitura mostra (cada campo grava na hora). */
  const [current, setCurrent] = useState<Activity | null>(activity);
  const [viewError, setViewError] = useState<string | null>(null);
  const [blocking, setBlocking] = useState(false);

  const chooseProject = Boolean(projects);
  const [removing, setRemoving] = useState(false);
  const [removeBusy, setRemoveBusy] = useState(false);
  const [restoreBusy, setRestoreBusy] = useState(false);
  // Do que vem com o checklist (details): quem criou e se a pessoa segue a tarefa.
  const [createdByName, setCreatedByName] = useState<string | null>(null);
  const [following, setFollowing] = useState<boolean | null>(null);
  const [canFollow, setCanFollow] = useState(false);
  // Cada mudanca na janela recarrega a linha do tempo (se estiver aberta).
  const [historyVersion, setHistoryVersion] = useState(0);
  const [selectedProjectId, setSelectedProjectId] = useState(projectId);
  const [title, setTitle] = useState(activity?.title ?? '');
  // Vazio: ainda nao escolhido (vale o de quem cria, ver effectiveSector).
  const [sector, setSector] = useState<VolunteerSector | ''>(activity?.sector ?? initialSector ?? '');
  const [description, setDescription] = useState(activity?.description ?? '');
  const [assignedVolunteerId, setAssignedVolunteerId] = useState(activity?.assignedVolunteerId ?? '');
  const [status, setStatus] = useState<ActivityStatus>(activity?.status ?? 'AFazer');
  const [priority, setPriority] = useState<ActivityPriority>(activity?.priority ?? 'Media');
  const [dueDate, setDueDate] = useState(activity?.dueDate?.slice(0, 10) ?? initialDueDate ?? '');
  const [blockedReason, setBlockedReason] = useState(activity?.blockedReason ?? '');
  // Visita: dia (o prazo), turno, hora opcional e a segunda pessoa (acompanhante).
  const [kind, setKind] = useState<ActivityKind>(activity?.kind ?? initialKind);
  const [visitShift, setVisitShift] = useState<Shift | ''>(activity?.visitShift ?? '');
  const [visitTime, setVisitTime] = useState(activity?.visitTime ?? '');
  const [companionVolunteerId, setCompanionVolunteerId] = useState(activity?.companionVolunteerId ?? '');
  const isVisit = kind === 'Visita';

  // Prazo na leitura: grava ao sair do campo (o campo de data muda a cada digito do ano).
  const [dueDraft, setDueDraft] = useState(activity?.dueDate?.slice(0, 10) ?? '');
  useEffect(() => {
    setDueDraft(current?.dueDate?.slice(0, 10) ?? '');
  }, [current?.dueDate]);

  // Sem a lista de voluntarios de quem abriu, busca (para escolher o responsavel na leitura e no formulario).
  const [loadedVolunteers, setLoadedVolunteers] = useState<Volunteer[] | null>(null);
  useEffect(() => {
    if (volunteers || loadedVolunteers) return;
    volunteersApi
      .list(undefined, true)
      .then(setLoadedVolunteers)
      .catch(() => setLoadedVolunteers([]));
  }, [volunteers, loadedVolunteers]);
  const allVolunteers = volunteers ?? loadedVolunteers ?? [];

  // Aberto fora da pagina do projeto, a equipe vem da API.
  const [loadedTeam, setLoadedTeam] = useState<ProjectVolunteer[] | null>(null);
  useEffect(() => {
    if (team) return;
    if (!selectedProjectId) {
      setLoadedTeam([]);
      return;
    }
    let active = true;
    setLoadedTeam(null);
    volunteersApi
      .listByProject(selectedProjectId)
      .then((list) => active && setLoadedTeam(list))
      .catch(() => active && setLoadedTeam([]));
    return () => {
      active = false;
    };
  }, [team, selectedProjectId]);

  // Setor que vale enquanto ninguem escolhe: o de quem cria; sem voluntario, Projetos no projeto e Gestao fora dele.
  const mySector = allVolunteers.find((volunteer) => volunteer.id === user?.volunteerId)?.sector;
  // Responsavel ou acompanhante: os avisos da tarefa chegam sempre, siga ou nao.
  const inTask =
    Boolean(user?.volunteerId) &&
    (current?.assignedVolunteerId === user?.volunteerId || current?.companionVolunteerId === user?.volunteerId);
  const effectiveSector: VolunteerSector = sector || mySector || (selectedProjectId ? 'Projetos' : 'Gestao');

  // A lista de projetos pode nao ter o da tarefa (projeto pausado ou concluido): ele entra no comeco.
  const projectChoices =
    projects && current?.projectId && !projects.some((project) => project.id === current.projectId)
      ? [{ id: current.projectId, name: current.projectName ?? 'Projeto atual' }, ...projects]
      : (projects ?? []);
  const changingProject = Boolean(current) && selectedProjectId !== (current?.projectId ?? '');

  const teamLoading = !team && loadedTeam === null;
  const currentTeam = team ?? loadedTeam ?? [];
  const teamIds = new Set(currentTeam.map((member) => member.volunteerId));
  const others = allVolunteers.filter((volunteer) => !teamIds.has(volunteer.id));
  const outsiderSelected =
    Boolean(selectedProjectId) &&
    !teamLoading &&
    [assignedVolunteerId, isVisit ? companionVolunteerId : ''].some((id) => Boolean(id) && !teamIds.has(id));

  // Carga de cada pessoa (tarefas em aberto e situacao), ao lado do nome na escolha do responsavel.
  const [load, setLoad] = useState<Map<string, VolunteerLoad> | null>(null);
  useEffect(() => {
    if (load) return;
    volunteersApi
      .load()
      .then((list) => setLoad(new Map(list.map((item) => [item.volunteerId, item]))))
      .catch(() => setLoad(new Map()));
  }, [load]);

  const [projectError, setProjectError] = useState<string | null>(null);
  const [titleError, setTitleError] = useState<string | null>(null);
  const [visitError, setVisitError] = useState<{ day?: string; shift?: string; people?: string }>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  /** Abre o formulario (visita) a partir do que a leitura mostra, que pode ter mudado campo a campo. */
  function startEditing(nextKind?: ActivityKind) {
    if (current) {
      setSelectedProjectId(current.projectId ?? '');
      setTitle(current.title);
      setSector(current.sector);
      setDescription(current.description ?? '');
      setAssignedVolunteerId(current.assignedVolunteerId ?? '');
      setStatus(current.status);
      setPriority(current.priority);
      setDueDate(current.dueDate?.slice(0, 10) ?? '');
      setBlockedReason(current.blockedReason ?? '');
      setKind(nextKind ?? current.kind);
      setVisitShift(current.visitShift ?? '');
      setVisitTime(current.visitTime ?? '');
      setCompanionVolunteerId(current.companionVolunteerId ?? '');
    }
    setVisitError({});
    setMode('edit');
  }

  async function changeStatus(next: ActivityStatus, reason: string | null = null) {
    if (!current || next === current.status) return;
    setViewError(null);
    try {
      setCurrent(await activitiesApi.updateStatus(current.id, next, reason));
      setHistoryVersion((version) => version + 1);
      extrasChanged.current = true;
      if (next === 'Concluida') notify('Tarefa concluída');
    } catch (err) {
      setViewError(err instanceof ApiError ? err.message : 'Não foi possível mudar o status.');
    }
  }

  /**
   * Edicao no lugar: regrava a tarefa com um campo trocado. Devolve a mensagem de erro (o campo mostra) ou nada.
   * quiet: o erro fica so no campo, sem o aviso no topo.
   */
  async function saveField(patch: Partial<SaveActivityPayload>, quiet = false): Promise<string | null> {
    if (!current) return null;
    setViewError(null);
    try {
      const result = await activitiesApi.update(current.id, { ...payloadOf(current), ...patch });
      setCurrent(result);
      setSelectedProjectId(result.projectId ?? '');
      setHistoryVersion((version) => version + 1);
      setSaved(true);
      return null;
    } catch (err) {
      const message = err instanceof ApiError ? err.message : 'Não foi possível salvar a alteração.';
      if (!quiet) setViewError(message);
      return message;
    }
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);

    // A visita e feita num projeto (endereco, equipe); a tarefa comum pode ficar so no setor.
    const missingProject = isVisit && !selectedProjectId;
    const shortTitle = title.trim().length < 3;
    setProjectError(missingProject ? 'A visita é feita num projeto: escolha o projeto.' : null);
    setTitleError(shortTitle ? 'Informe um título com ao menos 3 caracteres.' : null);
    // A visita pede o dia, o turno e duas pessoas diferentes.
    const visitProblems = isVisit
      ? {
          day: dueDate ? undefined : 'Informe o dia da visita.',
          shift: visitShift ? undefined : 'Escolha o turno.',
          people:
            !assignedVolunteerId || !companionVolunteerId
              ? 'A visita precisa de duas pessoas: o responsável e o acompanhante.'
              : assignedVolunteerId === companionVolunteerId
                ? 'Escolha duas pessoas diferentes.'
                : undefined
        }
      : {};
    setVisitError(visitProblems);
    if (missingProject || shortTitle || Object.values(visitProblems).some(Boolean)) return;

    const payload: SaveActivityPayload = {
      projectId: selectedProjectId || null,
      sector: effectiveSector,
      title: title.trim(),
      description: emptyToNull(description),
      assignedVolunteerId: assignedVolunteerId || null,
      status,
      priority,
      dueDate: dueDate || null,
      blockedReason: status === 'Bloqueada' ? emptyToNull(blockedReason) : null,
      kind,
      visitShift: isVisit ? visitShift || null : null,
      visitTime: isVisit ? visitTime || null : null,
      companionVolunteerId: isVisit ? companionVolunteerId || null : null
    };

    setSaving(true);
    try {
      // Salvar volta para a leitura, ja atualizada; criar abre a tarefa nova, para montar o checklist e anexar.
      const result = current
        ? await activitiesApi.update(current.id, payload)
        : await activitiesApi.create(payload);
      notify(current ? 'Tarefa atualizada' : 'Tarefa criada');
      setCurrent(result);
      setSaved(true);
      setMode('view');
    } catch (err) {
      setFormError(err instanceof ApiError ? err.message : 'Não foi possível salvar a tarefa.');
    } finally {
      setSaving(false);
    }
  }

  /** "Assumir": a tarefa sem responsavel passa para quem esta logado (que entra na equipe, se ainda nao estava). */
  async function assume() {
    if (!current || !user?.volunteerId) return;
    const problem = await saveField({ assignedVolunteerId: user.volunteerId });
    if (!problem) {
      setAssignedVolunteerId(user.volunteerId);
      notify('A tarefa agora é sua');
    }
  }

  /**
   * Arquivar (qualquer pessoa): acontece na hora, a janela fecha e o aviso oferece "Desfazer" (regra R3). A tarefa
   * sai do quadro, do Inicio e das contas e fica no filtro "Arquivadas".
   */
  async function archive() {
    if (!current) return;
    setViewError(null);
    const id = current.id;
    try {
      await activitiesApi.archive(id);
      notify('Tarefa arquivada', {
        label: 'Desfazer',
        onClick: () =>
          void activitiesApi
            .restore(id)
            .then(() => {
              notify('Tarefa restaurada');
              emitTasksChanged();
            })
            .catch((err) => notifyError(err instanceof ApiError ? err.message : 'Não foi possível restaurar a tarefa.'))
      });
      onSaved();
    } catch (err) {
      setViewError(err instanceof ApiError ? err.message : 'Não foi possível arquivar a tarefa.');
    }
  }

  /** Tira a tarefa do arquivo: ela volta como estava. */
  async function restore() {
    if (!current) return;
    setRestoreBusy(true);
    setViewError(null);
    try {
      setCurrent(await activitiesApi.restore(current.id));
      setHistoryVersion((version) => version + 1);
      setSaved(true);
      notify('Tarefa restaurada');
      // A lista de arquivadas (ou o quadro) atrás da janela se atualiza.
      emitTasksChanged();
    } catch (err) {
      setViewError(err instanceof ApiError ? err.message : 'Não foi possível restaurar a tarefa.');
    } finally {
      setRestoreBusy(false);
    }
  }

  /** Excluir de vez (coordenacao e administracao, so a arquivada): nao se desfaz, entao pergunta antes. */
  async function remove() {
    if (!current) return;
    setRemoveBusy(true);
    try {
      await activitiesApi.remove(current.id);
      notify('Tarefa excluída');
      setRemoving(false);
      onSaved();
    } catch (err) {
      setRemoving(false);
      setViewError(err instanceof ApiError ? err.message : 'Não foi possível excluir a tarefa.');
    } finally {
      setRemoveBusy(false);
    }
  }

  /** Seguir: a pessoa recebe no sininho os avisos da tarefa (comentarios, conclusao, bloqueio, atraso). */
  async function toggleFollow() {
    if (!current || following === null) return;
    const next = !following;
    setFollowing(next);
    try {
      await activitiesApi.follow(current.id, next);
      notify(next ? 'Você vai receber os avisos desta tarefa' : 'Você deixou de seguir a tarefa');
    } catch (err) {
      setFollowing(!next);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível mudar o seguir da tarefa.');
    }
  }

  async function copyLink() {
    if (!current) return;
    // O link abre a tarefa na tela Tarefas, de qualquer tela em que ela esteja aberta agora.
    const url = new URL(taskPath(current.id), window.location.origin);
    try {
      await navigator.clipboard.writeText(url.toString());
      notify('Link copiado');
    } catch {
      notifyError('Não foi possível copiar o link.');
    }
  }

  /**
   * Opcoes de pessoa: na tarefa de projeto, a equipe primeiro, depois os demais (que entram na equipe); na tarefa so do
   * setor, quem e do setor primeiro. A outra pessoa da visita fica de fora. Quem ja esta na tarefa e nao aparece nas
   * listas (ex.: afastado) continua como opcao.
   */
  function personOptions(excludeId: string, projectScoped: string, sectorScoped: VolunteerSector, keepId?: string | null, keepName?: string | null) {
    const option = (volunteer: { id: string; name: string }) => (
      <option key={volunteer.id} value={volunteer.id}>
        {ownerOptionLabel(volunteer.name, load?.get(volunteer.id))}
      </option>
    );
    const listed = (id: string) =>
      allVolunteers.some((volunteer) => volunteer.id === id) || currentTeam.some((member) => member.volunteerId === id);
    const keep =
      keepId && keepId !== excludeId && !listed(keepId) ? option({ id: keepId, name: keepName ?? 'Responsável atual' }) : null;

    if (!projectScoped) {
      const people = allVolunteers.filter((volunteer) => volunteer.id !== excludeId);
      const sameSector = people.filter((volunteer) => volunteer.sector === sectorScoped);
      const rest = people.filter((volunteer) => volunteer.sector !== sectorScoped);
      return (
        <>
          {keep}
          {sameSector.length > 0 ? <optgroup label={`Setor ${sectorLabel(sectorScoped)}`}>{sameSector.map(option)}</optgroup> : null}
          {rest.length > 0 ? (
            <optgroup label={sameSector.length > 0 ? 'Outros setores' : 'Voluntários'}>{rest.map(option)}</optgroup>
          ) : null}
        </>
      );
    }

    return (
      <>
        {keep}
        <optgroup label="Equipe do projeto">
          {currentTeam
            .filter((member) => member.volunteerId !== excludeId)
            .map((member) => option({ id: member.volunteerId, name: member.name }))}
        </optgroup>
        {others.length > 0 ? (
          <optgroup label="Outros voluntários (entram na equipe)">
            {others.filter((volunteer) => volunteer.id !== excludeId).map(option)}
          </optgroup>
        ) : null}
      </>
    );
  }

  /** Opcoes do campo "Onde": projetos e, fora da visita, os setores (tarefa sem projeto). */
  function whereOptions(visit: boolean) {
    return (
      <>
        {projectChoices.length > 0 ? (
          <optgroup label="Projetos">
            {projectChoices.map((project) => (
              <option key={project.id} value={`p:${project.id}`}>
                {project.name}
              </option>
            ))}
          </optgroup>
        ) : null}
        {visit ? null : (
          <optgroup label="Setores (sem projeto)">
            {VOLUNTEER_SECTORS.map((option) => (
              <option key={option} value={`s:${option}`}>
                {sectorLabel(option)}
              </option>
            ))}
          </optgroup>
        )}
      </>
    );
  }

  // ---------- leitura, com edicao no lugar ----------
  if (mode === 'view' && current) {
    const done = current.status === 'Concluida';
    const visit = current.kind === 'Visita';
    const due = dueNote(current.dueDate, done);
    const where = current.projectName ?? `Setor ${sectorLabel(current.sector)}`;
    // Arquivada: so leitura, com "Restaurar" (e "Excluir de vez" para a coordenacao) na faixa do topo.
    const archived = Boolean(current.archivedAt);

    const menuItems: MenuItem[] = archived
      ? [{ label: 'Copiar link', icon: <IconLink size={15} />, onSelect: () => void copyLink() }]
      : [
      { label: 'Copiar link', icon: <IconLink size={15} />, onSelect: () => void copyLink() },
      ...(visit
        ? [{ label: 'Editar visita', icon: <IconEdit size={15} />, onSelect: () => startEditing() }]
        : current.projectId
          ? [{ label: 'Marcar como visita', icon: <IconCalendar size={15} />, onSelect: () => startEditing('Visita') }]
          : []),
      { label: 'Arquivar tarefa', icon: <IconArchive size={15} />, onSelect: () => void archive() }
    ];

    const prop = (label: string, content: ReactNode, htmlFor?: string) => (
      <div className="task-detail__prop">
        <dt>{htmlFor ? <label htmlFor={htmlFor}>{label}</label> : label}</dt>
        <dd>{content}</dd>
      </div>
    );

    return (
      <>
        <Modal
          title={current.title}
          heading={
            archived ? undefined : (
            <InlineText
              className="task-detail__title"
              label="Título"
              value={current.title}
              onSave={async (value) =>
                value.trim().length < 3
                  ? 'Informe um título com ao menos 3 caracteres.'
                  : saveField({ title: value.trim() }, true)
              }
            />
            )
          }
          subtitle={where}
          size="wide"
          onClose={close}
          history={manageHistory}
          actions={<Menu items={menuItems} label="Mais ações da tarefa" />}
        >
          {archived ? (
            <div className="task-archived" role="status">
              <IconArchive size={16} />
              <span className="task-archived__text">
                Arquivada em {formatDateTime(current.archivedAt)}. Ela não aparece no quadro, no Início nem nas contas.
              </span>
              <div className="task-archived__actions">
                {canManage ? (
                  <Button small variant="ghost" icon={<IconTrash size={14} />} onClick={() => setRemoving(true)}>
                    Excluir de vez
                  </Button>
                ) : null}
                <Button small icon={<IconRestore size={14} />} loading={restoreBusy} onClick={() => void restore()}>
                  Restaurar
                </Button>
              </div>
            </div>
          ) : null}
          <div className="task-detail">
            <div className="task-detail__main">
              {viewError ? <Alert kind="error">{viewError}</Alert> : null}

              {current.status === 'Bloqueada' && current.blockedReason ? (
                <p className="task-view__blocked">
                  <strong>Bloqueada:</strong> {current.blockedReason}
                </p>
              ) : null}

              <fieldset className="task-detail__section task-detail__lock" disabled={archived}>
                <h3 className="task-detail__label">Descrição</h3>
                <InlineText
                  multiline
                  label="Descrição"
                  value={current.description ?? ''}
                  placeholder="Adicionar descrição"
                  display={<span className="task-detail__text">{linkify(current.description ?? '')}</span>}
                  onSave={(value) => saveField({ description: emptyToNull(value) }, true)}
                />
              </fieldset>

              <ActivityExtras
                activity={current}
                focusComments={focusComments}
                onChanged={() => (extrasChanged.current = true)}
                people={allVolunteers}
                readOnly={archived}
                refreshKey={historyVersion}
                onDetails={(loaded) => {
                  setCreatedByName(loaded.createdByName ?? null);
                  setFollowing(loaded.following);
                  setCanFollow(loaded.canFollow);
                }}
              />
            </div>

            <aside className="task-detail__side" aria-label="Propriedades da tarefa">
              <fieldset className="task-detail__lock" disabled={archived}>
              <div className="task-detail__status">
                <ActivityStatusSelect
                  status={current.status}
                  label="Status da tarefa"
                  onChange={(next) => (next === 'Bloqueada' ? setBlocking(true) : void changeStatus(next))}
                />
                {!done ? (
                  <Button small variant="primary" icon={<IconCheck size={14} />} onClick={() => void changeStatus('Concluida')}>
                    Concluir
                  </Button>
                ) : null}
              </div>
              {visit ? <VisitBadge activity={current} /> : null}

              <dl className="task-detail__props">
                {visit ? (
                  <>
                    {prop(
                      'Quando',
                      <span className={due?.tone === 'late' ? 'task-detail__late' : undefined}>
                        {visitWhenLabel(current.dueDate, current.visitShift, current.visitTime)}
                      </span>
                    )}
                    {prop(
                      'Quem vai',
                      peopleOf(current).length > 0 ? (
                        <span className="task-view__people">
                          {peopleOf(current).map((person) => (
                            <span key={person.id} className="task-view__person">
                              <Avatar name={person.name} photoUrl={person.photoUrl} size={22} />
                              {person.name}
                            </span>
                          ))}
                        </span>
                      ) : (
                        <span className="text-muted">Ninguém marcado</span>
                      )
                    )}
                  </>
                ) : (
                  <>
                    {prop(
                      'Responsável',
                      <div className="task-detail__control">
                        <Select
                          id="task-owner"
                          value={current.assignedVolunteerId ?? ''}
                          disabled={teamLoading}
                          onChange={(event) => void saveField({ assignedVolunteerId: event.target.value || null })}
                        >
                          <option value="">Sem responsável</option>
                          {personOptions(
                            '',
                            current.projectId ?? '',
                            current.sector,
                            current.assignedVolunteerId,
                            current.assignedVolunteerName
                          )}
                        </Select>
                        {!current.assignedVolunteerId && user?.volunteerId && !done ? (
                          <Button small variant="ghost" onClick={() => void assume()}>
                            Assumir
                          </Button>
                        ) : null}
                      </div>,
                      'task-owner'
                    )}
                    {prop(
                      'Prazo',
                      <div className="task-detail__control task-detail__control--stack">
                        <TextInput
                          id="task-due"
                          type="date"
                          value={dueDraft}
                          onChange={(event) => setDueDraft(event.target.value)}
                          onKeyDown={(event) => event.key === 'Enter' && event.currentTarget.blur()}
                          onBlur={() => {
                            if (dueDraft !== (current.dueDate?.slice(0, 10) ?? '')) void saveField({ dueDate: dueDraft || null });
                          }}
                        />
                        {due ? (
                          <span className={due.tone === 'late' ? 'task-detail__late' : 'task-detail__soon'}>{due.text}</span>
                        ) : null}
                      </div>,
                      'task-due'
                    )}
                  </>
                )}

                {prop(
                  'Onde',
                  chooseProject ? (
                    <Select
                      id="task-where"
                      value={whereValue(current.projectId ?? '', current.sector)}
                      onChange={(event) => {
                        const value = event.target.value;
                        const moved = value.startsWith('p:')
                          ? saveField({ projectId: value.slice(2) })
                          : saveField({ projectId: null, sector: value.slice(2) as VolunteerSector });
                        void moved.then((problem) => {
                          if (!problem) notify(value.startsWith('p:') ? 'Tarefa movida para o projeto' : 'Tarefa movida para o setor');
                        });
                      }}
                    >
                      {whereOptions(visit)}
                    </Select>
                  ) : current.projectId ? (
                    // Para outra tela, a troca de pagina ja fecha a janela (fechar antes desfaria a navegacao na tela
                    // Tarefas, que fecha voltando o historico); no proprio projeto, fecha aqui.
                    <Link
                      to={`/projetos/${current.projectId}`}
                      onClick={() => {
                        if (window.location.pathname === `/projetos/${current.projectId}`) close();
                      }}
                    >
                      {current.projectName ?? 'Abrir o projeto'}
                    </Link>
                  ) : (
                    `Setor ${sectorLabel(current.sector)}`
                  ),
                  chooseProject ? 'task-where' : undefined
                )}

                {!done
                  ? prop(
                      'Prioridade',
                      <label className="checkbox">
                        <input
                          type="checkbox"
                          checked={current.priority === 'Alta'}
                          onChange={(event) => void saveField({ priority: event.target.checked ? 'Alta' : 'Media' })}
                        />
                        Urgente
                      </label>
                    )
                  : null}
              </dl>

              </fieldset>

              {canFollow && following !== null && inTask ? (
                // Quem esta na tarefa recebe os avisos de qualquer jeito: deixar de seguir nao mudaria nada.
                <p className="task-detail__follow task-detail__follow--note task-detail__follow-hint">
                  <IconBell size={14} />
                  <span>Você recebe os avisos desta tarefa por estar nela.</span>
                </p>
              ) : canFollow && following !== null ? (
                <div className="task-detail__follow">
                  <Button
                    small
                    variant={following ? 'default' : 'ghost'}
                    icon={<IconBell size={14} />}
                    aria-pressed={following}
                    onClick={() => void toggleFollow()}
                  >
                    {following ? 'Seguindo' : 'Seguir'}
                  </Button>
                  <span className="task-detail__follow-hint">
                    {following ? 'Você recebe os avisos desta tarefa.' : 'Receba os avisos desta tarefa no sininho.'}
                  </span>
                </div>
              ) : null}

              <p className="task-detail__meta">
                Criada {createdByName ? `por ${createdByName} ` : ''}em {formatDateTime(current.createdAt)}
                {current.completedAt ? ` · concluída em ${formatDateTime(current.completedAt)}` : ''}
              </p>
            </aside>
          </div>
        </Modal>

        {removing ? (
          <ConfirmDialog
            title="Excluir tarefa de vez"
            message={
              current.projectId
                ? `"${current.title}" sai de vez da plataforma, com o checklist e os comentários. Os anexos continuam na aba Arquivos do projeto. Não dá para desfazer.`
                : `"${current.title}" sai de vez da plataforma, com o checklist, os comentários e os anexos. Não dá para desfazer.`
            }
            confirmLabel="Excluir de vez"
            destructive
            busy={removeBusy}
            onCancel={() => setRemoving(false)}
            onConfirm={() => void remove()}
          />
        ) : null}

        {blocking ? (
          <BlockActivityDialog
            title={current.title}
            onCancel={() => setBlocking(false)}
            onConfirm={(reason) => {
              setBlocking(false);
              void changeStatus('Bloqueada', reason);
            }}
          />
        ) : null}
      </>
    );
  }

  /**
   * Escolha pela lista de sugestoes: a primeira pessoa vira o responsavel e a segunda, o acompanhante; com os dois
   * preenchidos, troca o acompanhante. Tocar em quem ja esta escolhido tira a pessoa.
   */
  function pickPerson(volunteerId: string) {
    setVisitError((errors) => ({ ...errors, people: undefined }));
    if (volunteerId === assignedVolunteerId) setAssignedVolunteerId('');
    else if (volunteerId === companionVolunteerId) setCompanionVolunteerId('');
    else if (!assignedVolunteerId) setAssignedVolunteerId(volunteerId);
    else setCompanionVolunteerId(volunteerId);
  }

  // ---------- formulario: tarefa nova (curto) ou visita ----------
  return (
    <Modal
      guardChanges
      title={current ? (isVisit ? 'Editar visita' : 'Editar tarefa') : isVisit ? 'Nova visita' : 'Nova tarefa'}
      size={current ? 'wide' : 'default'}
      onClose={close}
      history={manageHistory}
      footer={
        <>
          {/* Aberta para ler, "Cancelar" volta para a leitura; aberta direto na edicao, fecha. */}
          <Button onClick={openedToRead || saved ? () => setMode('view') : close}>Cancelar</Button>
          <Button variant="primary" loading={saving} onClick={(event) => void handleSubmit(event)}>
            {current ? (isVisit ? 'Salvar visita' : 'Salvar tarefa') : isVisit ? 'Criar visita' : 'Criar tarefa'}
          </Button>
        </>
      }
    >
      <div className={current ? 'activity-modal' : undefined}>
        <form onSubmit={handleSubmit}>
          {formError ? (
            <div className="mb-16">
              <Alert kind="error">{formError}</Alert>
            </div>
          ) : null}

          <div className="form-grid">
            {/* So na tarefa ja criada: a visita nasce dentro da tarefa ("Marcar como visita") e pode voltar a ser tarefa. */}
            {current ? (
              <Field label="Tipo" span>
                <div className="segmented" role="group" aria-label="Tipo">
                  {(['Tarefa', 'Visita'] as ActivityKind[]).map((option) => (
                    <button
                      key={option}
                      type="button"
                      aria-pressed={kind === option}
                      className={`segmented__option${kind === option ? ' segmented__option--active' : ''}`}
                      onClick={() => {
                        setKind(option);
                        setVisitError({});
                      }}
                    >
                      {option}
                    </button>
                  ))}
                </div>
              </Field>
            ) : null}

            <Field label="Título" htmlFor="activity-title" required error={titleError ?? undefined} span>
              <TextInput
                id="activity-title"
                autoFocus={!current}
                value={title}
                invalid={Boolean(titleError)}
                placeholder={isVisit ? 'Ex.: Visita técnica à casa da família Silva' : 'Ex.: Refazer instalação elétrica da casa 2'}
                onChange={(event) => {
                  setTitle(event.target.value);
                  setTitleError(null);
                }}
              />
            </Field>

            {chooseProject ? (
              <Field
                label="Onde"
                htmlFor="activity-where"
                span
                error={projectError ?? undefined}
                hint={changingProject ? 'Ao salvar, a tarefa muda de projeto e os anexos vão junto.' : undefined}
              >
                <Select
                  id="activity-where"
                  value={isVisit && !selectedProjectId ? '' : whereValue(selectedProjectId, effectiveSector)}
                  invalid={Boolean(projectError)}
                  onChange={(event) => {
                    const value = event.target.value;
                    if (value.startsWith('p:')) setSelectedProjectId(value.slice(2));
                    else if (value.startsWith('s:')) {
                      setSelectedProjectId('');
                      setSector(value.slice(2) as VolunteerSector);
                    }
                    setProjectError(null);
                  }}
                >
                  {isVisit && !selectedProjectId ? <option value="">Escolha o projeto</option> : null}
                  {whereOptions(isVisit)}
                </Select>
              </Field>
            ) : null}

            {isVisit ? (
              <>
                <Field label="Dia da visita" htmlFor="activity-due" required error={visitError.day}>
                  <TextInput
                    id="activity-due"
                    type="date"
                    value={dueDate}
                    invalid={Boolean(visitError.day)}
                    onChange={(event) => {
                      setDueDate(event.target.value);
                      setVisitError((errors) => ({ ...errors, day: undefined }));
                    }}
                  />
                </Field>
                <Field label="Turno" htmlFor="activity-shift" required error={visitError.shift}>
                  <Select
                    id="activity-shift"
                    value={visitShift}
                    invalid={Boolean(visitError.shift)}
                    onChange={(event) => {
                      setVisitShift(event.target.value as Shift | '');
                      setVisitError((errors) => ({ ...errors, shift: undefined }));
                    }}
                  >
                    <option value="">Selecione</option>
                    {SHIFTS.map((option) => (
                      <option key={option} value={option}>
                        {shiftLabel(option)}
                      </option>
                    ))}
                  </Select>
                </Field>
              </>
            ) : null}

            {/* Coordenacao: quem esta livre no turno e mora mais perto (usa bairro e turnos das pessoas). */}
            {isVisit && canManage && selectedProjectId ? (
              <div className="span-2">
                <VisitPlanner
                  projectId={selectedProjectId}
                  date={dueDate}
                  shift={visitShift}
                  activityId={current?.id}
                  assignedId={assignedVolunteerId}
                  companionId={companionVolunteerId}
                  onPickSlot={(day, turn) => {
                    setDueDate(day);
                    setVisitShift(turn);
                    setVisitError((errors) => ({ ...errors, day: undefined, shift: undefined }));
                  }}
                  onPickPerson={pickPerson}
                  onPickBoth={(first, second) => {
                    setAssignedVolunteerId(first);
                    setCompanionVolunteerId(second);
                    setVisitError((errors) => ({ ...errors, people: undefined }));
                  }}
                />
              </div>
            ) : null}

            <Field
              label="Responsável"
              htmlFor="activity-owner"
              required={isVisit}
              error={isVisit ? visitError.people : undefined}
              hint={outsiderSelected ? 'Esta pessoa ainda não está na equipe e entra nela ao salvar.' : undefined}
            >
              <Select
                id="activity-owner"
                value={assignedVolunteerId}
                disabled={teamLoading}
                invalid={isVisit && Boolean(visitError.people) && !assignedVolunteerId}
                onChange={(event) => {
                  setAssignedVolunteerId(event.target.value);
                  setVisitError((errors) => ({ ...errors, people: undefined }));
                }}
              >
                <option value="">{isVisit ? 'Selecione' : 'Sem responsável'}</option>
                {personOptions(
                  companionVolunteerId,
                  selectedProjectId,
                  effectiveSector,
                  current?.assignedVolunteerId,
                  current?.assignedVolunteerName
                )}
              </Select>
            </Field>

            {isVisit ? (
              <Field label="Acompanhante" htmlFor="activity-companion" required>
                <Select
                  id="activity-companion"
                  value={companionVolunteerId}
                  disabled={teamLoading}
                  invalid={Boolean(visitError.people) && !companionVolunteerId}
                  onChange={(event) => {
                    setCompanionVolunteerId(event.target.value);
                    setVisitError((errors) => ({ ...errors, people: undefined }));
                  }}
                >
                  <option value="">Selecione</option>
                  {personOptions(assignedVolunteerId, selectedProjectId, effectiveSector)}
                </Select>
              </Field>
            ) : (
              <Field label="Prazo" htmlFor="activity-due">
                <TextInput
                  id="activity-due"
                  type="date"
                  value={dueDate}
                  onChange={(event) => setDueDate(event.target.value)}
                />
              </Field>
            )}

            {isVisit ? (
              <Field label="Hora" htmlFor="activity-time">
                <TextInput id="activity-time" type="time" value={visitTime} onChange={(event) => setVisitTime(event.target.value)} />
              </Field>
            ) : null}

            <Field label="Prioridade">
              <label className="checkbox">
                <input
                  type="checkbox"
                  checked={priority === 'Alta'}
                  onChange={(event) => setPriority(event.target.checked ? 'Alta' : 'Media')}
                />
                Urgente
              </label>
            </Field>

            {/* Tarefa nova sempre comeca sem iniciar; o status so aparece ao editar a visita. */}
            {current ? (
              <Field label="Status" htmlFor="activity-status" required>
                <Select
                  id="activity-status"
                  value={status}
                  onChange={(event) => setStatus(event.target.value as ActivityStatus)}
                >
                  {ACTIVITY_STATUSES.map((value) => (
                    <option key={value} value={value}>
                      {activityStatusLabel(value)}
                    </option>
                  ))}
                </Select>
              </Field>
            ) : null}

            {status === 'Bloqueada' ? (
              <Field label="O que está travando?" htmlFor="activity-blocked" span>
                <TextInput
                  id="activity-blocked"
                  maxLength={300}
                  value={blockedReason}
                  placeholder="Ex.: aguardando a doação do material"
                  onChange={(event) => setBlockedReason(event.target.value)}
                />
              </Field>
            ) : null}

            <Field label="Descrição" htmlFor="activity-description" span>
              <TextArea
                id="activity-description"
                value={description}
                placeholder={`O que precisa ser feito. ${SENSITIVE_DATA_HINT}`}
                onChange={(event) => setDescription(event.target.value)}
              />
            </Field>
          </div>

          <button type="submit" hidden aria-hidden="true" />
        </form>

        {/* Visita ja criada: checklist, anexos e comentarios ao lado do formulario (embaixo, no celular). */}
        {current ? <ActivityExtras activity={current} onChanged={() => (extrasChanged.current = true)} /> : null}
      </div>
    </Modal>
  );
}
