import { useEffect, useMemo, useRef, useState, type CSSProperties, type ReactNode } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { publicApi } from '../api/endpoints';
import { AvailabilityGrid } from '../components/volunteers/Availability';
import { BrandMark } from '../components/ui/BrandMark';
import { Button } from '../components/ui/Button';
import { Alert } from '../components/ui/Feedback';
import { Field, Select, TextArea, TextInput } from '../components/ui/Field';
import { IconCheck, IconChevronLeft } from '../components/ui/Icons';
import type { ApplicationCatalog, ApplicationForm, AvailabilitySlot, Shift, WeekDay } from '../types/api';
import { CAUSE_ICONS } from '../utils/applications';
import { programHex } from '../utils/programs';

/** Passos do formulario, na ordem; o tempo e so uma ideia para quem preenche. */
const STEPS = [
  { title: 'Você', minutes: 1 },
  { title: 'Onde contribuir', minutes: 2 },
  { title: 'Seu jeito', minutes: 2 },
  { title: 'O que você já sabe', minutes: 2 },
  { title: 'Causas e interesses', minutes: 2 },
  { title: 'Em suas palavras', minutes: 3 }
];

const PROUD_MAX = 600;
const MOTIVATION_MAX = 400;
const EXPERIENCE_MAX = 400;
const INTERESTS_MAX = 300;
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
  /** Frentes escolhidas, na ordem de preferencia. */
  ways: string[];
  /** Resposta de cada compromisso (Sim, Depende, Nao). */
  commitments: Record<string, string>;
  hours: string | null;
  pairs: Array<number | null>;
  groupRoles: string[];
  leadDone: string | null;
  leadDetail: string;
  skills: Record<string, number>;
  causes: string[];
  volunteeredBefore: boolean | null;
  volunteerExperience: string;
  interests: string;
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
    ways: [],
    commitments: {},
    hours: null,
    pairs: Array.from({ length: pairs }, () => null),
    groupRoles: [],
    leadDone: null,
    leadDetail: '',
    skills: {},
    causes: [],
    volunteeredBefore: null,
    volunteerExperience: '',
    interests: '',
    proudOf: '',
    motivation: '',
    isAdult: false,
    acceptsPrivacy: false
  };
}

const draftKey = (token: string) => `esf.inscricao.${token}`;
/** Link de acompanhamento de quem ja enviou por este aparelho (para nao se inscrever duas vezes sem querer). */
const sentKey = (token: string) => `esf.inscricao.enviada.${token}`;

/**
 * Rascunho salvo no aparelho, limpo do que saiu do formulario: um rascunho feito antes de uma pergunta mudar nao
 * pode mandar uma opcao que o servidor ja nao aceita.
 */
function loadDraft(token: string, catalog: ApplicationCatalog): Draft {
  const empty = emptyDraft(catalog.pairs.length);
  try {
    const raw = localStorage.getItem(draftKey(token));
    if (!raw) return empty;
    const saved = { ...empty, ...(JSON.parse(raw) as Partial<Draft>) };
    const has = (list: { key: string }[], key: string) => list.some((item) => item.key === key);
    const skillKeys = catalog.skillGroups.flatMap((group) => group.items);
    return {
      ...saved,
      pairs: saved.pairs.length === catalog.pairs.length ? saved.pairs : empty.pairs,
      educationLevel: saved.educationLevel && catalog.educationLevels.includes(saved.educationLevel) ? saved.educationLevel : null,
      ways: saved.ways.filter((key) => has(catalog.ways, key)).slice(0, catalog.maxWays),
      commitments: Object.fromEntries(Object.entries(saved.commitments).filter(([key]) => has(catalog.commitments, key))),
      hours: saved.hours && catalog.hours.includes(saved.hours) ? saved.hours : null,
      groupRoles: saved.groupRoles.filter((key) => has(catalog.groupRoles, key)).slice(0, catalog.groupRoleCount),
      leadDone: saved.leadDone && catalog.leadDone.includes(saved.leadDone) ? saved.leadDone : null,
      skills: Object.fromEntries(Object.entries(saved.skills).filter(([key]) => has(skillKeys, key))),
      causes: saved.causes.filter((key) => has(catalog.causes, key)).slice(0, 2)
    };
  } catch {
    // Rascunho estragado: comeca de novo.
    return empty;
  }
}

const toggle = (list: string[], value: string) => (list.includes(value) ? list.filter((v) => v !== value) : [...list, value]);

/** Botao de escolha (chip): um ou varios marcados, com aria-pressed. */
function Choice({ on, onClick, children }: { on: boolean; onClick: () => void; children: ReactNode }) {
  return (
    <button type="button" className={`apply-chip${on ? ' apply-chip--on' : ''}`} aria-pressed={on} onClick={onClick}>
      {children}
    </button>
  );
}

