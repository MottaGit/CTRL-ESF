import { useEffect, useMemo, useRef, useState, type CSSProperties, type ReactNode } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { publicApi } from '../api/endpoints';
import { AvailabilityGrid } from '../components/volunteers/Availability';
import { BrandMark } from '../components/ui/BrandMark';
import { Button } from '../components/ui/Button';
import { Alert } from '../components/ui/Feedback';
import { Field, TextArea, TextInput } from '../components/ui/Field';
import { IconCheck, IconChevronLeft } from '../components/ui/Icons';
import type { ApplicationForm, AvailabilitySlot, Shift, TaskInterest, WeekDay } from '../types/api';
import { CAUSE_ICONS } from '../utils/applications';
import { programHex } from '../utils/programs';

/** Passos do formulario, na ordem; o tempo e so uma ideia para quem preenche. */
const STEPS = [
  { title: 'Você', minutes: 1 },
  { title: 'O que você gostaria de fazer', minutes: 2 },
  { title: 'Seu jeito', minutes: 2 },
  { title: 'O que você já sabe', minutes: 2 },
  { title: 'Causas e tempo', minutes: 2 },
  { title: 'Em suas palavras', minutes: 3 }
];

const PROUD_MAX = 600;
const MOTIVATION_MAX = 400;
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

interface Draft {
  step: number;
  /** Ate onde a pessoa ja chegou: os passos anteriores ficam clicaveis. */
  reached: number;
  name: string;
  email: string;
  phone: string;
  instagram: string;
  homeDistrict: string;
  homeCity: string;
  availability: AvailabilitySlot[];
  educationLevel: string | null;
  educationStatus: string | null;
  course: string;
  institution: string;
  sources: string[];
  tasks: Record<string, TaskInterest>;
  /** Cartao da vez no passo 2 (passou do ultimo: terminou). */
  taskIndex: number;
  pairs: Array<number | null>;
  groupRoles: string[];
  leadDone: string | null;
  leadDetail: string;
  leadInterest: string | null;
  skills: Record<string, number>;
  credentials: string[];
  skillsExtra: string;
  causes: string[];
  hours: string | null;
  mode: string | null;
  proudOf: string;
  motivation: string;
  isAdult: boolean;
  acceptsPrivacy: boolean;
}

type Patch = Partial<Draft> | ((current: Draft) => Partial<Draft>);

function emptyDraft(pairs: number): Draft {
  return {
    step: 0,
    reached: 0,
    name: '',
    email: '',
    phone: '',
    instagram: '',
    homeDistrict: '',
    homeCity: '',
    availability: [],
    educationLevel: null,
    educationStatus: null,
    course: '',
    institution: '',
    sources: [],
    tasks: {},
    taskIndex: 0,
    pairs: Array.from({ length: pairs }, () => null),
    groupRoles: [],
    leadDone: null,
    leadDetail: '',
    leadInterest: null,
    skills: {},
    credentials: [],
    skillsExtra: '',
    causes: [],
    hours: null,
    mode: null,
    proudOf: '',
    motivation: '',
    isAdult: false,
    acceptsPrivacy: false
  };
}

const draftKey = (token: string) => `esf.inscricao.${token}`;
/** Link de acompanhamento de quem ja enviou por este aparelho (para nao se inscrever duas vezes sem querer). */
const sentKey = (token: string) => `esf.inscricao.enviada.${token}`;

function loadDraft(token: string, pairs: number): Draft {
  try {
    const raw = localStorage.getItem(draftKey(token));
    if (raw) {
      const saved = { ...emptyDraft(pairs), ...(JSON.parse(raw) as Partial<Draft>) };
      if (saved.pairs.length !== pairs) saved.pairs = emptyDraft(pairs).pairs;
      return saved;
    }
  } catch {
    // Rascunho estragado: comeca de novo.
  }
  return emptyDraft(pairs);
}

const toggle = (list: string[], value: string) => (list.includes(value) ? list.filter((v) => v !== value) : [...list, value]);

/** Botao de escolha (chip): um ou varios marcados, com aria-pressed. */
function Choice({
  on,
  onClick,
  disabled,
  children
}: {
  on: boolean;
  onClick: () => void;
  disabled?: boolean;
  children: ReactNode;
}) {
  return (
    <button
      type="button"
      className={`apply-chip${on ? ' apply-chip--on' : ''}${disabled ? ' apply-chip--dim' : ''}`}
      aria-pressed={on}
      onClick={onClick}
    >
      {children}
    </button>
  );
}

