import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { activitiesApi, projectsApi, volunteersApi } from '../api/endpoints';
import { AgendaCalendar, type AgendaProjectDate, type CalendarMode } from '../components/agenda/AgendaCalendar';
import { agendaOrigin } from '../components/layout/sections';
import { ActivityFormModal } from '../components/projects/ActivityFormModal';
import { involves, undoOf } from '../components/tasks/taskUtils';
import { useTaskInUrl } from '../components/tasks/useTaskInUrl';
import { Alert, LoadError, Loading } from '../components/ui/Feedback';
import { IconChevronLeft } from '../components/ui/Icons';
import { Select } from '../components/ui/Field';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import type { Activity, ProjectListItem, Volunteer } from '../types/api';
import { UNLINKED_MESSAGE, shortDate, todayInputValue } from '../utils/format';
import { labelFromParam, useTags } from '../utils/labels';
import { requestNewTask, useTasksChanged } from '../utils/taskEvents';
import { useLatestRequest } from '../utils/useLatestRequest';

/** Projetos que entram na agenda: os abertos (concluido e cancelado ja nao tem o que marcar). */
const OPEN_STATUSES = new Set(['Planejamento', 'EmAndamento', 'Pausado']);

function projectDatesOf(projects: ProjectListItem[]): AgendaProjectDate[] {
  return projects
    .filter((project) => !project.isArchived && OPEN_STATUSES.has(project.status))
    .flatMap((project) => {
      const base = { projectId: project.id, name: project.name, icon: project.programIcon, color: project.programColor };
      const dates: AgendaProjectDate[] = [{ ...base, day: project.startDate.slice(0, 10), kind: 'inicio', late: false }];
      if (project.endDateForecast)
        dates.push({ ...base, day: project.endDateForecast.slice(0, 10), kind: 'fim', late: project.isLate });
      return dates;
    });
}

/**
 * Agenda do nucleo (icone de calendario no topo): os prazos das tarefas e o inicio e a previsao de termino
 * dos projetos abertos, em mes ou semana. Minhas | Todas, a escala e o dia ficam na URL (?de, ?escala, ?dia), e a
 * tarefa aberta tambem (?tarefa=id). Os links antigos da visao Calendario de Tarefas chegam aqui.
 */
