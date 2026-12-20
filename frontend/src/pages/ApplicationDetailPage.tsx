import { useCallback, useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { applicationsApi, sectorsApi } from '../api/endpoints';
import { AvailabilityGrid } from '../components/volunteers/Availability';
import { EmailLink, PhoneLink } from '../components/volunteers/ContactLinks';
import { Button } from '../components/ui/Button';
import { Alert, EmptyState, LoadError, Loading } from '../components/ui/Feedback';
import { Field, Select, TextArea, TextInput } from '../components/ui/Field';
import { IconChevronLeft, IconUserCheck } from '../components/ui/Icons';
import { Menu, type MenuItem } from '../components/ui/Menu';
import { Modal } from '../components/ui/Modal';
import { ScrollTabs } from '../components/ui/ScrollTabs';
import { useToast } from '../context/ToastContext';
import type { ApplicationDetail, ApplicationStage, SectorListItem } from '../types/api';
import { applicationAreaLabel, applicationStageClass, applicationStageLabel, isClosedStage } from '../utils/applications';
import { formatDateTime } from '../utils/format';
import { useLatestRequest } from '../utils/useLatestRequest';

type TabKey = 'resumo' | 'respostas' | 'historico';
const TABS: Array<{ key: TabKey; label: string }> = [
  { key: 'resumo', label: 'Resumo' },
  { key: 'respostas', label: 'Respostas' },
  { key: 'historico', label: 'Histórico' }
];

/** Valor para <input type="datetime-local"> no fuso do aparelho. */
function toLocalInput(value: string | null) {
  if (!value) return '';
  const date = new Date(value);
  const pad = (n: number) => `${n}`.padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function Prop({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="app-props__row">
      <dt>{label}</dt>
      <dd>{children}</dd>
    </div>
  );
}

/**
 * Ficha de uma candidatura (/candidaturas/{id}): onde a pessoa encaixa, o jeito, as respostas e o historico, com as
 * acoes da etapa no topo. Aprovar cria o voluntario (ou reativa quem ja tem cadastro com o mesmo e-mail).
 */
export function ApplicationDetailPage() {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const tab: TabKey = TABS.some((t) => t.key === params.get('aba')) ? (params.get('aba') as TabKey) : 'resumo';
  const [app, setApp] = useState<ApplicationDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [stageDialog, setStageDialog] = useState<ApplicationStage | null>(null);
  const [approving, setApproving] = useState(false);

  const startRequest = useLatestRequest();
  const load = useCallback(async () => {
    const isCurrent = startRequest();
    setError(null);
    try {
      const data = await applicationsApi.get(id);
      if (isCurrent()) setApp(data);
    } catch (err) {
      if (isCurrent()) setError(err instanceof ApiError ? err.message : 'Não foi possível carregar a candidatura.');
    }
  }, [id, startRequest]);

  useEffect(() => {
    void load();
  }, [load]);

  if (error) return <LoadError message={error} onRetry={() => void load()} />;
  if (!app) return <Loading label="Carregando candidatura…" />;

  const closed = isClosedStage(app.stage);
  const menuItems: MenuItem[] = [];
  if (!app.anonymized && app.stage !== 'Aprovada') {
    if (app.stage === 'Inscrita') menuItems.push({ label: 'Mover para triagem', onSelect: () => setStageDialog('Triagem') });
    if (closed) menuItems.push({ label: 'Reabrir na triagem', onSelect: () => setStageDialog('Triagem') });
    menuItems.push({ label: 'Registrar observação', onSelect: () => setStageDialog(app.stage) });
    if (!closed) menuItems.push({ label: 'Não aprovar', danger: true, onSelect: () => setStageDialog('NaoAprovada') });
  }

  return (
    <>
      <div className="mb-12">
        <Link to="/candidaturas" className="btn btn--sm btn--ghost">
          <IconChevronLeft size={15} />
          Candidaturas
        </Link>
      </div>

      <div className="page-head">
        <div className="page-head__text">
          <div className="app-title">
            <h1>{app.name}</h1>
            <span className={`badge ${applicationStageClass[app.stage]}`}>{applicationStageLabel(app.stage)}</span>
          </div>
          <p className="page-head__desc">
            {app.code} · inscrição em {formatDateTime(app.createdAt)}
          </p>
        </div>
        <div className="page-head__actions">
          {app.stage === 'Aprovada' && app.volunteerId ? (
            <Button variant="primary" icon={<IconUserCheck size={15} />} onClick={() => navigate(`/voluntarios/${app.volunteerId}`)}>
              Ver cadastro
            </Button>
          ) : !closed && !app.anonymized ? (
            <>
              <Button onClick={() => setStageDialog('Entrevista')}>
                {app.stage === 'Entrevista' ? 'Remarcar conversa' : 'Marcar entrevista'}
              </Button>
              <Button variant="primary" icon={<IconUserCheck size={15} />} onClick={() => setApproving(true)}>
                Aprovar e criar cadastro
              </Button>
            </>
          ) : null}
          {menuItems.length > 0 ? <Menu label={`Mais ações da candidatura de ${app.name}`} items={menuItems} /> : null}
        </div>
      </div>

      {app.anonymized ? (
        <div className="mb-16">
          <Alert kind="info">
            Os dados pessoais desta candidatura foram apagados depois de 12 meses, como diz a política de privacidade. Ficam só
            as respostas de múltipla escolha, sem identificar a pessoa.
          </Alert>
        </div>
      ) : null}

      <ScrollTabs activeKey={tab}>
        {TABS.map((item) => (
          <button
            key={item.key}
            type="button"
            className={`tab${tab === item.key ? ' tab--active' : ''}`}
            onClick={() => setParams(item.key === 'resumo' ? {} : { aba: item.key }, { replace: true })}
          >
            {item.label}
            {item.key === 'historico' ? <span className="tab__count num">{app.events.length}</span> : null}
          </button>
        ))}
      </ScrollTabs>

      {tab === 'historico' ? (
        <HistoryTab app={app} />
      ) : (
        <div className="app-layout">
          <div className="detail-col">{tab === 'resumo' ? <SummaryTab app={app} /> : <AnswersTab app={app} />}</div>
          <PropsColumn app={app} />
        </div>
      )}

      {stageDialog ? (
        <StageDialog
          app={app}
          stage={stageDialog}
          onClose={() => setStageDialog(null)}
          onSaved={(updated) => {
            setApp(updated);
            setStageDialog(null);
          }}
        />
      ) : null}

      {approving ? (
        <ApproveDialog
          app={app}
          onClose={() => setApproving(false)}
          onApproved={() => {
            setApproving(false);
            void load();
          }}
        />
      ) : null}
    </>
  );
}

const commitmentBadge: Record<string, string> = { Sim: 'badge--done', Depende: 'badge--pause', Não: 'badge--cancel' };

/** Compromissos com a resposta da pessoa (o "Depende" e o "Nao" sao o que vale conversar). */
function CommitmentList({ items }: { items: ApplicationDetail['commitments'] }) {
  return (
    <ul className="commitment-list">
      {items.map((item) => (
        <li key={item.label} className="commitment-list__item">
          <span>{item.label}</span>
          <span className={`badge ${commitmentBadge[item.answer] ?? ''}`}>{item.answer}</span>
        </li>
      ))}
    </ul>
  );
}

function SummaryTab({ app }: { app: ApplicationDetail }) {
  const sorted = [...app.fit].sort((a, b) => b.percent - a.percent);
  const top = sorted[0]?.area;
  return (
    <>
      <section className="panel">
        <div className="panel__head">
          <h2>Onde encaixa</h2>
          <span className="panel__hint">Só a equipe vê. Orienta a conversa; quem decide é a equipe.</span>
        </div>
        <div className="fit-list">
          {sorted.map((fit) => (
            <div key={fit.area} className="fit-row">
              <div className="fit-row__name">{fit.name}</div>
              <div className="fit-row__bar" aria-hidden="true">
                <div className={`fit-row__fill${fit.area === top ? ' fit-row__fill--top' : ''}`} style={{ width: `${fit.percent}%` }} />
              </div>
              <div className="fit-row__value num">{fit.percent}%</div>
              <div className="fit-row__detail">
                <div className="fit-row__roles">
                  <span className="text-muted">Funções:</span> {fit.roles}
                </div>
                {fit.evidence.length > 0 ? (
                  <div className="fit-row__why">
                    {fit.evidence.map((item) => (
                      <span key={item} className="fit-chip">
                        {item}
                      </span>
                    ))}
                  </div>
                ) : null}
              </div>
            </div>
          ))}
        </div>
        <p className="fit-note">
          Como a nota é feita: frentes escolhidas (a primeira +4, a segunda +3), habilidades (já fiz +0,5, faço bem +1,
          posso ensinar +1,5) e papel no grupo (+1). Cada área vai de 0 a 100% do máximo possível nela.
        </p>
      </section>

      {app.commitments.length ? (
        <section className="panel">
          <div className="panel__head">
            <h2>Compromisso</h2>
          </div>
          <div className="panel__body">
            <CommitmentList items={app.commitments} />
          </div>
        </section>
      ) : null}

      <section className="panel">
        <div className="panel__head">
          <h2>Jeito</h2>
        </div>
        <div className="panel__body">
          <div className="way-pairs">
            {app.pairs.map((pair) => (
              <div key={pair.left} className="way-pair">
                <span className="way-pair__left">{pair.left}</span>
                <span className="way-pair__track" aria-label={`${pair.value} de 4, de "${pair.left}" a "${pair.right}"`}>
                  <span className="way-pair__dot" style={{ left: `${pair.value * 25}%` }} />
                </span>
                <span className="way-pair__right">{pair.right}</span>
              </div>
            ))}
          </div>
          <dl className="way-facts">
            <div>
              <dt>No grupo</dt>
              <dd>{app.groupRoles.join('; ') || '—'}</dd>
            </div>
            <div>
              <dt>Já liderou</dt>
              <dd>
                {app.leadDone ?? '—'}
                {app.leadDetail ? ` (${app.leadDetail})` : ''}
              </dd>
            </div>
            {app.leadInterest ? (
              <div>
                <dt>Liderar no ESF</dt>
                <dd>{app.leadInterest}</dd>
              </div>
            ) : null}
          </dl>
        </div>
      </section>

      <section className="panel">
        <div className="panel__head">
          <h2>Em suas palavras</h2>
        </div>
        <div className="panel__body words">
          <h3>Algo de que se orgulha</h3>
          <p>{app.proudOf ?? '—'}</p>
          <h3>Por que quer ser voluntário, e por que no ESF</h3>
          <p>{app.motivation ?? '—'}</p>
          <h3>Já fez trabalho voluntário</h3>
          <p>
            {app.volunteeredBefore === null ? '—' : app.volunteeredBefore ? 'Sim' : 'Não'}
            {app.volunteerExperience ? `: ${app.volunteerExperience}` : ''}
          </p>
          {app.interests ? (
            <>
              <h3>Fora do trabalho e dos estudos</h3>
              <p>{app.interests}</p>
            </>
          ) : null}
        </div>
      </section>
    </>
  );
}

function AnswersTab({ app }: { app: ApplicationDetail }) {
  const groups = [...new Set(app.skills.map((s) => s.group))];
  return (
    <>
      <section className="panel">
        <div className="panel__head">
          <h2>Onde quer contribuir</h2>
        </div>
        <div className="panel__body answers">
          <div className="answers__group">
            <h3>Na ordem de preferência</h3>
            <div className="answers__tags">
              {app.ways.length ? (
                app.ways.map((way, index) => (
                  <span key={way} className={`apply-tag apply-tag--static apply-tag--${index === 0 ? 'love' : 'ok'}`}>
                    {index + 1}º {way}
                  </span>
                ))
              ) : (
                <span className="text-muted">—</span>
              )}
            </div>
          </div>
          {app.commitments.length ? (
            <div className="answers__group">
              <h3>Compromisso</h3>
              <CommitmentList items={app.commitments} />
            </div>
          ) : null}
        </div>
      </section>

      <section className="panel">
        <div className="panel__head">
          <h2>O que já sabe fazer</h2>
        </div>
        <div className="panel__body answers">
          {groups.length === 0 ? <p className="text-muted">Não marcou nenhuma habilidade.</p> : null}
          {groups.map((group) => (
            <div key={group} className="answers__group">
              <h3>{group}</h3>
              <ul className="answers__skills">
                {app.skills
                  .filter((s) => s.group === group)
                  .map((skill) => (
                    <li key={skill.label}>
                      {skill.label} <span className="text-muted">· {skill.level}</span>
                    </li>
                  ))}
              </ul>
            </div>
          ))}
          {app.credentials.length > 0 ? (
            <div className="answers__group">
              <h3>Registros e habilitações</h3>
              <p>{app.credentials.join(', ')}</p>
            </div>
          ) : null}
          {app.skillsExtra ? (
            <div className="answers__group">
              <h3>Mais alguma coisa</h3>
              <p>{app.skillsExtra}</p>
            </div>
          ) : null}
        </div>
      </section>
    </>
  );
}

function PropsColumn({ app }: { app: ApplicationDetail }) {
  const top = [...app.fit].sort((a, b) => b.percent - a.percent)[0];
  const education = [app.education, [app.course, app.institution].filter(Boolean).join(' · ')].filter(Boolean).join(' — ');
  return (
    <aside className="detail-col app-side">
      <section className="panel">
        <dl className="app-props">
          <Prop label="Etapa">{applicationStageLabel(app.stage)}</Prop>
          {app.stage === 'Entrevista' && app.interviewAt ? (
            <Prop label="Conversa">
              {formatDateTime(app.interviewAt)}
              {app.interviewPlace ? <div className="text-muted">{app.interviewPlace}</div> : null}
            </Prop>
          ) : null}
          {app.volunteerName ? (
            <Prop label="Cadastro">
              <Link to={`/voluntarios/${app.volunteerId}`}>{app.volunteerName}</Link>
            </Prop>
          ) : null}
          {top ? <Prop label="Área mais forte">{applicationAreaLabel(top.area)}</Prop> : null}
          <Prop label="Causas">{app.causes.join(', ') || '—'}</Prop>
          <Prop label="Chegou por">{app.sources.join(', ') || '—'}</Prop>
          <Prop label="Formação">{education || '—'}</Prop>
          <Prop label="Tempo">{app.hours ? `${app.hours} por semana` : '—'}</Prop>
          {app.mode ? <Prop label="Modo">{app.mode}</Prop> : null}
          {app.homeDistrict || app.homeCity ? <Prop label="Mora em">{[app.homeDistrict, app.homeCity].filter(Boolean).join(', ')}</Prop> : null}
          {app.credentials.length > 0 ? <Prop label="Habilitações">{app.credentials.join(', ')}</Prop> : null}
        </dl>
      </section>

      <section className="panel">
        <div className="panel__head">
          <h2>Turnos livres</h2>
        </div>
        <div className="panel__body">
          {app.availability.length ? (
            <AvailabilityGrid slots={app.availability} />
          ) : (
            <p className="text-muted">Não marcou turnos.</p>
          )}
        </div>
      </section>

      {!app.anonymized ? (
        <section className="panel">
          <div className="panel__head">
            <h2>Contato</h2>
          </div>
          <div className="panel__body app-contact">
            <EmailLink email={app.email} />
            <PhoneLink phone={app.phone} />
            {app.instagram ? (
              <a href={`https://instagram.com/${app.instagram.replace(/^@/, '')}`} target="_blank" rel="noreferrer">
                {app.instagram} no Instagram
              </a>
            ) : null}
          </div>
        </section>
      ) : null}
    </aside>
  );
}

function HistoryTab({ app }: { app: ApplicationDetail }) {
  if (app.events.length === 0) return <EmptyState title="Sem histórico" description="As mudanças de etapa aparecem aqui." />;
  return (
    <section className="panel app-history">
      <ol>
        {app.events.map((event, index) => (
          <li key={`${event.at}-${index}`} className="app-history__item">
            <span className={`badge ${applicationStageClass[event.stage]}`}>{applicationStageLabel(event.stage)}</span>
            <div className="app-history__text">
              <div className="app-history__meta">
                {formatDateTime(event.at)} · {event.byName ?? (event.stage === 'Inscrita' || event.stage === 'Desistiu' ? 'pela própria pessoa' : 'equipe')}
              </div>
              {event.note ? <p>{event.note}</p> : null}
            </div>
          </li>
        ))}
      </ol>
    </section>
  );
}

const dialogTitles: Partial<Record<ApplicationStage, string>> = {
  Triagem: 'Mover para triagem',
  Entrevista: 'Marcar entrevista',
  NaoAprovada: 'Não aprovar'
};

function StageDialog({
  app,
  stage,
  onClose,
  onSaved
}: {
  app: ApplicationDetail;
  stage: ApplicationStage;
  onClose: () => void;
  onSaved: (app: ApplicationDetail) => void;
}) {
  const { notify } = useToast();
  const sameStage = stage === app.stage && stage !== 'Entrevista';
  const [interviewAt, setInterviewAt] = useState(toLocalInput(app.interviewAt));
  const [interviewPlace, setInterviewPlace] = useState(app.interviewPlace ?? '');
  const [message, setMessage] = useState(app.messageToCandidate ?? '');
  const [note, setNote] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const title = sameStage ? 'Registrar observação' : (dialogTitles[stage] ?? `Mover para ${applicationStageLabel(stage)}`);

  async function save(event: FormEvent) {
    event.preventDefault();
    if (stage === 'Entrevista' && !interviewAt) {
      setError('Informe o dia e a hora da conversa.');
      return;
    }
    if (sameStage && !note.trim()) {
      setError('Escreva a observação.');
      return;
    }
    setSaving(true);
    try {
      const updated = await applicationsApi.changeStage(app.id, {
        stage,
        note: note.trim() || null,
        interviewAt: stage === 'Entrevista' && interviewAt ? new Date(interviewAt).toISOString() : null,
        interviewPlace: stage === 'Entrevista' ? interviewPlace.trim() || null : null,
        messageToCandidate: message.trim() || null
      });
      notify(sameStage ? 'Observação registrada' : stage === 'Entrevista' ? 'Entrevista marcada' : `Candidatura em ${applicationStageLabel(stage)}`);
      onSaved(updated);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Não foi possível salvar agora.');
      setSaving(false);
    }
  }

  return (
    <Modal
      title={title}
      subtitle={app.name}
      onClose={onClose}
      guardChanges
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant={stage === 'NaoAprovada' ? 'danger' : 'primary'} type="submit" form="stage-form" loading={saving}>
            {title}
          </Button>
        </>
      }
    >
      <form id="stage-form" className="form-grid" onSubmit={(e) => void save(e)}>
        {stage === 'Entrevista' ? (
          <>
            <Field label="Dia e hora" htmlFor="stage-at" required>
              <TextInput id="stage-at" type="datetime-local" autoFocus value={interviewAt} onChange={(e) => setInterviewAt(e.target.value)} />
            </Field>
            <Field label="Onde" htmlFor="stage-place">
              <TextInput
                id="stage-place"
                maxLength={200}
                placeholder="On-line, ou o endereço do núcleo"
                value={interviewPlace}
                onChange={(e) => setInterviewPlace(e.target.value)}
              />
            </Field>
          </>
        ) : null}
        {!sameStage ? (
          <Field
            label="Recado para a pessoa"
            htmlFor="stage-message"
            hint="Aparece no link de acompanhamento dela. Deixe vazio para não mostrar recado."
            span
          >
            <TextArea id="stage-message" rows={3} maxLength={1000} value={message} onChange={(e) => setMessage(e.target.value)} />
          </Field>
        ) : null}
        <Field label="Observação da equipe" htmlFor="stage-note" required={sameStage} hint="Só a equipe vê, no histórico." span>
          <TextArea id="stage-note" rows={3} maxLength={1000} autoFocus={sameStage} value={note} onChange={(e) => setNote(e.target.value)} />
        </Field>
        {error ? (
          <div className="span-2">
            <Alert kind="error">{error}</Alert>
          </div>
        ) : null}
      </form>
    </Modal>
  );
}

function ApproveDialog({ app, onClose, onApproved }: { app: ApplicationDetail; onClose: () => void; onApproved: () => void }) {
  const { notify } = useToast();
  const navigate = useNavigate();
  const [sectors, setSectors] = useState<SectorListItem[]>([]);
  const [sectorId, setSectorId] = useState('');
  const [note, setNote] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    sectorsApi
      .list()
      .then(setSectors)
      .catch(() => setSectors([]));
  }, []);

  async function save(event: FormEvent) {
    event.preventDefault();
    setSaving(true);
    try {
      const result = await applicationsApi.approve(app.id, { sectorId: sectorId || null, note: note.trim() || null });
      notify(result.existingVolunteer ? `Cadastro de ${app.name} reativado` : `Cadastro de ${app.name} criado`, {
        label: 'Abrir cadastro',
        onClick: () => navigate(`/voluntarios/${result.volunteerId}`)
      });
      onApproved();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Não foi possível aprovar agora.');
      setSaving(false);
    }
  }

  return (
    <Modal
      title="Aprovar e criar cadastro"
      subtitle={app.name}
      onClose={onClose}
      guardChanges
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" type="submit" form="approve-form" loading={saving}>
            Aprovar e criar cadastro
          </Button>
        </>
      }
    >
      <form id="approve-form" className="form-grid form-grid--single" onSubmit={(e) => void save(e)}>
        <p className="text-muted">
          O cadastro de voluntário é criado com nome, contato, bairro, turnos livres e habilidades da inscrição. Se já existir
          um voluntário com o mesmo e-mail (alguém que volta), ele é reativado em vez de duplicar. O acesso à plataforma se dá
          depois, na ficha do voluntário.
        </p>
        <Field label="Setor" htmlFor="approve-sector">
          <Select id="approve-sector" value={sectorId} onChange={(e) => setSectorId(e.target.value)}>
            <option value="">Sem setor por enquanto</option>
            {sectors.map((sector) => (
              <option key={sector.id} value={sector.id}>
                {sector.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Observação da equipe" htmlFor="approve-note" hint="Só a equipe vê, no histórico.">
          <TextArea id="approve-note" rows={3} maxLength={1000} value={note} onChange={(e) => setNote(e.target.value)} />
        </Field>
        {error ? <Alert kind="error">{error}</Alert> : null}
      </form>
    </Modal>
  );
}