function Question({ title, hint, children }: { title: string; hint?: string; children: ReactNode }) {
  return (
    <section className="apply-question">
      <h2>{title}</h2>
      {hint ? <p className="apply-question__hint">{hint}</p> : null}
      {children}
    </section>
  );
}

/**
 * Formulario publico de inscricao de voluntarios (/inscricao/{codigo}), sem login. O link e continuo: a equipe so
 * pausa ou retoma. As respostas ficam no aparelho ate enviar; depois a pessoa vai para o link de acompanhamento.
 */
export function ApplyPage() {
  const { token = '' } = useParams();
  const navigate = useNavigate();
  const [form, setForm] = useState<ApplicationForm | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [draft, setDraft] = useState<Draft | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [sending, setSending] = useState(false);
  // Campo isca: escondido de quem ve a tela; robo que preenche tudo e descartado no servidor.
  const [website, setWebsite] = useState('');
  const topRef = useRef<HTMLDivElement>(null);
  const errorRef = useRef<HTMLDivElement>(null);

  // O aviso fica no fim do passo: no celular, a lista longa o deixa fora da tela.
  useEffect(() => {
    if (error) errorRef.current?.scrollIntoView({ block: 'center', behavior: 'smooth' });
  }, [error]);
  const sentLink = useMemo(() => localStorage.getItem(sentKey(token)), [token]);

  useEffect(() => {
    let active = true;
    publicApi
      .applicationForm(token)
      .then((data) => {
        if (!active) return;
        setForm(data);
        setDraft(loadDraft(token, data.catalog.pairs.length));
      })
      .catch((err) => {
        if (!active) return;
        setLoadError(
          err instanceof ApiError && err.status !== 404
            ? err.message
            : 'Este link de inscrição não existe ou está pausado no momento. Confira o endereço com quem te enviou.'
        );
      });
    return () => {
      active = false;
    };
  }, [token]);

  // Fora dos buscadores e com o titulo do nucleo na aba.
  useEffect(() => {
    const previousTitle = document.title;
    if (form) document.title = `Inscrição · ${form.organizationName}`;
    const robots = document.createElement('meta');
    robots.name = 'robots';
    robots.content = 'noindex';
    document.head.appendChild(robots);
    return () => {
      document.title = previousTitle;
      robots.remove();
    };
  }, [form]);

  // O rascunho fica no aparelho a cada mudanca.
  useEffect(() => {
    if (!draft) return;
    try {
      localStorage.setItem(draftKey(token), JSON.stringify(draft));
    } catch {
      // Sem espaco ou navegacao privada: segue sem rascunho.
    }
  }, [draft, token]);

  if (loadError) {
    return (
      <div className="public-page">
        <main className="public-page__main">
          <div className="public-empty">
            <h1>Inscrição indisponível</h1>
            <p>{loadError}</p>
          </div>
        </main>
      </div>
    );
  }

  if (!form || !draft) {
    return (
      <div className="public-page">
        <main className="public-page__main">
          <div className="public-empty" aria-busy="true">
            <span className="spinner spinner--lg" />
            <p>Carregando…</p>
          </div>
        </main>
      </div>
    );
  }

  const catalog = form.catalog;
  // Aceita o pedaco novo ou uma funcao do rascunho atual (cliques seguidos antes de a tela redesenhar nao se perdem).
  const update = (patch: Patch) => {
    setDraft((current) => (current ? { ...current, ...(typeof patch === 'function' ? patch(current) : patch) } : current));
    setError(null);
  };

  function validate(step: number, d: Draft): string | null {
    switch (step) {
      case 0:
        if (!d.name.trim()) return 'Informe seu nome.';
        if (!EMAIL.test(d.email.trim())) return 'Informe um e-mail válido.';
        if (!d.phone.trim()) return 'Informe seu WhatsApp.';
        if (!d.instagram.trim().replace('@', '')) return 'Informe seu Instagram.';
        return null;
      case 1:
        return Object.keys(d.tasks).length < Math.ceil(catalog.tasks.length / 2)
          ? `Responda pelo menos ${Math.ceil(catalog.tasks.length / 2)} das ${catalog.tasks.length} tarefas.`
          : null;
      case 2:
        if (d.pairs.some((p) => p === null)) return 'Marque uma bolinha em cada par.';
        if (d.groupRoles.length === 0) return 'Escolha uma ou duas opções em "num trabalho em grupo".';
        if (!d.leadDone) return 'Diga se você já liderou um grupo ou um projeto.';
        if (!d.leadInterest) return 'Diga se toparia liderar no ESF.';
        return null;
      case 4:
        if (d.causes.length !== 2) return 'Escolha duas causas.';
        if (!d.hours) return 'Diga quanto tempo por semana você tem.';
        if (!d.mode) return 'Diga se prefere presencial ou a distância.';
        return null;
      case 5:
        if (!d.proudOf.trim()) return 'Conte algo que você fez e de que se orgulha.';
        if (!d.motivation.trim()) return 'Conte por que você quer fazer trabalho voluntário no ESF.';
        if (!d.isAdult) return 'A inscrição é só para quem tem 18 anos ou mais.';
        if (!d.acceptsPrivacy) return 'Para enviar, confirme que leu como o ESF usa seus dados.';
        return null;
      default:
        return null;
    }
  }

  function goTo(step: number) {
    setError(null);
    setDraft((current) => (current ? { ...current, step, reached: Math.max(current.reached, step) } : current));
    topRef.current?.scrollIntoView({ block: 'start' });
  }

  function next() {
    const problem = validate(draft!.step, draft!);
    if (problem) {
      setError(problem);
      return;
    }
    goTo(draft!.step + 1);
  }

  async function submit() {
    const d = draft!;
    for (let step = 0; step < STEPS.length; step++) {
      const problem = validate(step, d);
      if (problem) {
        if (step !== d.step) goTo(step);
        setError(problem);
        return;
      }
    }
    setSending(true);
    setError(null);
    try {
      const created = await publicApi.submitApplication(token, {
        name: d.name.trim(),
        email: d.email.trim(),
        phone: d.phone.trim(),
        instagram: d.instagram.trim(),
        homeDistrict: d.homeDistrict.trim() || null,
        homeCity: d.homeCity.trim() || null,
        availability: d.availability,
        answers: {
          educationLevel: d.educationLevel,
          educationStatus: d.educationLevel ? d.educationStatus : null,
          course: d.course.trim() || null,
          institution: d.institution.trim() || null,
          sources: d.sources,
          tasks: d.tasks,
          pairs: d.pairs.map((p) => p ?? 2),
          groupRoles: d.groupRoles,
          leadDone: d.leadDone,
          leadDetail: d.leadDone && d.leadDone !== 'Ainda não' ? d.leadDetail.trim() || null : null,
          leadInterest: d.leadInterest,
          skills: d.skills,
          credentials: d.credentials,
          skillsExtra: d.skillsExtra.trim() || null,
          causes: d.causes,
          hours: d.hours,
          mode: d.mode,
          proudOf: d.proudOf.trim(),
          motivation: d.motivation.trim()
        },
        isAdult: d.isAdult,
        acceptsPrivacy: d.acceptsPrivacy,
        website: website || null
      });
      localStorage.removeItem(draftKey(token));
      localStorage.setItem(sentKey(token), created.accessToken);
      navigate(`/candidatura/${created.accessToken}?enviada=1`, { replace: true });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Não foi possível enviar agora. Confira a internet e tente de novo.');
      setSending(false);
    }
  }

  const step = draft.step;
  const last = step === STEPS.length - 1;
  const percent = Math.round(((step + 1) / STEPS.length) * 100);

  return (
    <div className="public-page apply">
      <header className="apply-top" ref={topRef}>
        <div className="apply-top__inner">
          <div className="apply-top__brand">
            <BrandMark />
            <span>
              Engenheiros Sem Fronteiras · <strong>{form.organizationName}</strong>
            </span>
          </div>
          {step === 0 ? (
            <div className="apply-intro">
              <div className="apply-intro__text">
                <h1>Vem ser Sem Fronteiras</h1>
                <p className="apply-intro__lead">Inscrições sempre abertas. A gente lê cada uma e te chama para conversar.</p>
                <p className="apply-intro__note">
                  Leva uns 10 minutos. Não tem resposta certa: queremos entender onde você vai gostar de trabalhar com a gente.
                </p>
              </div>
              <ol className="apply-intro__flow">
                <li>
                  <strong>1 · Inscrição</strong>hoje
                </li>
                <li>
                  <strong>2 · Conversa</strong>com a equipe
                </li>
                <li>
                  <strong>3 · Resultado</strong>no seu link
                </li>
              </ol>
            </div>
          ) : null}
        </div>
      </header>

      <main className="apply-main">
        <nav className="apply-steps" aria-label="Passos da inscrição">
          <ol>
            {STEPS.map((item, index) => {
              const done = index < draft.reached || (index < step);
              const current = index === step;
              const reachable = index <= draft.reached && !current;
              return (
                <li key={item.title}>
                  <button
                    type="button"
                    className={`apply-steps__item${current ? ' apply-steps__item--current' : ''}${done && !current ? ' apply-steps__item--done' : ''}`}
                    disabled={!reachable}
                    aria-current={current ? 'step' : undefined}
                    onClick={() => goTo(index)}
                  >
                    <span className="apply-steps__mark" aria-hidden="true">
                      {done && !current ? <IconCheck size={12} /> : index + 1}
                    </span>
                    {item.title}
                  </button>
                </li>
              );
            })}
          </ol>
          <p className="apply-steps__saved">Suas respostas ficam salvas neste aparelho até você enviar.</p>
          {sentLink ? (
            <p className="apply-steps__saved">
              Você já se inscreveu por este aparelho. <Link to={`/candidatura/${sentLink}`}>Ver o acompanhamento</Link>
            </p>
          ) : null}
        </nav>

        <section className="apply-card" aria-labelledby="apply-step-title">
          <div className="apply-progress">
            <div className="apply-progress__text">
              <span>
                Passo {step + 1} de {STEPS.length} · {STEPS[step].title}
              </span>
              <span>~{STEPS[step].minutes} min</span>
            </div>
            <div className="apply-progress__track">
              <div className="apply-progress__fill" style={{ width: `${percent}%` }} />
            </div>
          </div>

          {step === 0 ? (
            <StepYou draft={draft} form={form} update={update} />
          ) : step === 1 ? (
            <StepTasks draft={draft} form={form} update={update} />
          ) : step === 2 ? (
            <StepWay draft={draft} form={form} update={update} />
          ) : step === 3 ? (
            <StepSkills draft={draft} form={form} update={update} />
          ) : step === 4 ? (
            <StepCauses draft={draft} form={form} update={update} />
          ) : (
            <StepWords draft={draft} update={update} />
          )}

          {/* Campo isca: fora da tela e do teclado. */}
          <div className="apply-bait" aria-hidden="true">
            <label>
              Site
              <input tabIndex={-1} autoComplete="off" value={website} onChange={(e) => setWebsite(e.target.value)} />
            </label>
          </div>

          {error ? (
            <div className="apply-error" role="alert" ref={errorRef}>
              <Alert kind="error">{error}</Alert>
            </div>
          ) : null}

          <div className="apply-actions">
            {step > 0 ? (
              <Button icon={<IconChevronLeft size={16} />} onClick={() => goTo(step - 1)}>
                Voltar
              </Button>
            ) : (
              <span className="apply-actions__saved">Salvo neste aparelho</span>
            )}
            {last ? (
              <Button variant="primary" loading={sending} onClick={() => void submit()}>
                Enviar inscrição
              </Button>
            ) : (
              <Button variant="primary" onClick={next}>
                Continuar
              </Button>
            )}
          </div>
        </section>
      </main>
    </div>
  );
}