/** Uma escolha entre poucas opcoes curtas, lado a lado (Sim / Depende / Nao, horas por semana). */
function Segmented({
  options,
  value,
  onChange,
  labelledBy,
  fill
}: {
  options: string[];
  value: string | null;
  onChange: (value: string) => void;
  labelledBy: string;
  /** Ocupa a largura toda, com as opcoes do mesmo tamanho. */
  fill?: boolean;
}) {
  return (
    <div
      className={`segmented apply-segmented${fill ? ' apply-segmented--fill' : ''}`}
      style={fill ? ({ '--n': options.length } as CSSProperties) : undefined}
      role="group"
      aria-labelledby={labelledBy}
    >
      {options.map((option) => (
        <button
          key={option}
          type="button"
          className={`segmented__option${value === option ? ' segmented__option--active' : ''}`}
          aria-pressed={value === option}
          onClick={() => onChange(option)}
        >
          {option}
        </button>
      ))}
    </div>
  );
}

function Question({ title, hint, id, children }: { title: string; hint?: string; id?: string; children: ReactNode }) {
  return (
    <section className="apply-question">
      <h2 id={id}>{title}</h2>
      {hint ? <p className="apply-question__hint">{hint}</p> : null}
      {children}
    </section>
  );
}

/** Contador de "escolha ate N" acima de uma grade de cartoes. */
function PickCount({ label, count, max }: { label: string; count: number; max: number }) {
  return (
    <div className="apply-causes__head">
      <strong>{label}</strong>
      <span className={count >= max ? 'apply-causes__count apply-causes__count--full' : 'apply-causes__count'}>
        {count} de {max}
      </span>
    </div>
  );
}

