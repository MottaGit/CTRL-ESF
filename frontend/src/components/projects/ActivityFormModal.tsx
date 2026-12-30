import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { activitiesApi, volunteersApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { useToast } from '../../context/ToastContext';
import type {
  Activity,
  ActivityChanges,
  ActivityPriority,
  ActivityStatus,
  ProjectVolunteer,
  SaveActivityPayload,
  Tag,
  Volunteer,
  VolunteerLoad
} from '../../types/api';
import { SENSITIVE_DATA_HINT, daysFromToday, emptyToNull, formatDateTime, volunteerStatusLabel } from '../../utils/format';
import { useSectors, useTags } from '../../utils/labels';
import { emitTasksChanged } from '../../utils/taskEvents';
import { taskPath } from '../tasks/taskUtils';
import { ActivityStatusSelect } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Field, Select, TextArea, TextInput } from '../ui/Field';
import { Alert, ConfirmDialog } from '../ui/Feedback';
import { IconArchive, IconBell, IconCheck, IconLink, IconRestore, IconTrash } from '../ui/Icons';
import { InlineText } from '../ui/InlineEdit';
import { linkify } from '../ui/Linkify';
import { Menu, type MenuItem } from '../ui/Menu';
import { Modal } from '../ui/Modal';
import { labelStyle } from '../ui/LabelChip';
import { TagPicker } from '../ui/TagPicker';
import { ActivityExtras } from './ActivityExtras';
import { BlockActivityDialog } from './BlockActivityDialog';