interface StepProps {
  draft: Draft;
  form: ApplicationForm;
  update: (patch: Patch) => void;
}

function StepYou({ draft, form, update }: StepProps) {
  const catalog = form.catalog;
  return (
    <div className="apply-step">
      <h2 id="apply-step-title" className="sr-only">
        Você
      </h2>
      <div className="apply-fields">
        <Field label="Nome completo" htmlFor="apply-name" required span>
          <TextInput
            id="apply-name"
            autoComplete="name"
            maxLength={160}
            value={draft.name}
            onChange={(e) => update({ name: e.target.value })}
          />
        </Field>
        <Field label="E-mail" htmlFor="apply-email" required hint="Para falarmos com você sobre a inscrição." span>
          <TextInput
            id="apply-email"
            type="email"
            autoComplete="email"
            maxLength={200}
            value={draft.email}
            onChange={(e) => update({ email: e.target.value })}
          />
        </Field>
        <Field label="WhatsApp" htmlFor="apply-phone" required>
          <TextInput
            id="apply-phone"
            type="tel"
            autoComplete="tel"
            maxLength={40}
            placeholder="(51) 99999-0000"
            value={draft.phone}
            onChange={(e) => update({ phone: e.target.value })}
          />
        </Field>
        <Field label="Instagram" htmlFor="apply-instagram" required>
          <TextInput
            id="apply-instagram"
            maxLength={60}
            placeholder="@seuperfil"
            autoCapitalize="none"
            value={draft.instagram}
            onChange={(e) => update({ instagram: e.target.value })}
          />
        </Field>
      </div>

      <Question title="Formação">
        <div className="apply-chips">
          {catalog.educationLevels.map((level) => (
            <Choice
              key={level}
              on={draft.educationLevel === level}
              onClick={() => update({ educationLevel: draft.educationLevel === level ? null : level })}
            >
              {level}
            </Choice>
          ))}
        </div>
        <div className="apply-chips mt-8">
          {catalog.educationStatuses.map((status) => (
            <Choice
              key={status}
              on={draft.educationStatus === status}
              onClick={() => update({ educationStatus: draft.educationStatus === status ? null : status })}
            >
              {status}
            </Choice>
          ))}
        </div>
        <div className="apply-fields mt-16">
          <Field label="Curso ou profissão" htmlFor="apply-course">
            <TextInput
              id="apply-course"
              maxLength={120}
              value={draft.course}
              onChange={(e) => update({ course: e.target.value })}
            />
          </Field>
          <Field label="Onde" htmlFor="apply-institution">
            <TextInput
              id="apply-institution"
              maxLength={120}
              placeholder="Faculdade, escola ou empresa"
              value={draft.institution}
              onChange={(e) => update({ institution: e.target.value })}
            />
          </Field>
        </div>
      </Question>

      <Question title="Como chegou até a gente?" hint="Pode marcar mais de um.">
        <div className="apply-chips">
          {catalog.sources.map((source) => (
            <Choice key={source} on={draft.sources.includes(source)} onClick={() => update({ sources: toggle(draft.sources, source) })}>
              {source}
            </Choice>
          ))}
        </div>
      </Question>

      <p className="apply-note">
        Seus dados ficam só com a equipe de recrutamento do {form.organizationName}. Se você não entrar, apagamos tudo em 12 meses.
      </p>
    </div>
  );
}