/** Medidor de tres tracos do nivel de uma habilidade (ja fiz, faco bem, posso ensinar). */
function Meter({ level }: { level: number }) {
  return (
    <span className="apply-meter" aria-hidden="true">
      {[1, 2, 3].map((step) => (
        <i key={step} className={level >= step ? 'apply-meter__on' : undefined} />
      ))}
    </span>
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
        setDraft(loadDraft(token, data.catalog));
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
  const hasLed = (d: Draft) => d.leadDone !== null && d.leadDone !== catalog.leadDone[0];

  function validate(step: number, d: Draft): string | null {
    switch (step) {
      case 0:
        if (!d.name.trim()) return 'Informe seu nome.';
        if (!EMAIL.test(d.email.trim())) return 'Informe um e-mail válido.';
        if (!d.phone.trim()) return 'Informe seu WhatsApp.';
        if (!d.instagram.trim().replace('@', '')) return 'Informe seu Instagram.';
        return null;
      case 1:
        if (d.ways.length === 0) return 'Escolha pelo menos uma frente.';
        if (!d.hours) return 'Diga quanto tempo por semana você tem.';
        if (catalog.commitments.some((c) => !d.commitments[c.key])) return 'Diga se consegue assumir o compromisso de 6 meses.';
        return null;
      case 2:
        if (d.pairs.some((p) => p === null)) return 'Marque uma bolinha em cada par.';
        if (d.groupRoles.length !== catalog.groupRoleCount) return 'Escolha duas opções em "num grupo, você costuma ser quem…".';
        return null;
      case 3:
        if (!d.leadDone) return 'Diga se você já liderou um grupo, equipe ou projeto.';
        return null;
      case 4:
        if (d.causes.length !== 2) return 'Escolha duas causas.';
        if (d.volunteeredBefore === null) return 'Diga se você já fez trabalho voluntário.';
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
          ways: d.ways,
          commitments: d.commitments,
          hours: d.hours,
          pairs: d.pairs.map((p) => p ?? 2),
          groupRoles: d.groupRoles,
          leadDone: d.leadDone,
          leadDetail: hasLed(d) ? d.leadDetail.trim() || null : null,
          skills: d.skills,
          causes: d.causes,
          volunteeredBefore: d.volunteeredBefore,
          volunteerExperience: d.volunteeredBefore ? d.volunteerExperience.trim() || null : null,
          interests: d.interests.trim() || null,
          // Perguntas que sairam do formulario (o servidor ignora).
          leadInterest: null,
          credentials: [],
          skillsExtra: null,
          mode: null,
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
              const done = index < draft.reached || index < step;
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
            <StepContribute draft={draft} form={form} update={update} />
          ) : step === 2 ? (
            <StepWay draft={draft} form={form} update={update} />
          ) : step === 3 ? (
            <StepSkills draft={draft} form={form} update={update} showLeadDetail={hasLed(draft)} />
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
        <div className="apply-fields">
          <Field label="Escolaridade" htmlFor="apply-level">
            <Select
              id="apply-level"
              value={draft.educationLevel ?? ''}
              onChange={(e) => update({ educationLevel: e.target.value || null })}
            >
              <option value="">Escolha</option>
              {catalog.educationLevels.map((level) => (
                <option key={level} value={level}>
                  {level}
                </option>
              ))}
            </Select>
          </Field>
          <div className="field">
            <span className="field__label" id="apply-status">
              Situação
            </span>
            <Segmented
              options={catalog.educationStatuses}
              value={draft.educationStatus}
              onChange={(educationStatus) => update({ educationStatus })}
              labelledBy="apply-status"
              fill
            />
          </div>
          <Field label="Curso ou profissão" htmlFor="apply-course">
            <TextInput
              id="apply-course"
              maxLength={120}
              value={draft.course}
              onChange={(e) => update({ course: e.target.value })}
            />
          </Field>
          <Field label="Instituição" htmlFor="apply-institution">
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

      <Question title="Onde você mora?">
        <div className="apply-fields">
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
      </Question>

      <p className="apply-note">
        Seus dados ficam só com a equipe de recrutamento do {form.organizationName}. Se você não entrar, eles são apagados em 12 meses.
      </p>
    </div>
  );
}

function StepContribute({ draft, form, update }: StepProps) {
  const catalog = form.catalog;
  const max = catalog.maxWays;
  const full = draft.ways.length >= max;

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
        <h2 id="apply-step-title">Onde você gostaria de contribuir no ESF?</h2>
        <p>
          Escolha as {max} frentes que mais despertam seu interesse, começando pela principal. Não precisa ter experiência
          nelas.
        </p>
      </div>

      <PickCount label={`Escolha até ${max}`} count={draft.ways.length} max={max} />
      <div className="apply-causes apply-ways">
        {catalog.ways.map((way) => {
          const order = draft.ways.indexOf(way.key);
          const on = order >= 0;
          return (
            <button
              key={way.key}
              type="button"
              className={`apply-cause apply-way${on ? ' apply-cause--on' : ''}${full && !on ? ' apply-cause--dim' : ''}`}
              aria-pressed={on}
              onClick={() => {
                if (!on && full) return;
                update((d) => ({ ways: toggle(d.ways, way.key) }));
              }}
            >
              <span className="apply-cause__text">
                <strong>{way.name}</strong>
                <span>{way.description}</span>
              </span>
              {on ? (
                <span className="apply-cause__mark" aria-hidden="true">
                  {order + 1}º
                </span>
              ) : null}
            </button>
          );
        })}
      </div>

      <section className="apply-part">
        <h2>Disponibilidade e compromisso</h2>
        <p className="apply-question__hint">Queremos entender como você consegue participar da rotina da organização.</p>

        <h3 className="apply-sub" id="apply-hours">
          Quanto tempo por semana?
        </h3>
        <Segmented
          options={catalog.hours}
          value={draft.hours}
          onChange={(hours) => update({ hours })}
          labelledBy="apply-hours"
          fill
        />

        <h3 className="apply-sub">Quando você costuma estar livre?</h3>
        <p className="apply-question__hint">Toque nos turnos. Ajuda a marcar reuniões e visitas.</p>
        <AvailabilityGrid slots={draft.availability} onToggle={toggleSlot} />

        {catalog.commitments.map((item) => (
          <div key={item.key}>
            <h3 className="apply-sub" id={`commitment-${item.key}`}>
              {item.label}
            </h3>
            <Segmented
              options={catalog.commitmentAnswers}
              value={draft.commitments[item.key] ?? null}
              onChange={(answer) => update((d) => ({ commitments: { ...d.commitments, [item.key]: answer } }))}
              labelledBy={`commitment-${item.key}`}
              fill
            />
          </div>
        ))}
      </section>
    </div>
  );
}

function StepWay({ draft, form, update }: StepProps) {
  const catalog = form.catalog;
  const max = catalog.groupRoleCount;
  const full = draft.groupRoles.length >= max;
  return (
    <div className="apply-step">
      <div className="apply-step__head">
        <h2 id="apply-step-title">Como você prefere trabalhar?</h2>
        <p>Não existem respostas certas ou erradas. Queremos entender como você prefere trabalhar e contribuir em equipe.</p>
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

      <Question title="Num grupo, você costuma ser quem…">
        <PickCount label="Escolha duas" count={draft.groupRoles.length} max={max} />
        <div className="apply-roles">
          {catalog.groupRoles.map((role) => {
            const on = draft.groupRoles.includes(role.key);
            return (
              <button
                key={role.key}
                type="button"
                className={`apply-role${on ? ' apply-role--on' : ''}${full && !on ? ' apply-role--dim' : ''}`}
                aria-pressed={on}
                onClick={() => {
                  if (!on && full) return;
                  update((d) => ({ groupRoles: toggle(d.groupRoles, role.key) }));
                }}
              >
                {role.label}
                {on ? <IconCheck size={16} /> : null}
              </button>
            );
          })}
        </div>
      </Question>
    </div>
  );
}

function StepSkills({ draft, form, update, showLeadDetail }: StepProps & { showLeadDetail: boolean }) {
  const catalog = form.catalog;
  const levels = catalog.skillLevels;
  const levelName = (level: number) => (level ? levels[level][0].toUpperCase() + levels[level].slice(1) : 'Ainda não');
  return (
    <div className="apply-step">
      <div className="apply-step__head">
        <h2 id="apply-step-title">O que você já sabe fazer?</h2>
        <p>
          Selecione as habilidades que você já colocou em prática, seja no trabalho, nos estudos ou em projetos pessoais.
          Toque em cada cartão para avançar seu nível de experiência.
        </p>
        <ul className="apply-levels" aria-label="Níveis">
          {[1, 2, 3].map((level) => (
            <li key={level}>
              <Meter level={level} />
              {levelName(level)}
            </li>
          ))}
        </ul>
      </div>

      {catalog.skillGroups.map((group) => (
        <section key={group.name} className="apply-skills">
          <h3>{group.name}</h3>
          <div className="apply-skill-list">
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
                    // Cada toque sobe um nivel; depois de "posso ensinar", volta a vazio.
                    if (level >= 3) delete next[skill.key];
                    else next[skill.key] = level + 1;
                    update({ skills: next });
                  }}
                >
                  <span className="apply-skill__name">{skill.label}</span>
                  <span className="apply-skill__level">
                    <Meter level={level} />
                    <span>{levelName(level)}</span>
                  </span>
                </button>
              );
            })}
          </div>
        </section>
      ))}

      <Question
        title="Você já liderou um grupo, equipe ou projeto?"
        hint="Vale experiências acadêmicas, empresa júnior, voluntariado, trabalho ou iniciativas pessoais."
      >
        <div className="apply-options" role="radiogroup" aria-label="Experiência de liderança">
          {catalog.leadDone.map((option) => {
            const on = draft.leadDone === option;
            return (
              <button
                key={option}
                type="button"
                role="radio"
                aria-checked={on}
                className={`apply-option${on ? ' apply-option--on' : ''}`}
                onClick={() => update({ leadDone: option })}
              >
                <span className="apply-option__radio" aria-hidden="true" />
                {option}
              </button>
            );
          })}
        </div>
        {showLeadDetail ? (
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
    </div>
  );
}