/** Nome com a carga ao lado, na lista de responsaveis: "Ana Aumond · 3 em aberto", "Edu Grehs · afastado". */
function ownerOptionLabel(name: string, load: VolunteerLoad | undefined) {
  if (!load) return name;
  const extras = [
    load.status !== 'Ativo' ? volunteerStatusLabel(load.status).toLowerCase() : null,
    load.openActivities > 0 ? `${load.openActivities} em aberto` : null
  ].filter(Boolean);
  return extras.length > 0 ? `${name} · ${extras.join(' · ')}` : name;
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
  /** Tarefa nova: id do setor que ja vem escolhido (o filtro da tela Tarefas). Sem ele, na tarefa sem projeto, o de quem cria. */
  initialSector?: string;
  /** Tarefa nova: etiquetas que ja vem escolhidas (o filtro da tela Tarefas). */
  initialTagIds?: string[];
  activity: Activity | null;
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
 * (descricao, checklist, anexos, comentarios) e propriedades a direita, com status e "Concluir" no topo. Tarefa nova abre
 * direto no formulario curto.
 */
export function ActivityFormModal({
  projectId,
  projects,
  activity,
  team,
  volunteers,
  onClose,
  onSaved,
  onExtrasChanged,
  focusComments = false,
  initialSector,
  initialTagIds,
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

  // A tarefa existente abre para ler e se edita no lugar; o formulario e so o da tarefa nova.
  const [mode, setMode] = useState<'view' | 'create'>(activity ? 'view' : 'create');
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

  // Formulario da tarefa nova.
  const sectors = useSectors();
  const allTags = useTags();
  const [selectedProjectId, setSelectedProjectId] = useState(projectId);
  const [title, setTitle] = useState('');
  // Vazio: ainda nao escolhido (na tarefa sem projeto, vale o de quem cria, ver effectiveSector).
  const [sector, setSector] = useState(initialSector ?? '');
  const [description, setDescription] = useState('');
  const [assignedVolunteerId, setAssignedVolunteerId] = useState('');
  const [priority, setPriority] = useState<ActivityPriority>('Media');
  const [dueDate, setDueDate] = useState(initialDueDate ?? '');
  const [tagIds, setTagIds] = useState<string[]>(initialTagIds ?? []);
  const chosenTags = tagIds.flatMap((id) => allTags.filter((tag) => tag.id === id));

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

  // Na tarefa sem projeto, o setor que vale enquanto ninguem escolhe e o de quem cria (o servidor faz o mesmo).
  const mySectorId = allVolunteers.find((volunteer) => volunteer.id === user?.volunteerId)?.sector?.id ?? '';
  const effectiveSector = sector || (selectedProjectId ? '' : mySectorId);
  // O responsavel recebe os avisos da tarefa sempre, siga ou nao.
  const inTask = Boolean(user?.volunteerId) && current?.assignedVolunteerId === user?.volunteerId;

  // A lista de projetos pode nao ter o da tarefa (projeto pausado ou concluido): ele entra no comeco.
  const projectChoices =
    projects && current?.projectId && !projects.some((project) => project.id === current.projectId)
      ? [{ id: current.projectId, name: current.projectName ?? 'Projeto atual' }, ...projects]
      : (projects ?? []);

  const teamLoading = !team && loadedTeam === null;
  const currentTeam = team ?? loadedTeam ?? [];
  const teamIds = new Set(currentTeam.map((member) => member.volunteerId));
  const others = allVolunteers.filter((volunteer) => !teamIds.has(volunteer.id));
  const outsiderSelected =
    Boolean(selectedProjectId) && !teamLoading && Boolean(assignedVolunteerId) && !teamIds.has(assignedVolunteerId);

  // Carga de cada pessoa (tarefas em aberto e situacao), ao lado do nome na escolha do responsavel.
  const [load, setLoad] = useState<Map<string, VolunteerLoad> | null>(null);
  useEffect(() => {
    if (load) return;
    volunteersApi
      .load()
      .then((list) => setLoad(new Map(list.map((item) => [item.volunteerId, item]))))
      .catch(() => setLoad(new Map()));
  }, [load]);

  const [titleError, setTitleError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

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
   * Edicao no lugar: grava so o campo trocado (a janela pode estar aberta ha tempo, e outra pessoa ter mudado o
   * resto). Devolve a mensagem de erro (o campo mostra) ou nada. quiet: o erro fica so no campo, sem o aviso no topo.
   */
  async function saveField(changes: ActivityChanges, quiet = false): Promise<string | null> {
    if (!current) return null;
    setViewError(null);
    try {
      const result = await activitiesApi.update(current.id, changes);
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
    if (title.trim().length < 3) {
      setTitleError('Informe um título com ao menos 3 caracteres.');
      return;
    }

    const payload: SaveActivityPayload = {
      projectId: selectedProjectId || null,
      sectorId: effectiveSector || null,
      title: title.trim(),
      description: emptyToNull(description),
      assignedVolunteerId: assignedVolunteerId || null,
      status: 'AFazer',
      priority,
      dueDate: dueDate || null,
      blockedReason: null,
      tagIds
    };

    setSaving(true);
    try {
      // Criar abre a tarefa nova, para montar o checklist e anexar.
      const result = await activitiesApi.create(payload);
      notify('Tarefa criada');
      setCurrent(result);
      setSaved(true);
      setMode('view');
    } catch (err) {
      setFormError(err instanceof ApiError ? err.message : 'Não foi possível salvar a tarefa.');
    } finally {
      setSaving(false);
    }
  }

  /** Etiquetas na leitura: mudam na hora e voltam se o servidor recusar (R4). */
  async function saveTags(tags: Tag[]) {
    if (!current) return;
    const before = current.tags;
    setCurrent({ ...current, tags });
    const missingIn = (list: Tag[]) => (tag: Tag) => !list.some((item) => item.id === tag.id);
    const problem = await saveField({
      addTagIds: tags.filter(missingIn(before)).map((tag) => tag.id),
      removeTagIds: before.filter(missingIn(tags)).map((tag) => tag.id)
    });
    if (problem) setCurrent((latest) => (latest ? { ...latest, tags: before } : latest));
  }

  /** "Assumir": a tarefa sem responsavel passa para quem esta logado (que entra na equipe, se ainda nao estava). */
  async function assume() {
    if (!current || !user?.volunteerId) return;
    const problem = await saveField({ assignedVolunteerId: user.volunteerId });
    if (!problem) notify('A tarefa agora é sua');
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
   * setor, quem e do setor primeiro. Quem ja esta na tarefa e nao aparece nas listas (ex.: afastado) continua como opcao.
   */
  function personOptions(projectScoped: string, sectorScoped: string, keepId?: string | null, keepName?: string | null) {
    const option = (volunteer: { id: string; name: string }) => (
      <option key={volunteer.id} value={volunteer.id}>
        {ownerOptionLabel(volunteer.name, load?.get(volunteer.id))}
      </option>
    );
    const listed = (id: string) =>
      allVolunteers.some((volunteer) => volunteer.id === id) || currentTeam.some((member) => member.volunteerId === id);
    const keep = keepId && !listed(keepId) ? option({ id: keepId, name: keepName ?? 'Responsável atual' }) : null;

    if (!projectScoped) {
      const sameSector = sectorScoped ? allVolunteers.filter((volunteer) => volunteer.sector?.id === sectorScoped) : [];
      const rest = allVolunteers.filter((volunteer) => !sameSector.includes(volunteer));
      const sectorName = sameSector[0]?.sector?.name ?? '';
      return (
        <>
          {keep}
          {sameSector.length > 0 ? <optgroup label={`Setor ${sectorName}`}>{sameSector.map(option)}</optgroup> : null}
          {rest.length > 0 ? (
            <optgroup label={sameSector.length > 0 ? 'Outros voluntários' : 'Voluntários'}>{rest.map(option)}</optgroup>
          ) : null}
        </>
      );
    }

    return (
      <>
        {keep}
        <optgroup label="Equipe do projeto">
          {currentTeam.map((member) => option({ id: member.volunteerId, name: member.name }))}
        </optgroup>
        {others.length > 0 ? <optgroup label="Outros voluntários (entram na equipe)">{others.map(option)}</optgroup> : null}
      </>
    );
  }

  /** Opcoes de projeto: "Sem projeto" (a tarefa fica so no setor) e os projetos que a tela passou. */
  function projectOptions() {
    return (
      <>
        <option value="">Sem projeto</option>
        {projectChoices.map((project) => (
          <option key={project.id} value={project.id}>
            {project.name}
          </option>
        ))}
      </>
    );
  }

  /**
   * Opcoes de setor. "Sem setor" sai quando nao vale: na tarefa nova sem projeto, o servidor poe o setor de quem cria
   * (so aparece quando e mesmo o valor, se a pessoa nao tem setor). Setor que nao esta mais na lista continua como opcao.
   */
  function sectorOptions(value: string, allowNone: boolean, currentName?: string) {
    const unknown = value !== '' && !sectors.some((item) => item.id === value);
    return (
      <>
        {allowNone || value === '' ? <option value="">Sem setor</option> : null}
        {unknown ? <option value={value}>{currentName ?? 'Setor atual'}</option> : null}
        {sectors.map((item) => (
          <option key={item.id} value={item.id}>
            {item.name}
          </option>
        ))}
      </>
    );
  }

  /** Cor do setor escolhido (a bolinha ao lado do nome, regra C1). */
  function sectorColor(sectorId: string, fallback?: string | null) {
    return sectors.find((item) => item.id === sectorId)?.color ?? fallback ?? null;
  }

  // ---------- leitura, com edicao no lugar ----------
  if (mode === 'view' && current) {
    const done = current.status === 'Concluida';
    const due = dueNote(current.dueDate, done);
    // Arquivada: so leitura, com "Restaurar" (e "Excluir de vez" para a coordenacao) na faixa do topo.
    const archived = Boolean(current.archivedAt);
    const sectorId = current.sector?.id ?? '';
    const dotColor = sectorId ? sectorColor(sectorId, current.sector?.color) : null;

    const menuItems: MenuItem[] = archived
      ? [{ label: 'Copiar link', icon: <IconLink size={15} />, onSelect: () => void copyLink() }]
      : [
          { label: 'Copiar link', icon: <IconLink size={15} />, onSelect: () => void copyLink() },
          { label: 'Arquivar tarefa', icon: <IconArchive size={15} />, onSelect: () => void archive() }
        ];

    /**
     * Linha de propriedade: rotulo curto a esquerda e o valor a direita, que se edita no proprio lugar (Jira, Linear).
     * Os valores nao tem moldura parada; a moldura aparece ao passar o mouse e no foco, e cada um grava na hora.
     */
    const prop = (label: string, content: ReactNode, htmlFor?: string) => (
      <div className="task-prop">
        <dt className="task-prop__label">{htmlFor ? <label htmlFor={htmlFor}>{label}</label> : label}</dt>
        <dd className="task-prop__value">{content}</dd>
      </div>
    );

    // Seguir vai no cabecalho, ao lado do "...", como o "observar" do Jira e o "Seguir" do Trello. Quem e responsavel
    // recebe os avisos de qualquer jeito: para ele o botao nao mudaria nada e da lugar a uma linha no rodape.
    const followButton =
      canFollow && following !== null && !inTask && !archived ? (
        <Button
          small
          variant={following ? 'default' : 'ghost'}
          icon={<IconBell size={14} />}
          aria-pressed={following}
          title={following ? 'Você recebe os avisos desta tarefa no sininho' : 'Receber os avisos desta tarefa no sininho'}
          onClick={() => void toggleFollow()}
        >
          {following ? 'Seguindo' : 'Seguir'}
        </Button>
      ) : null;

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
          size="item"
          onClose={close}
          history={manageHistory}
          actions={
            <>
              {followButton}
              <Menu items={menuItems} label="Mais ações da tarefa" />
            </>
          }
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
                <h3 className="task-detail__heading">Descrição</h3>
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

                <dl className="task-props">
                  {prop(
                    'Responsável',
                    <div className="task-prop__row">
                      <Select
                        id="task-owner"
                        className={current.assignedVolunteerId ? undefined : 'is-empty'}
                        value={current.assignedVolunteerId ?? ''}
                        disabled={teamLoading}
                        onChange={(event) => void saveField({ assignedVolunteerId: event.target.value || null })}
                      >
                        <option value="">Sem responsável</option>
                        {personOptions(
                          current.projectId ?? '',
                          sectorId,
                          current.assignedVolunteerId,
                          current.assignedVolunteerName
                        )}
                      </Select>
                      {!current.assignedVolunteerId && user?.volunteerId && !done ? (
                        <button type="button" className="link-button task-prop__aside" onClick={() => void assume()}>
                          Assumir
                        </button>
                      ) : null}
                    </div>,
                    'task-owner'
                  )}

                  {prop(
                    'Prazo',
                    <div className="task-prop__stack">
                      <TextInput
                        id="task-due"
                        type="date"
                        className={dueDraft ? undefined : 'is-empty'}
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

                  {/*
                    Onde a tarefa fica: projeto e setor sao dois campos independentes (o servidor ja os trata assim). Antes
                    um campo "Onde" misturava os dois numa lista so e repetia o projeto do subtitulo.
                  */}
                  {prop(
                    'Projeto',
                    chooseProject ? (
                      <Select
                        id="task-project"
                        className={current.projectId ? undefined : 'is-empty'}
                        value={current.projectId ?? ''}
                        onChange={(event) => {
                          const next = event.target.value;
                          // O setor fica como estava nas duas direcoes.
                          void saveField({ projectId: next || null }).then((problem) => {
                            if (!problem) notify(next ? 'Tarefa movida para o projeto' : 'Tarefa tirada do projeto');
                          });
                        }}
                      >
                        {projectOptions()}
                      </Select>
                    ) : current.projectId ? (
                      // Para outra tela, a troca de pagina ja fecha a janela (fechar antes desfaria a navegacao na tela
                      // Tarefas, que fecha voltando o historico); no proprio projeto, fecha aqui.
                      <Link
                        className="task-prop__link"
                        to={`/projetos/${current.projectId}`}
                        onClick={() => {
                          if (window.location.pathname === `/projetos/${current.projectId}`) close();
                        }}
                      >
                        {current.projectName ?? 'Abrir o projeto'}
                      </Link>
                    ) : (
                      <span className="task-prop__static is-empty">Sem projeto</span>
                    ),
                    chooseProject ? 'task-project' : undefined
                  )}

                  {prop(
                    'Setor',
                    <div className={`task-prop__sector${dotColor ? ' has-dot' : ''}`} style={dotColor ? labelStyle(dotColor) : undefined}>
                      <Select
                        id="task-sector"
                        className={sectorId ? undefined : 'is-empty'}
                        value={sectorId}
                        onChange={(event) => void saveField({ sectorId: event.target.value || null })}
                      >
                        {sectorOptions(sectorId, true, current.sector?.name)}
                      </Select>
                    </div>,
                    'task-sector'
                  )}

                  {prop(
                    'Etiquetas',
                    <TagPicker id="task-tags" align="end" value={current.tags} onChange={(tags) => void saveTags(tags)} onError={setViewError} />,
                    'task-tags'
                  )}

                  {!done
                    ? prop(
                        'Prioridade',
                        <Select
                          id="task-priority"
                          className={current.priority === 'Alta' ? 'is-urgent' : 'is-empty'}
                          value={current.priority === 'Alta' ? 'Alta' : 'Media'}
                          onChange={(event) => void saveField({ priority: event.target.value as ActivityPriority })}
                        >
                          <option value="Media">Normal</option>
                          <option value="Alta">Urgente</option>
                        </Select>,
                        'task-priority'
                      )
                    : null}
                </dl>
              </fieldset>

              <div className="task-detail__meta">
                <p>
                  Criada {createdByName ? `por ${createdByName} ` : ''}em {formatDateTime(current.createdAt)}
                </p>
                {current.completedAt ? <p>Concluída em {formatDateTime(current.completedAt)}</p> : null}
                {canFollow && following !== null && inTask ? (
                  <p className="task-detail__follow-note">
                    <IconBell size={14} />
                    Você recebe os avisos desta tarefa por ser responsável.
                  </p>
                ) : null}
              </div>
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

  // ---------- formulario curto da tarefa nova ----------
  return (
    <Modal
      guardChanges
      title="Nova tarefa"
      onClose={close}
      history={manageHistory}
      footer={
        <>
          <Button onClick={close}>Cancelar</Button>
          <Button variant="primary" loading={saving} onClick={(event) => void handleSubmit(event)}>
            Criar tarefa
          </Button>
        </>
      }
    >
      <form onSubmit={handleSubmit}>
        {formError ? (
          <div className="mb-16">
            <Alert kind="error">{formError}</Alert>
          </div>
        ) : null}

        <div className="form-grid">
          <Field label="Título" htmlFor="activity-title" required error={titleError ?? undefined} span>
            <TextInput
              id="activity-title"
              autoFocus
              value={title}
              invalid={Boolean(titleError)}
              placeholder="Ex.: Refazer instalação elétrica da casa 2"
              onChange={(event) => {
                setTitle(event.target.value);
                setTitleError(null);
              }}
            />
          </Field>

          {chooseProject ? (
            <>
              <Field label="Projeto" htmlFor="activity-project">
                <Select
                  id="activity-project"
                  value={selectedProjectId}
                  onChange={(event) => setSelectedProjectId(event.target.value)}
                >
                  {projectOptions()}
                </Select>
              </Field>
              <Field label="Setor" htmlFor="activity-sector">
                <Select id="activity-sector" value={effectiveSector} onChange={(event) => setSector(event.target.value)}>
                  {sectorOptions(effectiveSector, Boolean(selectedProjectId))}
                </Select>
              </Field>
            </>
          ) : null}

          <Field
            label="Responsável"
            htmlFor="activity-owner"
            hint={outsiderSelected ? 'Esta pessoa ainda não está na equipe e entra nela ao salvar.' : undefined}
          >
            <Select
              id="activity-owner"
              value={assignedVolunteerId}
              disabled={teamLoading}
              onChange={(event) => setAssignedVolunteerId(event.target.value)}
            >
              <option value="">Sem responsável</option>
              {personOptions(selectedProjectId, effectiveSector)}
            </Select>
          </Field>

          <Field label="Prazo" htmlFor="activity-due">
            <TextInput id="activity-due" type="date" value={dueDate} onChange={(event) => setDueDate(event.target.value)} />
          </Field>

          <Field label="Etiquetas" htmlFor="activity-tags" span>
            <TagPicker
              id="activity-tags"
              value={chosenTags}
              onChange={(tags) => setTagIds(tags.map((tag) => tag.id))}
              onError={setFormError}
            />
          </Field>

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
    </Modal>
  );
}