const interestLabels: Record<TaskInterest, string> = {
  NaoEPraMim: 'Não é pra mim',
  PossoFazer: 'Posso fazer',
  QueroMuito: 'Quero muito'
};

function StepTasks({ draft, form, update }: StepProps) {
  const tasks = form.catalog.tasks;
  const index = Math.min(draft.taskIndex, tasks.length);
  const finished = index >= tasks.length;
  const card = finished ? null : tasks[index];
  const answered = Object.keys(draft.tasks).length;
  const by = (interest: TaskInterest) => tasks.filter((t) => draft.tasks[t.key] === interest);

  function answer(interest: TaskInterest | null) {
    update((d) => {
      const current = tasks[d.taskIndex];
      if (!current) return {};
      const next = { ...d.tasks };
      if (interest) next[current.key] = interest;
      else delete next[current.key];
      return { tasks: next, taskIndex: d.taskIndex + 1 };
    });
  }

  return (
    <div className="apply-step">
      <div className="apply-step__head">
        <h2 id="apply-step-title">Imagine você no ESF</h2>
        <p>
          Vamos mostrar {tasks.length} tarefas que acontecem de verdade aqui, uma de cada vez. Diga o quanto você gostaria de
          assumir cada uma. Não precisa já saber fazer: dá para aprender com a gente.
        </p>
      </div>

      <div className="apply-tasks">
        <div className="apply-deck">
          {card ? (
            <>
              <div className="apply-deck__stack" aria-live="polite">
                <div className="apply-deck__card">
                  <div className="apply-deck__count">
                    {index + 1} de {tasks.length}
                  </div>
                  <div>
                    <div className="apply-deck__ask">Você gostaria de…</div>
                    <div className="apply-deck__task">{card.label}?</div>
                  </div>
                </div>
              </div>
              <div className="apply-deck__picks">
                {(['NaoEPraMim', 'PossoFazer', 'QueroMuito'] as TaskInterest[]).map((interest) => (
                  <button
                    key={interest}
                    type="button"
                    className={`apply-pick apply-pick--${interest}${draft.tasks[card.key] === interest ? ' apply-pick--on' : ''}`}
                    onClick={() => answer(interest)}
                  >
                    {interestLabels[interest]}
                  </button>
                ))}
              </div>
              <div className="apply-deck__more">
                {index > 0 ? (
                  <button type="button" className="link-button" onClick={() => update({ taskIndex: index - 1 })}>
                    Voltar à anterior
                  </button>
                ) : (
                  <span />
                )}
                <button type="button" className="link-button" onClick={() => answer(null)}>
                  Não sei bem o que é isso, pular
                </button>
              </div>
            </>
          ) : (
            <div className="apply-deck__done">
              <IconCheck size={24} />
              <div>
                <strong>
                  Você respondeu {answered} de {tasks.length} tarefas.
                </strong>
                <p>Pode seguir, ou passar por elas de novo para mudar alguma resposta.</p>
              </div>
              <Button onClick={() => update({ taskIndex: 0 })}>Ver de novo</Button>
            </div>
          )}
        </div>

        <aside className="apply-sofar" aria-label="Respostas até agora">
          <h3>Até agora</h3>
          {(['QueroMuito', 'PossoFazer', 'NaoEPraMim'] as TaskInterest[]).map((interest) => {
            const list = by(interest);
            return (
              <div key={interest} className="apply-sofar__group">
                <div className="apply-sofar__label">
                  {interestLabels[interest]} · {list.length}
                </div>
                <div className="apply-sofar__tags">
                  {list.map((task) => (
                    <button
                      key={task.key}
                      type="button"
                      className={`apply-tag apply-tag--${interest}`}
                      title="Responder de novo"
                      onClick={() => update({ taskIndex: tasks.indexOf(task) })}
                    >
                      {task.short}
                    </button>
                  ))}
                </div>
              </div>
            );
          })}
        </aside>
      </div>
    </div>
  );
}