function StepCauses({ draft, form, update }: StepProps) {
  const catalog = form.catalog;
  const full = draft.causes.length >= 2;
  const volunteered = draft.volunteeredBefore === null ? null : draft.volunteeredBefore ? 'Sim' : 'Não';

  return (
    <div className="apply-step">
      <div className="apply-step__head">
        <h2 id="apply-step-title">Que causas mais mexem com você?</h2>
        <p>
          No ESF a gente faz projetos de todo tipo. Escolha duas, a primeira é a principal, mesmo que não pareça coisa de
          engenharia.
        </p>
      </div>

      <PickCount label="Escolha duas" count={draft.causes.length} max={2} />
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

      <Question title="Já fez trabalho voluntário?" id="apply-volunteered">
        <div className="apply-yesno">
          <Segmented
            options={['Sim', 'Não']}
            value={volunteered}
            onChange={(answer) => update({ volunteeredBefore: answer === 'Sim' })}
            labelledBy="apply-volunteered"
            fill
          />
        </div>
        {draft.volunteeredBefore ? (
          <div className="apply-fields apply-fields--single mt-16">
            <Field
              label="Conte um pouco: onde, o que você fazia e por quanto tempo"
              htmlFor="apply-experience"
              hint={`${draft.volunteerExperience.length} de ${EXPERIENCE_MAX}`}
            >
              <TextArea
                id="apply-experience"
                rows={3}
                maxLength={EXPERIENCE_MAX}
                value={draft.volunteerExperience}
                onChange={(e) => update({ volunteerExperience: e.target.value })}
              />
            </Field>
          </div>
        ) : null}
      </Question>

      <Question
        title="O que você gosta de fazer fora do trabalho ou dos estudos?"
        hint="Pode ser um hobby, esporte, atividade artística, idioma ou qualquer outro interesse."
        id="apply-interests-title"
      >
        <div className="apply-fields apply-fields--single">
          <TextArea
            id="apply-interests"
            aria-labelledby="apply-interests-title"
            rows={3}
            maxLength={INTERESTS_MAX}
            value={draft.interests}
            onChange={(e) => update({ interests: e.target.value })}
          />
        </div>
      </Question>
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
            : só a equipe de recrutamento vê, e meus dados pessoais são apagados em 12 meses se eu não entrar.
          </span>
        </label>
      </div>
    </div>
  );
}
