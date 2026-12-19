import { Suspense, lazy, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { activitiesApi, projectsApi, volunteersApi } from '../api/endpoints';
import { BlockActivityDialog } from '../components/projects/BlockActivityDialog';
import { ActivityFormModal } from '../components/projects/ActivityFormModal';
import { ArchivedTaskList } from '../components/tasks/ArchivedTaskList';
import type { CalendarMode } from '../components/tasks/TaskCalendar';
import { TaskList } from '../components/tasks/TaskList';
import type { QuickAction } from '../components/tasks/TaskQuickMenu';
import { involves, isOverdue, normalize, payloadOf, peopleOf, useJustDone, withStatus } from '../components/tasks/taskUtils';
import { Button } from '../components/ui/Button';
import { Field, Select, TextInput } from '../components/ui/Field';
import { Alert, ConfirmDialog, LoadError, Loading } from '../components/ui/Feedback';
import { FilterSheet } from '../components/ui/FilterSheet';
import { IconBoard, IconCalendarDays, IconClose, IconListBullet, IconPlus, IconSearch } from '../components/ui/Icons';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import type { Activity, ActivityStatus, SaveActivityPayload, Volunteer, VolunteerSector } from '../types/api';
import { UNLINKED_MESSAGE, VOLUNTEER_SECTORS, sectorLabel, shortDate, todayInputValue } from '../utils/format';
import { type NewTaskRequest, useNewTaskHandler, useTasksChanged } from '../utils/taskEvents';

// O quadro (e a biblioteca de arrastar e soltar) e o calendario so sao baixados quando alguem abre a visao.
const TaskBoard = lazy(() => import('../components/tasks/TaskBoard').then((module) => ({ default: module.TaskBoard })));
const TaskCalendar = lazy(() =>
  import('../components/tasks/TaskCalendar').then((module) => ({ default: module.TaskCalendar }))
);

/** Valor do filtro de responsavel para tarefas sem ninguem atribuido. */
const UNASSIGNED = 'nenhum';

/** Valor do filtro de projeto para as tarefas so do setor. */
const NO_PROJECT = 'nenhum';

/** Situacao (filtro "Situacao" e etiqueta): cada uma mostra so as tarefas daquele tipo. */
type Cut = 'atrasadas' | 'bloqueadas' | 'concluidas' | 'arquivadas';

const CUTS: Array<{ key: Cut; label: string; chip: string }> = [
  { key: 'atrasadas', label: 'Atrasadas', chip: 'Atrasadas' },
  { key: 'bloqueadas', label: 'Bloqueadas', chip: 'Bloqueadas' },
  { key: 'concluidas', label: 'Concluídas nos últimos 30 dias', chip: 'Concluídas (30 dias)' },
  // Vem de outra lista (a API so manda as arquivadas quando pedidas): ver archivedView.
  { key: 'arquivadas', label: 'Arquivadas', chip: 'Arquivadas' }
];

function matchesCut(activity: Activity, cut: Cut) {
  if (cut === 'atrasadas') return isOverdue(activity);
  if (cut === 'bloqueadas') return activity.status === 'Bloqueada';
  if (cut === 'arquivadas') return Boolean(activity.archivedAt);
  return activity.status === 'Concluida';
}

/** Etiqueta de um filtro ligado: o x aplica `clear` na URL. */
interface FilterChip {
  key: string;
  label: string;
  clear: Record<string, string | null>;
  /** A busca ja esta a mostra na barra do computador: a etiqueta dela e so do celular. */
  mobileOnly?: boolean;
}

/** Pares [id, nome] sem repeticao, em ordem alfabetica. */
function uniqueOptions(pairs: Array<[string, string]>) {
  return [...new Map(pairs).entries()].sort((a, b) => a[1].localeCompare(b[1]));
}

/**
 * Tarefas de todos os setores: as sem projeto (so do setor) e as dos projetos em planejamento ou em andamento (e as
 * concluidas dos ultimos 30 dias), em lista (por prazo) ou em quadro (por status). Visao e filtros (setor, programa,
 * projeto, responsavel) ficam na URL; ?tarefa=id abre a tarefa (link dos avisos e da busca).
 */
export function TasksPage() {
  const { user, canManage } = useAuth();
  const { notify, notifyError } = useToast();
  const [searchParams, setSearchParams] = useSearchParams();

  const [activities, setActivities] = useState<Activity[]>([]);
  const [volunteers, setVolunteers] = useState<Volunteer[]>([]);
  const [activeProjects, setActiveProjects] = useState<Array<{ id: string; name: string; programId: string | null }>>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState<Activity | null>(null);
  /** Tarefa nova, com o que o pedido trouxe (ex.: o dia clicado no calendario). */
  const [creating, setCreating] = useState<NewTaskRequest | null>(null);
  const navigate = useNavigate();
  // A tarefa aberta por esta tela entrou no historico (o "voltar" fecha): fechar pela tela volta uma entrada.
  const openedHere = useRef(false);
  /** Aberta por link (aviso, busca): ja nos comentarios, quando o aviso era de um. */
  const [focusComments, setFocusComments] = useState(false);
  /** Tarefa esperando o motivo do bloqueio. */
  const [blocking, setBlocking] = useState<Activity | null>(null);
  /** Arquivada esperando a confirmacao de "Excluir de vez". */
  const [deleting, setDeleting] = useState<Activity | null>(null);
  const [deleteBusy, setDeleteBusy] = useState(false);
  // Concluidas nesta visita: ficam riscadas no lugar, com "Desfazer" (igual ao Inicio e a aba do projeto).
  const justDone = useJustDone();

  const updateParams = useCallback(
    (changes: Record<string, string | null>) => {
      setSearchParams(
        (current) => {
          const next = new URLSearchParams(current);
          Object.entries(changes).forEach(([key, value]) => {
            if (value) next.set(key, value);
            else next.delete(key);
          });
          return next;
        },
        { replace: true }
      );
    },
    [setSearchParams]
  );

  const myVolunteerId = user?.volunteerId ?? null;
  // Arquivadas: so em lista (nao tem coluna no quadro nem dia no calendario).
  const archivedView = searchParams.get('recorte') === 'arquivadas';
  const view = archivedView ? 'lista' : (searchParams.get('visao') ?? 'lista');
  const showBoard = view === 'quadro';
  const showCalendar = view === 'calendario';
  const calendarMode: CalendarMode = searchParams.get('escala') === 'semana' ? 'semana' : 'mes';
  const calendarDay = /^\d{4}-\d{2}-\d{2}$/.test(searchParams.get('dia') ?? '') ? searchParams.get('dia')! : todayInputValue();
  // Sem escolha na URL: o voluntario comeca vendo as dele; a coordenacao, todas.
  const scopeParam = searchParams.get('de');
  const wantsMine = scopeParam ? scopeParam === 'minhas' : !canManage && Boolean(myVolunteerId);
  const mine = wantsMine && Boolean(myVolunteerId);
  const sectorParam = searchParams.get('setor');
  const sectorFilter = (VOLUNTEER_SECTORS.find((item) => item === sectorParam) ?? '') as VolunteerSector | '';
  const programFilter = searchParams.get('programa') ?? '';
  const projectFilter = searchParams.get('projeto') ?? '';
  const assigneeFilter = mine ? '' : (searchParams.get('responsavel') ?? '');
  const cut = (CUTS.find((item) => item.key === searchParams.get('recorte'))?.key ?? null) as Cut | null;
  const query = searchParams.get('busca') ?? '';

  const [search, setSearch] = useState(query);
  useEffect(() => {
    const timer = window.setTimeout(() => updateParams({ busca: search.trim() || null }), 300);
    return () => window.clearTimeout(timer);
  }, [search, updateParams]);

  // Links antigos: o atalho "Sem responsavel" virou a opcao do filtro Responsavel.
  useEffect(() => {
    if (searchParams.get('recorte') === 'sem-responsavel') {
      updateParams({ recorte: null, responsavel: UNASSIGNED, de: 'todas' });
    }
  }, [searchParams, updateParams]);

  // A tarefa aberta fica na URL (?tarefa=id): o link copiado, o aviso do sininho e a busca abrem a mesma tarefa. Ela
  // pode nao estar na lista (projeto pausado, concluida ha mais tempo): entao vem da API. O parametro sai ao fechar.
  const linkedId = searchParams.get('tarefa');
  // Ultimo link ja aberto: evita reabrir a tarefa que acabou de fechar enquanto a URL ainda nao mudou.
  const handledLink = useRef<string | null>(null);
  useEffect(() => {
    if (!linkedId) {
      handledLink.current = null;
      return;
    }
    if (loading || handledLink.current === linkedId) return;
    handledLink.current = linkedId;
    const comments = searchParams.get('comentarios') === '1';
    if (comments) updateParams({ comentarios: null });
    const listed = activities.find((activity) => activity.id === linkedId);
    const open = (activity: Activity) => {
      setFocusComments(comments);
      setEditing(activity);
    };
    if (listed) open(listed);
    else
      activitiesApi
        .get(linkedId)
        .then(open)
        .catch(() => {
          notifyError('Essa tarefa não existe mais: foi excluída.');
          updateParams({ tarefa: null });
        });
    // So quando o link muda, depois de a lista carregar.
  }, [linkedId, loading, activities, searchParams, updateParams, notifyError]);

  // Abrir a tarefa poe ?tarefa=id no historico: o "voltar" do navegador (e do celular) fecha a janela.
  const openTask = useCallback(
    (activity: Activity) => {
      handledLink.current = activity.id;
      setFocusComments(false);
      setEditing(activity);
      openedHere.current = true;
      setSearchParams((current) => {
        const next = new URLSearchParams(current);
        next.set('tarefa', activity.id);
        return next;
      });
    },
    [setSearchParams]
  );
  const closeTask = useCallback(() => {
    setEditing(null);
    if (openedHere.current) {
      openedHere.current = false;
      navigate(-1);
    } else updateParams({ tarefa: null, comentarios: null });
  }, [navigate, updateParams]);

  // Voltou (o parametro saiu da URL): a janela fecha.
  useEffect(() => {
    if (!linkedId) {
      openedHere.current = false;
      setEditing(null);
    }
  }, [linkedId]);

  // Filtrando por um projeto, a API manda todas as tarefas dele (mesmo pausado ou concluido, e concluidas antigas);
  // na lista "Arquivadas", so as arquivadas.
  const projectParam = searchParams.get('projeto') ?? '';
  const boardProject = projectParam && projectParam !== NO_PROJECT ? projectParam : undefined;

  /** silent: recarrega sem trocar a tela pelo "Carregando" (depois de salvar). */
  const load = useCallback(
    async (silent = false) => {
      if (!silent) setLoading(true);
      setError(null);
      try {
        setActivities(await (archivedView ? activitiesApi.archived() : activitiesApi.board(boardProject)));
      } catch (err) {
        setError(err instanceof ApiError ? err.message : 'Não foi possível carregar as tarefas.');
      } finally {
        setLoading(false);
      }
    },
    [archivedView, boardProject]
  );

  useEffect(() => {
    void load();
  }, [load]);

  // Tarefa criada pelo topo, restaurada pelo "Desfazer" de um aviso, item que virou tarefa: recarrega.
  useTasksChanged(() => void load(true));
  // "Nova tarefa" (topo, atalho C, calendario): aqui ela ja vem com os filtros da tela.
  useNewTaskHandler((request) => setCreating(request));

  useEffect(() => {
    volunteersApi.list(undefined, true).then(setVolunteers).catch(() => undefined);
    projectsApi
      .list({ sort: 'name' })
      .then((list) =>
        setActiveProjects(
          list
            .filter((project) => project.status === 'Planejamento' || project.status === 'EmAndamento')
            .map((project) => ({ id: project.id, name: project.name, programId: project.programId }))
        )
      )
      .catch(() => undefined);
  }, []);

  const programOptions = useMemo(
    () => uniqueOptions(activities.filter((a) => a.programId).map((a) => [a.programId!, a.programName ?? 'Programa'])),
    [activities]
  );
  const projectOptions = useMemo(
    () =>
      uniqueOptions(
        activities
          .filter((a) => a.projectId && (!programFilter || a.programId === programFilter))
          .map((a) => [a.projectId!, a.projectName ?? 'Projeto'])
      ),
    [activities, programFilter]
  );
  const assigneeOptions = useMemo(
    () =>
      uniqueOptions(
        activities.flatMap((a) => peopleOf(a).map((person): [string, string] => [person.id, person.name]))
      ),
    [activities]
  );

  // Filtros (sem o recorte): base dos numeros dos atalhos.
  const term = normalize(query.trim());
  const filtered = activities.filter((activity) => {
    // Na visita, o acompanhante tambem tem a tarefa.
    if (mine && !involves(activity, myVolunteerId)) return false;
    if (sectorFilter && activity.sector !== sectorFilter) return false;
    if (programFilter && activity.programId !== programFilter) return false;
    if (projectFilter === NO_PROJECT && activity.projectId) return false;
    if (projectFilter && projectFilter !== NO_PROJECT && activity.projectId !== projectFilter) return false;
    if (assigneeFilter === UNASSIGNED && activity.assignedVolunteerId) return false;
    if (assigneeFilter && assigneeFilter !== UNASSIGNED && !involves(activity, assigneeFilter)) return false;
    if (term && !normalize(`${activity.title} ${activity.projectName ?? ''} ${sectorLabel(activity.sector)}`).includes(term))
      return false;
    return true;
  });
  // A recem-concluida continua a vista mesmo num recorte que ela deixou de atender (ex.: atrasadas).
  const visible = cut
    ? filtered.filter((activity) => matchesCut(activity, cut) || justDone.before.has(activity.id))
    : filtered;

  const hasFilters = Boolean(
    term || scopeParam || sectorFilter || programFilter || projectFilter || assigneeFilter || (cut && cut !== 'arquivadas')
  );
  // O botao conta o que esta no painel; a busca fica a mostra no computador (no celular, vira etiqueta).
  const sheetFilters = [cut, sectorFilter, programFilter, projectFilter, assigneeFilter].filter(Boolean).length;
  const openCount = filtered.filter((activity) => activity.status !== 'Concluida').length;
  const lateCount = filtered.filter((activity) => isOverdue(activity)).length;
  // O que a tela mostra: a lista so tem as concluidas na situacao "Concluidas"; o quadro tem a coluna delas.
  const shownCount =
    showBoard || cut === 'concluidas' ? visible.length : visible.filter((activity) => activity.status !== 'Concluida').length;
  const nameOf = (options: Array<[string, string]>, id: string) => options.find(([key]) => key === id)?.[1] ?? '';

  // Etiquetas do que esta ligado, cada uma com o x que tira o filtro.
  const chips = ([
    cut ? { key: 'recorte', label: CUTS.find((item) => item.key === cut)!.chip, clear: { recorte: null } } : null,
    sectorFilter ? { key: 'setor', label: `Setor ${sectorLabel(sectorFilter)}`, clear: { setor: null } } : null,
    programFilter
      ? { key: 'programa', label: nameOf(programOptions, programFilter) || 'Programa', clear: { programa: null, projeto: null } }
      : null,
    projectFilter
      ? {
          key: 'projeto',
          label:
            projectFilter === NO_PROJECT
              ? 'Sem projeto'
              : nameOf(projectOptions, projectFilter) || activeProjects.find((p) => p.id === projectFilter)?.name || 'Projeto',
          clear: { projeto: null }
        }
      : null,
    assigneeFilter
      ? {
          key: 'responsavel',
          label: assigneeFilter === UNASSIGNED ? 'Sem responsável' : nameOf(assigneeOptions, assigneeFilter) || 'Responsável',
          clear: { responsavel: null }
        }
      : null,
    term ? { key: 'busca', label: `"${query.trim()}"`, clear: { busca: null }, mobileOnly: true } : null
  ] as Array<FilterChip | null>).filter((chip): chip is FilterChip => chip !== null);

  const projectChoices = programFilter
    ? activeProjects.filter((project) => project.programId === programFilter)
    : activeProjects;

  /** Limpa busca e filtros; Minhas | Todas fica como esta. */
  function clearFilters() {
    setSearch('');
    updateParams({ busca: null, setor: null, programa: null, projeto: null, responsavel: null, recorte: null });
  }

  const searchField = (id: string) => (
    <span className="search">
      <IconSearch className="search__icon" />
      <TextInput
        id={id}
        placeholder="Buscar tarefa, projeto ou setor"
        value={search}
        onChange={(event) => setSearch(event.target.value)}
        aria-label="Buscar tarefas"
      />
    </span>
  );

  /** Bloquear pergunta antes o que esta travando; os demais status mudam direto. */
  function requestStatus(activity: Activity, status: ActivityStatus) {
    if (activity.status === status) return;
    if (status === 'Concluida') justDone.remember(activity);
    else justDone.forget(activity.id);
    if (status === 'Bloqueada') setBlocking(activity);
    else void changeStatus(activity, status);
  }

  /**
   * Criacao rapida no quadro: so o titulo, no status da coluna. O resto vem do que a tela mostra (regra FO2): o projeto
   * e o setor do filtro, e o responsavel do filtro (ou quem cria, em "Minhas").
   */
  async function quickAdd(title: string, status: ActivityStatus) {
    const project = projectFilter && projectFilter !== NO_PROJECT ? projectFilter : null;
    const mySector = volunteers.find((volunteer) => volunteer.id === myVolunteerId)?.sector;
    const assignee = mine ? myVolunteerId : assigneeFilter && assigneeFilter !== UNASSIGNED ? assigneeFilter : null;
    try {
      const created = await activitiesApi.create({
        projectId: project,
        sector: sectorFilter || mySector || (project ? 'Projetos' : 'Gestao'),
        title,
        description: null,
        assignedVolunteerId: assignee,
        status,
        priority: 'Media',
        dueDate: null,
        blockedReason: null,
        kind: 'Tarefa',
        visitShift: null,
        visitTime: null,
        companionVolunteerId: null
      });
      setActivities((current) => [...current, created]);
      notify('Tarefa criada');
      return true;
    } catch (err) {
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível criar a tarefa.');
      return false;
    }
  }

  /** Desmarcar ou "Desfazer": volta ao status de antes (com o motivo, se estava bloqueada); sem ele, nao iniciada. */
  function reopen(activity: Activity) {
    const before = justDone.before.get(activity.id);
    justDone.forget(activity.id);
    void changeStatus(activity, before?.status ?? 'AFazer', before?.blockedReason ?? null);
  }

  const replaceActivity = (next: Activity) =>
    setActivities((current) => current.map((item) => (item.id === next.id ? next : item)));
  const dropActivity = (id: string) => setActivities((current) => current.filter((item) => item.id !== id));

  /**
   * Muda um campo sem abrir a tarefa (menu rapido, arrastar no calendario): a tela muda na hora, o pedido vai depois e
   * o aviso oferece "Desfazer", que regrava a tarefa como estava (regras R3 e R4).
   */
  async function saveChanges(activity: Activity, changes: Partial<SaveActivityPayload>, message: string) {
    const person = changes.assignedVolunteerId !== undefined
      ? volunteers.find((volunteer) => volunteer.id === changes.assignedVolunteerId) ?? null
      : undefined;
    replaceActivity({
      ...activity,
      ...changes,
      ...(person !== undefined
        ? {
            assignedVolunteerName: person?.name ?? null,
            assignedVolunteerPhotoUrl: person?.photoUrl ?? null
          }
        : {})
    } as Activity);
    try {
      const saved = await activitiesApi.update(activity.id, { ...payloadOf(activity), ...changes });
      replaceActivity(saved);
      notify(message, {
        label: 'Desfazer',
        onClick: () =>
          void activitiesApi
            .update(activity.id, payloadOf(activity))
            .then((restored) => {
              replaceActivity(restored);
              notify('Alteração desfeita');
            })
            .catch((err) => notifyError(err instanceof ApiError ? err.message : 'Não foi possível desfazer.'))
      });
    } catch (err) {
      replaceActivity(activity);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível atualizar a tarefa.');
    }
  }

  /** Menu rapido "..." e "Assumir" da linha e do cartao. */
  function quickAction(activity: Activity, action: QuickAction) {
    switch (action.type) {
      case 'archive':
        return void archiveTask(activity);
      case 'restore':
        return void restoreTask(activity);
      case 'assume':
        return void saveChanges(activity, { assignedVolunteerId: myVolunteerId }, 'A tarefa agora é sua');
      case 'assign': {
        const name = volunteers.find((volunteer) => volunteer.id === action.volunteerId)?.name;
        return void saveChanges(
          activity,
          { assignedVolunteerId: action.volunteerId },
          action.volunteerId ? `Responsável: ${name ?? 'escolhido'}` : 'Tarefa sem responsável'
        );
      }
      case 'due':
        return void saveChanges(
          activity,
          { dueDate: action.dueDate },
          action.dueDate ? `Prazo: ${shortDate(action.dueDate)}` : 'Prazo retirado'
        );
      case 'urgent':
        return void saveChanges(
          activity,
          { priority: action.urgent ? 'Alta' : 'Media' },
          action.urgent ? 'Marcada como urgente' : 'Não é mais urgente'
        );
    }
  }

  const quick = { myVolunteerId, people: volunteers, onAction: quickAction };

  /** Arquivar: some da lista na hora, com "Desfazer" (que restaura). */
  async function archiveTask(activity: Activity) {
    dropActivity(activity.id);
    try {
      await activitiesApi.archive(activity.id);
      notify('Tarefa arquivada', {
        label: 'Desfazer',
        onClick: () =>
          void activitiesApi
            .restore(activity.id)
            .then(() => {
              notify('Tarefa restaurada');
              void load(true);
            })
            .catch((err) => notifyError(err instanceof ApiError ? err.message : 'Não foi possível restaurar a tarefa.'))
      });
    } catch (err) {
      void load(true);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível arquivar a tarefa.');
    }
  }

  /** Restaurar (lista de arquivadas): volta para o quadro como estava, com "Desfazer" (que arquiva de novo). */
  async function restoreTask(activity: Activity) {
    dropActivity(activity.id);
    try {
      await activitiesApi.restore(activity.id);
      notify('Tarefa restaurada', {
        label: 'Desfazer',
        onClick: () =>
          void activitiesApi
            .archive(activity.id)
            .then(() => {
              notify('Tarefa arquivada');
              void load(true);
            })
            .catch((err) => notifyError(err instanceof ApiError ? err.message : 'Não foi possível arquivar a tarefa.'))
      });
    } catch (err) {
      void load(true);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível restaurar a tarefa.');
    }
  }

  async function deleteTask(activity: Activity) {
    setDeleteBusy(true);
    try {
      await activitiesApi.remove(activity.id);
      dropActivity(activity.id);
      setDeleting(null);
      notify('Tarefa excluída');
    } catch (err) {
      setDeleting(null);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível excluir a tarefa.');
    } finally {
      setDeleteBusy(false);
    }
  }

  async function changeStatus(activity: Activity, status: ActivityStatus, blockedReason: string | null = null) {
    const replace = (next: Activity) =>
      setActivities((current) => current.map((item) => (item.id === next.id ? next : item)));

    replace(withStatus(activity, status, blockedReason));
    try {
      replace(await activitiesApi.updateStatus(activity.id, status, blockedReason));
    } catch (err) {
      replace(activity);
      if (status === 'Concluida') justDone.forget(activity.id);
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível atualizar a tarefa.');
    }
  }

  return (
    <>
      <div className="page-head">
        <div className="page-head__text">
          <h1>Tarefas</h1>
          <p className="page-head__desc">
            {archivedView ? `${filtered.length} arquivada${filtered.length === 1 ? '' : 's'}` : `${openCount} em aberto`}
            {!archivedView && lateCount > 0 ? (
              <>
                {' · '}
                <button
                  type="button"
                  className="link-button summary-line__late"
                  title={cut === 'atrasadas' ? 'Mostrar todas' : 'Mostrar só as atrasadas'}
                  onClick={() => updateParams({ recorte: cut === 'atrasadas' ? null : 'atrasadas' })}
                >
                  {lateCount} atrasada{lateCount === 1 ? '' : 's'}
                </button>
              </>
            ) : null}
          </p>
        </div>
        <div className="page-head__actions">
          <Button variant="primary" icon={<IconPlus size={15} />} onClick={() => setCreating({})}>
            Nova tarefa
          </Button>
        </div>
      </div>

      {/* Uma linha so: de quem, busca, filtros e, no canto, lista ou quadro. */}
      <div className="toolbar task-toolbar">
        <div className="segmented" role="group" aria-label="De quem">
          <button
            type="button"
            className={`segmented__option${wantsMine ? ' segmented__option--active' : ''}`}
            aria-pressed={wantsMine}
            onClick={() => updateParams({ de: 'minhas', responsavel: null })}
          >
            Minhas
          </button>
          <button
            type="button"
            className={`segmented__option${wantsMine ? '' : ' segmented__option--active'}`}
            aria-pressed={!wantsMine}
            onClick={() => updateParams({ de: 'todas' })}
          >
            Todas
          </button>
        </div>

        <div className="task-toolbar__search">{searchField('task-search')}</div>

        <FilterSheet
          active={sheetFilters}
          canClear={sheetFilters > 0 || Boolean(term)}
          onClear={clearFilters}
          resultLabel={`Ver ${shownCount} ${shownCount === 1 ? 'tarefa' : 'tarefas'}`}
        >
          {/* No celular a busca nao cabe na barra: fica aqui. */}
          <div className="filter-sheet__mobile-only">
            <Field label="Buscar" htmlFor="task-search-sheet">
              {searchField('task-search-sheet')}
            </Field>
          </div>

          <Field label="Situação" htmlFor="task-cut">
            <Select id="task-cut" value={cut ?? ''} onChange={(event) => updateParams({ recorte: event.target.value || null })}>
              <option value="">Todas</option>
              {CUTS.map((item) => (
                <option key={item.key} value={item.key}>
                  {item.label}
                  {item.key !== 'concluidas' && item.key !== 'arquivadas' && !archivedView
                    ? ` (${filtered.filter((activity) => matchesCut(activity, item.key)).length})`
                    : ''}
                </option>
              ))}
            </Select>
          </Field>

          <Field label="Setor" htmlFor="task-sector">
            <Select id="task-sector" value={sectorFilter} onChange={(event) => updateParams({ setor: event.target.value || null })}>
              <option value="">Todos os setores</option>
              {VOLUNTEER_SECTORS.map((item) => (
                <option key={item} value={item}>
                  {sectorLabel(item)}
                </option>
              ))}
            </Select>
          </Field>

          <Field label="Programa" htmlFor="task-program">
            <Select
              id="task-program"
              value={programFilter}
              onChange={(event) => updateParams({ programa: event.target.value || null, projeto: null })}
            >
              <option value="">Todos os programas</option>
              {programOptions.map(([id, name]) => (
                <option key={id} value={id}>
                  {name}
                </option>
              ))}
            </Select>
          </Field>

          <Field label="Projeto" htmlFor="task-project">
            <Select id="task-project" value={projectFilter} onChange={(event) => updateParams({ projeto: event.target.value || null })}>
              <option value="">Todos os projetos</option>
              {!programFilter ? <option value={NO_PROJECT}>Sem projeto (só do setor)</option> : null}
              {projectOptions.map(([id, name]) => (
                <option key={id} value={id}>
                  {name}
                </option>
              ))}
            </Select>
          </Field>

          {!wantsMine ? (
            <Field label="Responsável" htmlFor="task-assignee">
              <Select
                id="task-assignee"
                value={assigneeFilter}
                onChange={(event) => updateParams({ responsavel: event.target.value || null })}
              >
                <option value="">Todos os responsáveis</option>
                {assigneeOptions.map(([id, name]) => (
                  <option key={id} value={id}>
                    {name}
                  </option>
                ))}
                <option value={UNASSIGNED}>Sem responsável</option>
              </Select>
            </Field>
          ) : null}
        </FilterSheet>

        <div className="toolbar__right">
          {/* Igual ao Lista | Mapa de Projetos; no celular, sem espaco, fica so o icone. */}
          <div className="segmented" role="group" aria-label="Exibir como">
            <button
              type="button"
              className={`segmented__option${view === 'lista' ? ' segmented__option--active' : ''}`}
              aria-pressed={view === 'lista'}
              aria-label="Lista"
              onClick={() => updateParams({ visao: null })}
            >
              <IconListBullet size={15} />
              <span className="segmented__text">Lista</span>
            </button>
            <button
              type="button"
              className={`segmented__option${showBoard ? ' segmented__option--active' : ''}`}
              aria-pressed={showBoard}
              aria-label="Quadro"
              onClick={() => updateParams({ visao: 'quadro', recorte: archivedView ? null : cut })}
            >
              <IconBoard size={15} />
              <span className="segmented__text">Quadro</span>
            </button>
            <button
              type="button"
              className={`segmented__option${showCalendar ? ' segmented__option--active' : ''}`}
              aria-pressed={showCalendar}
              aria-label="Calendário"
              onClick={() => updateParams({ visao: 'calendario', recorte: archivedView ? null : cut })}
            >
              <IconCalendarDays size={15} />
              <span className="segmented__text">Calendário</span>
            </button>
          </div>
        </div>
      </div>

      {chips.length > 0 ? (
        <div
          className={`filter-chips${chips.every((chip) => chip.mobileOnly) ? ' filter-chips--mobile' : ''}`}
          role="group"
          aria-label="Filtros ligados"
        >
          {chips.map((chip) => (
            <button
              key={chip.key}
              type="button"
              className={`chip chip--active filter-chip${chip.mobileOnly ? ' filter-chip--mobile' : ''}`}
              title="Tirar este filtro"
              aria-label={`Tirar o filtro ${chip.label}`}
              onClick={() => {
                if (chip.key === 'busca') setSearch('');
                updateParams(chip.clear);
              }}
            >
              {chip.label}
              <IconClose size={12} />
            </button>
          ))}
          {chips.length > 1 ? (
            <button type="button" className="link-button" onClick={clearFilters}>
              Limpar tudo
            </button>
          ) : null}
        </div>
      ) : null}

      {wantsMine && !myVolunteerId ? (
        <Alert kind="info">{UNLINKED_MESSAGE}</Alert>
      ) : error ? (
        <LoadError message={error} onRetry={() => void load()} />
      ) : loading ? (
        <section className="panel">
          <Loading label="Carregando tarefas…" />
        </section>
      ) : archivedView ? (
        <ArchivedTaskList
          activities={visible}
          hasFilters={hasFilters}
          canDelete={canManage}
          onOpen={openTask}
          onRestore={(activity) => void restoreTask(activity)}
          onDelete={setDeleting}
        />
      ) : showCalendar ? (
        <Suspense
          fallback={
            <section className="panel">
              <Loading label="Carregando o calendário…" />
            </section>
          }
        >
          <TaskCalendar
            activities={visible}
            mode={calendarMode}
            anchor={calendarDay}
            onNavigate={(mode, day) =>
              updateParams({ escala: mode === 'semana' ? 'semana' : null, dia: day === todayInputValue() ? null : day })
            }
            onOpen={openTask}
            onMove={(activity, day) =>
              void saveChanges(activity, { dueDate: day }, `${activity.kind === 'Visita' ? 'Visita' : 'Prazo'}: ${shortDate(day)}`)
            }
            onCreate={(day) => setCreating({ dueDate: day })}
          />
        </Suspense>
      ) : showBoard ? (
        <Suspense
          fallback={
            <section className="panel">
              <Loading label="Carregando o quadro…" />
            </section>
          }
        >
          <TaskBoard
            activities={visible}
            hasFilters={hasFilters}
            onOpen={openTask}
            onRequestStatus={requestStatus}
            onQuickAdd={quickAdd}
            quick={quick}
          />
        </Suspense>
      ) : (
        <TaskList
          activities={visible}
          showDone={cut === 'concluidas'}
          hasFilters={hasFilters}
          before={justDone.before}
          onOpen={openTask}
          onRequestStatus={requestStatus}
          onReopen={reopen}
          quick={quick}
        />
      )}

      {editing ? (
        <ActivityFormModal
          projectId={editing.projectId ?? ''}
          projects={activeProjects}
          activity={editing}
          volunteers={volunteers}
          focusComments={focusComments}
          manageHistory={false}
          onClose={closeTask}
          onSaved={() => {
            closeTask();
            void load(true);
          }}
          onExtrasChanged={() => void load(true)}
        />
      ) : null}

      {blocking ? (
        <BlockActivityDialog
          title={blocking.title}
          onCancel={() => setBlocking(null)}
          onConfirm={(reason) => {
            setBlocking(null);
            void changeStatus(blocking, 'Bloqueada', reason);
          }}
        />
      ) : null}

      {deleting ? (
        <ConfirmDialog
          title="Excluir tarefa de vez"
          message={`"${deleting.title}" sai de vez da plataforma, com o checklist e os comentários. Não dá para desfazer.`}
          confirmLabel="Excluir de vez"
          destructive
          busy={deleteBusy}
          onCancel={() => setDeleting(null)}
          onConfirm={() => void deleteTask(deleting)}
        />
      ) : null}

      {creating ? (
        <ActivityFormModal
          // O pedido pode trazer o projeto; filtrando por um projeto, ele ja vem escolhido; por um programa, so os
          // projetos dele aparecem. O setor do filtro e o dia clicado no calendario tambem ja vem escolhidos.
          projectId={
            creating.projectId ??
            (projectFilter && projectFilter !== NO_PROJECT
              ? projectFilter
              : programFilter && projectChoices.length === 1
                ? projectChoices[0].id
                : '')
          }
          projects={projectChoices}
          initialSector={sectorFilter || undefined}
          initialKind={creating.kind}
          initialDueDate={creating.dueDate}
          activity={null}
          volunteers={volunteers}
          onClose={() => setCreating(null)}
          onSaved={() => {
            setCreating(null);
            void load(true);
          }}
        />
      ) : null}
    </>
  );
}