function StepWay({ draft, form, update }: StepProps) {
  const catalog = form.catalog;
  const full = draft.groupRoles.length >= 2;
  const showDetail = draft.leadDone !== null && draft.leadDone !== 'Ainda não';
  return (
    <div className="apply-step">
      <div className="apply-step__head">
        <h2 id="apply-step-title">Mais pra cá ou mais pra lá?</h2>
        <p>
          Os dois lados são bons e o ESF precisa de ambos. Marque a bolinha mais perto do lado em que você se sente mais à
          vontade. A do meio quer dizer "tanto faz".
        </p>
      </div>

      <div className="apply-pairs">
        {catalog.pairs.map((pair, i) => (
          <fieldset key={pair.key} className="apply-pair">
            <legend className="sr-only">
              {pair.left} ou {pair.right}
            </legend>
            <span className="apply-pair__left">{pair.left}</span>
            <div className="apply-pair__dots">
              {[0, 1, 2, 3, 4].map((value) => {
                const label =
                  value === 2 ? 'Tanto faz' : value < 2 ? `${value === 0 ? 'Bem' : 'Mais'} ${pair.left.toLowerCase()}` : `${value === 4 ? 'Bem' : 'Mais'} ${pair.right.toLowerCase()}`;
                return (
                  <button
                    key={value}
                    type="button"
                    className={`apply-dot${draft.pairs[i] === value ? ' apply-dot--on' : ''}`}
                    aria-pressed={draft.pairs[i] === value}
                    aria-label={label}
                    title={label}
                    onClick={() => update((d) => ({ pairs: d.pairs.map((p, j) => (j === i ? value : p)) }))}
                  >
                    <span />
                  </button>
                );
              })}
            </div>
            <span className="apply-pair__right">{pair.right}</span>
          </fieldset>
        ))}
      </div>

      <Question title="Num trabalho em grupo, você costuma ser quem…" hint="Até duas.">
        <div className="apply-chips">
          {catalog.groupRoles.map((role) => {
            const on = draft.groupRoles.includes(role.key);
            return (
              <Choice
                key={role.key}
                on={on}
                disabled={full && !on}
                onClick={() => {
                  if (!on && full) return;
                  update({ groupRoles: toggle(draft.groupRoles, role.key) });
                }}
              >
                {role.label}
              </Choice>
            );
          })}
        </div>
      </Question>

      <Question title="Você já liderou um grupo ou um projeto?" hint="Vale trabalho da faculdade, empresa júnior, time, igreja, emprego.">
        <div className="apply-chips">
          {catalog.leadDone.map((option) => (
            <Choice key={option} on={draft.leadDone === option} onClick={() => update({ leadDone: option })}>
              {option}
            </Choice>
          ))}
        </div>
        {showDetail ? (
          <div className="apply-fields apply-fields--single mt-16">
            <Field label="Onde, e o que você liderava?" htmlFor="apply-lead">
              <TextInput
                id="apply-lead"
                maxLength={200}
                placeholder="Ex.: diretoria de projetos da empresa júnior, 5 pessoas"
                value={draft.leadDetail}
                onChange={(e) => update({ leadDetail: e.target.value })}
              />
            </Field>
          </div>
        ) : null}
      </Question>

      <Question
        title="E no ESF, você toparia liderar?"
        hint="Um projeto ou uma área. Ninguém começa liderando sozinho: só queremos saber se isso te interessa."
      >
        <div className="apply-chips">
          {catalog.leadInterest.map((option) => (
            <Choice key={option} on={draft.leadInterest === option} onClick={() => update({ leadInterest: option })}>
              {option}
            </Choice>
          ))}
        </div>
      </Question>
    </div>
  );
}

