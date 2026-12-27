import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../api/client';
import { dashboardApi, filesApi, projectUpdatesApi, projectsApi, volunteersApi } from '../api/endpoints';
import { TermCallout } from '../components/documents/MyTermPanel';
import { ProjectDiary } from '../components/home/ProjectDiary';
import { TodoList } from '../components/home/TodoList';
import { ActivityFormModal } from '../components/projects/ActivityFormModal';
import { isOverdue } from '../components/tasks/taskUtils';
import { BirthdayBadge } from '../components/ui/Badge';
import { Alert, Loading } from '../components/ui/Feedback';
import { IconCheck } from '../components/ui/Icons';
import { AvailabilityCallout } from '../components/volunteers/Availability';
import { useAuth } from '../context/AuthContext';
import { keepForOffline } from '../offline/offline';
import type { Activity, Dashboard, IdleVolunteer, SetupStatus, Volunteer } from '../types/api';
import { birthdayLabel, birthdayOffset, displayName, longDay, nearDay, todayLabel } from '../utils/format';
import { shortProjectName } from '../utils/projectName';
import { useTasksChanged } from '../utils/taskEvents';

/** Quantas pessoas sem tarefa aparecem antes do "Ver todas". */
const IDLE_VISIBLE = 6;

/** Janela de aniversarios: os que passaram ha poucos dias e os que vem pela frente. */
const BIRTHDAYS_DAYS_BACK = 5;
const BIRTHDAYS_DAYS_AHEAD = 14;

/** "1 tarefa" / "3 tarefas" e afins. */
function plural(count: number, singular: string, pluralForm: string) {
  return `${count} ${count === 1 ? singular : pluralForm}`;
}

/**
 * Inicio: o que a pessoa logada tem para fazer e o que aconteceu por ultimo nos projetos dela, com os aniversarios ao
 * lado. A coordenacao ve tambem, na frase do topo, o que pede atencao no nucleo e, ao lado, quem esta sem tarefa; a
 * administracao de um nucleo que esta comecando, os primeiros passos.
 */