export function AgendaPage() {
  const { user, canManage } = useAuth();
  const { notify, notifyError } = useToast();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  // Tela de onde a Agenda foi aberta pelo icone do topo (lida uma vez: os filtros mudam o endereco, nao a origem).
  const [origin] = useState(agendaOrigin);

  const [activities, setActivities] = useState<Activity[]>([]);
  const [projects, setProjects] = useState<ProjectListItem[]>([]);
  const [volunteers, setVolunteers] = useState<Volunteer[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const { editing, focusComments, openTask, closeTask } = useTaskInUrl(activities, loading);

  const updateParams = useCallback(
    (changes: Record<string, string | null>) =>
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
      ),
    [setSearchParams]
  );

  const myVolunteerId = user?.volunteerId ?? null;
  // Sem escolha na URL: o voluntario comeca vendo o que e dele; a coordenacao, tudo (igual a tela Tarefas).
  const scopeParam = searchParams.get('de');
  const wantsMine = scopeParam ? scopeParam === 'minhas' : !canManage && Boolean(myVolunteerId);
  const mine = wantsMine && Boolean(myVolunteerId);
  const mode: CalendarMode = searchParams.get('escala') === 'semana' ? 'semana' : 'mes';
  const dayParam = searchParams.get('dia') ?? '';
  const anchor = /^\d{4}-\d{2}-\d{2}$/.test(dayParam) ? dayParam : todayInputValue();
  // Etiqueta (?etiqueta=id): so as tarefas e os projetos com ela.
  const tags = useTags();
  const tagId = labelFromParam(tags, searchParams.get('etiqueta'));
  const hasTag = (item: { tags: Array<{ id: string }> }) => !tagId || item.tags.some((tag) => tag.id === tagId);

  /** silent: recarrega sem trocar a tela pelo "Carregando" (depois de salvar). */
  const startRequest = useLatestRequest();
  const load = useCallback(
    async (silent = false) => {
      const isCurrent = startRequest();
      if (!silent) setLoading(true);
      setError(null);
      try {
        // Em "Minhas", os projetos em que a pessoa e responsavel ou esta na equipe (como no Inicio).
        const [tasks, list] = await Promise.all([
          activitiesApi.board(),
          projectsApi.list({ sort: 'name', memberVolunteerId: mine ? (myVolunteerId ?? undefined) : undefined })
        ]);
        if (!isCurrent()) return;
        setActivities(tasks);
        setProjects(list);
      } catch (err) {
        if (isCurrent()) setError(err instanceof ApiError ? err.message : 'Não foi possível carregar a agenda.');
      } finally {
        if (isCurrent()) setLoading(false);
      }
    },
    [startRequest, mine, myVolunteerId]
  );

  useEffect(() => {
    void load();
  }, [load]);

  // Tarefa criada pelo topo ou pelo "+" de um dia, restaurada, item que virou tarefa: recarrega.
  useTasksChanged(() => void load(true));

  useEffect(() => {
    volunteersApi.list(undefined, true).then(setVolunteers).catch(() => undefined);
  }, []);

  const visible = activities.filter((activity) => (!mine || involves(activity, myVolunteerId)) && hasTag(activity));
  const projectDates = useMemo(
    () => projectDatesOf(tagId ? projects.filter((project) => project.tags.some((tag) => tag.id === tagId)) : projects),
    [projects, tagId]
  );
  const activeProjects = useMemo(
    () =>
      projects
        .filter((project) => project.status === 'Planejamento' || project.status === 'EmAndamento')
        .map((project) => ({ id: project.id, name: project.name, programId: project.programId })),
    [projects]
  );

  const replaceActivity = (next: Activity) =>
    setActivities((current) => current.map((item) => (item.id === next.id ? next : item)));

  /** Arrastar para outro dia: a data muda na hora, o pedido vai depois e o aviso oferece "Desfazer" (R3, R4). */
  async function moveTask(activity: Activity, day: string) {
    const changes = { dueDate: day };
    replaceActivity({ ...activity, ...changes });
    try {
      replaceActivity(await activitiesApi.update(activity.id, changes));
      notify(`Prazo: ${shortDate(day)}`, {
        label: 'Desfazer',
        onClick: () =>
          void activitiesApi
            .update(activity.id, undoOf(activity, changes))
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

  return (
    <>
      {/* A Agenda nao tem item no menu: quem chegou pelo icone do topo volta para a tela de onde veio. */}
      {origin ? (
        <div className="mb-12">
          <Link to={origin.path} className="btn btn--sm btn--ghost">
            <IconChevronLeft size={15} />
            {origin.title}
          </Link>
        </div>
      ) : null}

      <div className="page-head">
        <div className="page-head__text">
          <h1>Agenda</h1>
        </div>
      </div>

      <div className="toolbar">
        <div className="segmented" role="group" aria-label="De quem">
          <button
            type="button"
            className={`segmented__option${wantsMine ? ' segmented__option--active' : ''}`}
            aria-pressed={wantsMine}
            onClick={() => updateParams({ de: 'minhas' })}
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
        {tags.length > 0 || tagId ? (
          <Select
            aria-label="Etiqueta"
            value={tagId}
            onChange={(event) => updateParams({ etiqueta: event.target.value || null })}
          >
            <option value="">Todas as etiquetas</option>
            {tags.map((tag) => (
              <option key={tag.id} value={tag.id}>
                {tag.name}
              </option>
            ))}
          </Select>
        ) : null}
      </div>

      {wantsMine && !myVolunteerId ? (
        <Alert kind="info">{UNLINKED_MESSAGE}</Alert>
      ) : error ? (
        <LoadError message={error} onRetry={() => void load()} />
      ) : loading ? (
        <section className="panel">
          <Loading label="Carregando a agenda…" />
        </section>
      ) : (
        <AgendaCalendar
          activities={visible}
          projectDates={projectDates}
          mode={mode}
          anchor={anchor}
          onNavigate={(nextMode, day) =>
            updateParams({ escala: nextMode === 'semana' ? 'semana' : null, dia: day === todayInputValue() ? null : day })
          }
          onOpen={openTask}
          onOpenProject={(projectId) => navigate(`/projetos/${projectId}`)}
          onMove={(activity, day) => void moveTask(activity, day)}
          onCreate={(day) => requestNewTask({ dueDate: day })}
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
    </>
  );
}