function StepSkills({ draft, form, update }: StepProps) {
  const catalog = form.catalog;
  const levels = catalog.skillLevels;
  return (
    <div className="apply-step">
      <div className="apply-step__head">
        <h2 id="apply-step-title">O que você já sabe fazer?</h2>
        <p>
          Não importa onde aprendeu: curso, trabalho, hobby. Marque só o que já fez de verdade. Toque para mudar: já fiz → faço
          bem → posso ensinar. Toque de novo para tirar.
        </p>
      </div>

      {catalog.skillGroups.map((group) => (
        <section key={group.name} className="apply-skills">
          <h3>{group.name}</h3>
          <div className="apply-chips">
            {group.items.map((skill) => {
              const level = draft.skills[skill.key] ?? 0;
              return (
                <button
                  key={skill.key}
                  type="button"
                  className={`apply-skill apply-skill--l${level}`}
                  aria-label={`${skill.label}: ${level ? levels[level] : 'não marcado'}`}
                  onClick={() => {
                    const next = { ...draft.skills };
                    if (level >= 3) delete next[skill.key];
                    else next[skill.key] = level + 1;
                    update({ skills: next });
                  }}
                >
                  {skill.label}
                  {level ? <i>{levels[level]}</i> : null}
                </button>
              );
            })}
          </div>
        </section>
      ))}

      <section className="apply-box">
        <h2>Você tem algum destes?</h2>
        <p className="apply-question__hint">Alguns trabalhos só podem ser assinados por quem tem registro profissional.</p>
        {catalog.credentials.map((credential) => (
          <label key={credential.key} className="apply-check">
            <input
              type="checkbox"
              checked={draft.credentials.includes(credential.key)}
              onChange={() => update({ credentials: toggle(draft.credentials, credential.key) })}
            />
            {credential.label}
          </label>
        ))}
      </section>

      <div className="apply-fields apply-fields--single mt-24">
        <Field
          label="Mais alguma coisa que você sabe fazer e pode ajudar?"
          htmlFor="apply-extra"
          hint="Idiomas, um programa que você domina, um curso que você fez…"
        >
          <TextInput
            id="apply-extra"
            maxLength={300}
            value={draft.skillsExtra}
            onChange={(e) => update({ skillsExtra: e.target.value })}
          />
        </Field>
      </div>
    </div>
  );
}