export function HomePage() {
  const { user, canManage, isAdmin } = useAuth();

  const [data, setData] = useState<Dashboard | null>(null);
  const [volunteers, setVolunteers] = useState<Volunteer[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [opened, setOpened] = useState<Activity | null>(null);

  const load = useCallback(async (silent = false) => {
    if (!silent) setLoading(true);
    setError(null);
    try {
      setData(await dashboardApi.get());
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Não foi possível carregar o início.');
    } finally {
      setLoading(false);
    }
  }, []);

  // Tarefa criada pelo "Nova tarefa" do topo, restaurada ou que virou de um item: o Inicio se atualiza.
  useTasksChanged(() => void load(true));

  useEffect(() => {
    void load();
    volunteersApi
      .list()
      .then(setVolunteers)
      .catch(() => setVolunteers([]));
  }, [load]);

  // Os projetos da pessoa ficam guardados no aparelho para consultar em campo, mesmo os que ela nao abriu: o projeto,
  // a primeira pagina do Andamento e os arquivos (as mesmas chamadas que as abas fazem).
  useEffect(() => {
    data?.myProjects.forEach((project) =>
      keepForOffline(`project:${project.id}`, () =>
        Promise.all([
          projectsApi.get(project.id),
          projectUpdatesApi.listByProject(project.id),
          filesApi.listByProject(project.id)
        ])
      )
    );
  }, [data]);

  if (loading) return <Loading label="Carregando…" />;

  if (error) {
    return (
      <Alert kind="error">
        {error}{' '}
        <button className="btn btn--sm ml-8" onClick={() => void load()}>
          Tentar de novo
        </button>
      </Alert>
    );
  }

  if (!data) return null;

  const activeVolunteers = (volunteers ?? []).filter((volunteer) => volunteer.status === 'Ativo');
  const projectNames = new Map(data.myProjects.map((p) => [p.id, shortProjectName(p.name, p.programName).title]));

  return (
    <div className="home">
      <header>
        <h1>{todayLabel()}</h1>
        <Lead data={data} firstName={displayName(user).split(' ')[0]} showOrg={canManage && !data.setup} />
        <TermCallout volunteerId={user?.volunteerId ?? null} />
        <AvailabilityCallout volunteerId={user?.volunteerId ?? null} />
      </header>

      {isAdmin && data.setup ? <FirstSteps setup={data.setup} /> : null}

      <div className="home__cols">
        <div className="home__main">
          <TodoList
            tasks={data.myTasks}
            total={data.mine?.open ?? 0}
            items={data.myChecklistItems}
            projectLabel={(id, name) => (id && projectNames.get(id)) || name}
            onOpen={setOpened}
            onChanged={() => void load(true)}
          />
          {user?.volunteerId ? <ProjectDiary projects={data.myProjects} /> : null}
        </div>

        <aside className="home__side" aria-label="Pessoas do núcleo">
          {canManage ? <IdlePeople people={data.idle} /> : null}
          {volunteers ? <Birthdays volunteers={volunteers} /> : null}
        </aside>
      </div>

      {opened ? (
        <ActivityFormModal
          projectId={opened.projectId ?? ''}
          activity={opened}
          volunteers={activeVolunteers}
          onClose={() => setOpened(null)}
          onSaved={() => {
            setOpened(null);
            void load(true);
          }}
          onExtrasChanged={() => void load(true)}
        />
      ) : null}
    </div>
  );
}

/** O dia em uma ou duas frases: as tarefas da pessoa e, para a coordenacao, o que pede atencao no nucleo. */
function Lead({ data, firstName, showOrg }: { data: Dashboard; firstName: string; showOrg: boolean }) {
  const own = ownSentence(data);
  if (!own && !showOrg) return null;
  return (
    <p className="home__lead">
      {own ? `${firstName}, ${own} ` : null}
      {showOrg ? <OrgSentence org={data.org} /> : null}
    </p>
  );
}

/** "você tem uma tarefa vencida desde quarta." (null: o acesso nao esta vinculado a um voluntario.) */
function ownSentence({ mine, myTasks }: Dashboard) {
  if (!mine) return null;
  if (mine.open === 0) return 'você não tem tarefas em aberto.';

  // A API manda as tarefas pelo prazo: a primeira vencida e a mais antiga, a primeira com prazo e a proxima.
  const oldest = myTasks.find(isOverdue)?.dueDate;
  if (mine.late > 0) {
    const since = oldest ? `desde ${nearDay(oldest) ?? longDay(oldest)}` : null;
    return mine.late === 1
      ? `você tem uma tarefa vencida${since ? ` ${since}` : ''}.`
      : `você tem ${mine.late} tarefas vencidas${since ? `, a mais antiga ${since}` : ''}.`;
  }
  const next = myTasks.find((task) => task.dueDate)?.dueDate;
  const when = next ? `vence ${nearDay(next) ?? `em ${longDay(next)}`}` : null;
  return mine.open === 1
    ? `você tem uma tarefa em aberto, ${when ? `que ${when}` : 'sem prazo'}.`
    : `você tem ${mine.open} tarefas em aberto${when ? `; a próxima ${when}` : ', todas sem prazo'}.`;
}

/** Coordenacao: o que pede atencao no nucleo. Cada numero e um link para a lista correspondente. */
function OrgSentence({ org }: { org: Dashboard['org'] }) {
  const late = '/tarefas?de=todas&recorte=atrasadas';
  const blocked = '/tarefas?de=todas&recorte=bloqueadas';
  const count = (value: number, one: string, many: string) => (value === 1 ? one : `${value}\u00a0${many}`);

  return (
    <>
      {org.lateTasks > 0 ? (
        <>
          No núcleo há{' '}
          <Link className="home__late" to={late}>
            {count(org.lateTasks, 'uma tarefa atrasada', 'tarefas atrasadas')}
          </Link>
          {org.blockedTasks > 0 ? (
            <>
              {' e '}
              <Link to={blocked}>{count(org.blockedTasks, 'uma bloqueada', 'bloqueadas')}</Link>
            </>
          ) : null}
        </>
      ) : org.blockedTasks > 0 ? (
        <>
          No núcleo há{' '}
          <Link to={blocked}>{count(org.blockedTasks, 'uma tarefa bloqueada', 'tarefas bloqueadas')}</Link>
        </>
      ) : (
        'No núcleo não há tarefa atrasada nem bloqueada'
      )}
      {'; '}
      {org.staleProjects > 0 ? (
        <>
          <Link to="/projetos?parados=1">{count(org.staleProjects, 'um projeto', 'projetos')}</Link>{' '}
          {org.staleProjects === 1 ? 'está' : 'estão'} sem registro há mais de 30 dias.
        </>
      ) : (
        'nenhum projeto está parado.'
      )}
    </>
  );
}

/**
 * Primeiros passos de um nucleo novo (so a administracao ve): cada passo se marca sozinho quando e feito, e o quadro
 * some quando o primeiro projeto e criado.
 */
function FirstSteps({ setup }: { setup: SetupStatus }) {
  const steps = [
    {
      done: setup.organizationDone,
      title: 'Complete os dados do núcleo',
      hint: 'CNPJ, quem assina os termos e certificados e o logo dos relatórios.',
      to: '/configuracoes?aba=organizacao',
      action: 'Abrir dados'
    },
    {
      done: setup.programDone,
      title: 'Crie um programa',
      hint: 'Agrupa os projetos do mesmo tipo (ex.: banheiros, hortas). Em Projetos, botão "Novo programa".',
      to: '/projetos',
      action: 'Ir para Projetos'
    },
    {
      done: setup.teamDone,
      title: 'Cadastre a equipe e dê acesso',
      hint: 'Cadastre os voluntários e, na página de cada um, use "Dar acesso" para mandar o link.',
      to: '/voluntarios',
      action: 'Ir para Voluntários'
    },
    {
      done: false,
      title: 'Crie o primeiro projeto',
      hint: 'Com ele criado, este quadro sai do Início.',
      to: '/projetos?novo=1',
      action: 'Novo projeto'
    }
  ];

  return (
    <section className="panel first-steps" aria-label="Primeiros passos">
      <div className="panel__head">
        <h2>Primeiros passos</h2>
        <span className="field__hint">O núcleo está começando: estes passos deixam tudo pronto para o primeiro projeto.</span>
      </div>
      <ol className="first-steps__list">
        {steps.map((step, index) => (
          <li key={step.title} className={`first-steps__item${step.done ? ' first-steps__item--done' : ''}`}>
            <span className="first-steps__mark" aria-hidden="true">
              {step.done ? <IconCheck size={14} /> : index + 1}
            </span>
            <span className="first-steps__text">
              <span className="first-steps__title">
                {step.title}
                {step.done ? <span className="sr-only"> (feito)</span> : null}
              </span>
              <span className="field__hint">{step.hint}</span>
            </span>
            {!step.done ? (
              <Link className="btn btn--sm" to={step.to}>
                {step.action}
              </Link>
            ) : null}
          </li>
        ))}
      </ol>
    </section>
  );
}

/**
 * Coordenacao: voluntarios ativos sem nenhuma tarefa em aberto, para chamar quem esta parado. Quem nao esta em nenhum
 * projeto vem primeiro (a API ja manda nessa ordem).
 */
function IdlePeople({ people }: { people: IdleVolunteer[] }) {
  const [showAll, setShowAll] = useState(false);
  const shown = showAll ? people : people.slice(0, IDLE_VISIBLE);

  return (
    <section aria-labelledby="home-idle">
      <h2 id="home-idle">Sem tarefa agora</h2>
      {people.length === 0 ? (
        <p className="home-people__sub">Todos os voluntários ativos têm alguma tarefa em aberto.</p>
      ) : (
        <ul className="home-people">
          {shown.map((person) => (
            <li key={person.volunteerId}>
              <Link className="home-people__link" to={`/voluntarios/${person.volunteerId}`}>
                {person.name}
                <span className="home-people__sub">
                  {person.projects === 0 ? 'sem projeto' : `em ${plural(person.projects, 'projeto', 'projetos')}`}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
      {people.length > IDLE_VISIBLE ? (
        <button type="button" className="link-button home-people__more" onClick={() => setShowAll(!showAll)}>
          {showAll ? 'Mostrar menos' : `Ver todas as ${people.length} pessoas`}
        </button>
      ) : null}
    </section>
  );
}

/** "foi há 3 dias", "foi ontem", "amanhã, 28 de dezembro", "30 de dezembro, em 3 dias". */
function birthdayWhen(day: number, month: number, offset: number) {
  if (offset < 0) return offset === -1 ? 'foi ontem' : `foi há ${-offset} dias`;
  const label = birthdayLabel(day, month);
  return offset === 1 ? `amanhã, ${label}` : `${label}, em ${offset} dias`;
}

/**
 * Aniversariantes dos ultimos 5 dias e dos proximos 14 (pela data local de quem esta usando), so de quem
 * ainda faz parte da organizacao (ativos e afastados).
 */
function Birthdays({ volunteers }: { volunteers: Volunteer[] }) {
  const people = volunteers
    .filter((volunteer) => volunteer.status === 'Ativo' || volunteer.status === 'Afastado')
    .flatMap((volunteer) => {
      if (!volunteer.birthDay || !volunteer.birthMonth) return [];
      const offset = birthdayOffset(volunteer.birthDay, volunteer.birthMonth, BIRTHDAYS_DAYS_BACK, BIRTHDAYS_DAYS_AHEAD);
      return offset === null ? [] : [{ volunteer, day: volunteer.birthDay, month: volunteer.birthMonth, offset }];
    })
    .sort((a, b) => a.offset - b.offset || a.volunteer.name.localeCompare(b.volunteer.name));

  return (
    <section aria-labelledby="home-birthdays">
      <h2 id="home-birthdays">Aniversários</h2>
      {people.length === 0 ? (
        <p className="home-people__sub">Ninguém nos próximos {BIRTHDAYS_DAYS_AHEAD} dias.</p>
      ) : (
        <ul className="home-people">
          {people.map(({ volunteer, day, month, offset }) => (
            <li key={volunteer.id}>
              <Link className="home-people__link" to={`/voluntarios/${volunteer.id}`}>
                {volunteer.name}
                <span className="home-people__sub">
                  {offset === 0 ? <BirthdayBadge /> : birthdayWhen(day, month, offset)}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