function StepCauses({ draft, form, update }: StepProps) {
  const catalog = form.catalog;
  const full = draft.causes.length >= 2;

  function toggleSlot(day: WeekDay, shift: Shift) {
    const has = draft.availability.some((slot) => slot.day === day && slot.shift === shift);
    update({
      availability: has
        ? draft.availability.filter((slot) => !(slot.day === day && slot.shift === shift))
        : [...draft.availability, { day, shift }]
    });
  }

  return (
    <div className="apply-step">
      <div className="apply-step__head">
        <h2 id="apply-step-title">Que causas mais mexem com você?</h2>
        <p>
          No ESF a gente faz projetos de todo tipo. Queremos saber o que te move de verdade, mesmo que não pareça coisa de
          engenharia.
        </p>
      </div>

      <div className="apply-causes__head">
        <strong>Escolha duas</strong>
        <span className={full ? 'apply-causes__count apply-causes__count--full' : 'apply-causes__count'}>
          {draft.causes.length} de 2
        </span>
      </div>
      <div className="apply-causes">
        {catalog.causes.map((cause) => {
          const on = draft.causes.includes(cause.key);
          const order = draft.causes.indexOf(cause.key);
          return (
            <button
              key={cause.key}
              type="button"
              className={`apply-cause${on ? ' apply-cause--on' : ''}${full && !on ? ' apply-cause--dim' : ''}`}
              style={{ '--label': programHex(cause.color) } as CSSProperties}
              aria-pressed={on}
              onClick={() => {
                if (!on && full) return;
                update({ causes: toggle(draft.causes, cause.key) });
              }}
            >
              <span className="apply-cause__icon" aria-hidden="true">
                <svg
                  width="20"
                  height="20"
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  dangerouslySetInnerHTML={{ __html: CAUSE_ICONS[cause.key] ?? '' }}
                />
              </span>
              <span className="apply-cause__text">
                <strong>{cause.name}</strong>
                <span>{cause.description}</span>
              </span>
              {on ? (
                <span className="apply-cause__mark" aria-hidden="true">
                  {order === 0 ? '1º' : '2º'}
                </span>
              ) : null}
            </button>
          );
        })}
      </div>

      <Question title="Quanto tempo por semana?">
        <div className="segmented apply-segmented" role="group" aria-label="Horas por semana">
          {catalog.hours.map((hours) => (
            <button
              key={hours}
              type="button"
              className={`segmented__option${draft.hours === hours ? ' segmented__option--active' : ''}`}
              aria-pressed={draft.hours === hours}
              onClick={() => update({ hours })}
            >
              {hours}
            </button>
          ))}
        </div>
      </Question>

      <Question title="Quando você costuma estar livre?" hint="Toque nos turnos. Ajuda a montar as equipes de visita.">
        <AvailabilityGrid slots={draft.availability} onToggle={toggleSlot} />
      </Question>

      <Question title="Presencial ou a distância?">
        <div className="segmented apply-segmented" role="group" aria-label="Presencial ou a distância">
          {catalog.modes.map((mode) => (
            <button
              key={mode}
              type="button"
              className={`segmented__option${draft.mode === mode ? ' segmented__option--active' : ''}`}
              aria-pressed={draft.mode === mode}
              onClick={() => update({ mode })}
            >
              {mode}
            </button>
          ))}
        </div>
      </Question>

      <div className="apply-fields mt-24">
        <Field label="Bairro" htmlFor="apply-district">
          <TextInput
            id="apply-district"
            maxLength={120}
            value={draft.homeDistrict}
            onChange={(e) => update({ homeDistrict: e.target.value })}
          />
        </Field>
        <Field label="Cidade" htmlFor="apply-city">
          <TextInput
            id="apply-city"
            maxLength={120}
            placeholder={form.city ?? undefined}
            value={draft.homeCity}
            onChange={(e) => update({ homeCity: e.target.value })}
          />
        </Field>
      </div>
    </div>
  );
}

function StepWords({ draft, update }: Omit<StepProps, 'form'>) {
  return (
    <div className="apply-step">
      <div className="apply-step__head">
        <h2 id="apply-step-title">Agora, do seu jeito</h2>
        <p>Escreva como se estivesse contando para alguém do ESF num café. Não precisa ser longo nem formal.</p>
      </div>

      <div className="apply-fields apply-fields--single">
        <Field
          label="Conte algo que você fez e de que se orgulha. Qual foi a sua parte?"
          htmlFor="apply-proud"
          required
          hint={`Na faculdade, no trabalho, num grupo, em casa… vale tudo. ${draft.proudOf.length} de ${PROUD_MAX}`}
        >
          <TextArea
            id="apply-proud"
            rows={5}
            maxLength={PROUD_MAX}
            value={draft.proudOf}
            onChange={(e) => update({ proudOf: e.target.value })}
          />
        </Field>
        <Field
          label="Por que você quer fazer trabalho voluntário, e por que no ESF?"
          htmlFor="apply-why"
          required
          hint={`O que te move: uma experiência, uma causa, algo que você viu e quer mudar. ${draft.motivation.length} de ${MOTIVATION_MAX}`}
        >
          <TextArea
            id="apply-why"
            rows={4}
            maxLength={MOTIVATION_MAX}
            value={draft.motivation}
            onChange={(e) => update({ motivation: e.target.value })}
          />
        </Field>
      </div>

      <div className="apply-consent">
        <label className="apply-check">
          <input type="checkbox" checked={draft.isAdult} onChange={(e) => update({ isAdult: e.target.checked })} />
          Tenho 18 anos ou mais.
        </label>
        <label className="apply-check">
          <input
            type="checkbox"
            checked={draft.acceptsPrivacy}
            onChange={(e) => update({ acceptsPrivacy: e.target.checked })}
          />
          <span>
            Li{' '}
            <a href="/privacidade" target="_blank" rel="noreferrer">
              como o ESF usa meus dados
            </a>
            : só a equipe de recrutamento vê, e tudo é apagado em 12 meses se eu não entrar.
          </span>
        </label>
      </div>
    </div>
  );
}
