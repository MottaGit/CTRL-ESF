import { useEffect, useState, type FormEvent } from 'react';
import { useParams, useSearchParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { publicApi } from '../api/endpoints';
import { BrandMark } from '../components/ui/BrandMark';
import { Button } from '../components/ui/Button';
import { Alert, ConfirmDialog } from '../components/ui/Feedback';
import { Field, TextInput } from '../components/ui/Field';
import { IconCheck } from '../components/ui/Icons';
import { Modal } from '../components/ui/Modal';
import { useToast } from '../context/ToastContext';
import type { ApplicationStage, ApplicationStatus } from '../types/api';
import { formatDateTime } from '../utils/format';

/** "12 de março" no dia de Brasilia. */
function dayLabel(value: string) {
  return new Date(value).toLocaleDateString('pt-BR', { day: 'numeric', month: 'long', timeZone: 'America/Sao_Paulo' });
}

const STEP_NAMES = ['Inscrição', 'Triagem', 'Entrevista', 'Resultado'];
const STEP_HINTS = [
  'Recebida',
  'Em até 2 semanas depois da inscrição',
  'Conversa de 30 minutos, on-line ou no núcleo',
  'Em até 1 semana depois da conversa'
];

/** Em que passo da linha do tempo cada etapa esta (as encerradas ficam no ultimo). */
const stepOf: Record<ApplicationStage, number> = {
  Inscrita: 1,
  Triagem: 1,
  Entrevista: 2,
  Aprovada: 3,
  NaoAprovada: 3,
  Desistiu: 3
};

interface Moment {
  kicker: string;
  title: string;
  text: string;
  tone: 'neutral' | 'good' | 'done';
}

function momentOf(status: ApplicationStatus): Moment {
  switch (status.stage) {
    case 'Entrevista':
      return status.interviewAt
        ? {
            kicker: 'Sua vez',
            title: `Conversa marcada para ${formatDateTime(status.interviewAt)}`,
            text: `${status.interviewPlace ? `${status.interviewPlace}. ` : ''}São 30 minutos com pessoas da equipe, para nos conhecermos. Sem prova técnica.`,
            tone: 'good'
          }
        : {
            kicker: 'Sua vez',
            title: 'Vamos conversar',
            text: 'A equipe vai te chamar pelo WhatsApp para marcar uma conversa de 30 minutos. Sem prova técnica.',
            tone: 'good'
          };
    case 'Aprovada':
      return {
        kicker: 'Boas-vindas',
        title: 'Sua candidatura foi aprovada',
        text: 'Agora você faz parte do ESF. A equipe vai te chamar para a integração dos novos voluntários e te passar o acesso à plataforma.',
        tone: 'done'
      };
    case 'NaoAprovada':
      return {
        kicker: 'Resultado',
        title: 'Desta vez não deu',
        text: 'Obrigado pelo tempo e pelo cuidado nas respostas. Se quiser, você pode se inscrever de novo pelo mesmo link daqui a 6 meses.',
        tone: 'neutral'
      };
    case 'Desistiu':
      return {
        kicker: 'Encerrada',
        title: 'Você desistiu da candidatura',
        text: 'Se mudar de ideia, é só se inscrever de novo pelo link do núcleo.',
        tone: 'neutral'
      };
    default:
      return {
        kicker: 'Agora',
        title: 'Estamos lendo as inscrições',
        text: 'Em até 2 semanas a equipe te chama para uma conversa. Acompanhe por este link.',
        tone: 'neutral'
      };
  }
}

/**
 * Acompanhamento publico da candidatura (/candidatura/{segredo}), sem login: o link que a pessoa recebe ao se
 * inscrever. Mostra a etapa, o que foi enviado e deixa trocar o contato ou desistir.
 */
export function ApplicationStatusPage() {
  const { token = '' } = useParams();
  const [searchParams] = useSearchParams();
  const justSent = searchParams.get('enviada') === '1';
  const { notify, notifyError } = useToast();
  const [status, setStatus] = useState<ApplicationStatus | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [editingContact, setEditingContact] = useState(false);
  const [confirmingWithdraw, setConfirmingWithdraw] = useState(false);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let active = true;
    publicApi
      .applicationStatus(token)
      .then((data) => active && setStatus(data))
      .catch((err) => {
        if (!active) return;
        setError(
          err instanceof ApiError && err.status !== 404
            ? err.message
            : 'Este link de acompanhamento não existe mais. Confira o endereço que você recebeu ao se inscrever.'
        );
      });
    return () => {
      active = false;
    };
  }, [token]);

  useEffect(() => {
    const previousTitle = document.title;
    if (status) document.title = `Sua candidatura · ${status.organizationName}`;
    const robots = document.createElement('meta');
    robots.name = 'robots';
    robots.content = 'noindex';
    document.head.appendChild(robots);
    return () => {
      document.title = previousTitle;
      robots.remove();
    };
  }, [status]);

  if (error) {
    return (
      <div className="public-page">
        <main className="public-page__main">
          <div className="public-empty">
            <h1>Página indisponível</h1>
            <p>{error}</p>
          </div>
        </main>
      </div>
    );
  }

  if (!status) {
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

  const link = `${window.location.origin}/candidatura/${token}`;
  const at = stepOf[status.stage];
  const ended = at === 3;
  const moment = momentOf(status);
  const stepDate = (index: number) => {
    const wanted: ApplicationStage[] =
      index === 0 ? ['Inscrita'] : index === 1 ? ['Triagem'] : index === 2 ? ['Entrevista'] : ['Aprovada', 'NaoAprovada', 'Desistiu'];
    const found = status.steps.filter((s) => wanted.includes(s.stage)).pop();
    return found ? `Em ${dayLabel(found.at)}` : null;
  };
  const resultName =
    status.stage === 'Aprovada' ? 'Aprovada' : status.stage === 'NaoAprovada' ? 'Encerrada' : status.stage === 'Desistiu' ? 'Desistência' : 'Resultado';

  async function copyLink() {
    try {
      await navigator.clipboard.writeText(link);
      notify('Link copiado');
    } catch {
      notifyError('Não foi possível copiar. Copie o endereço da barra do navegador.');
    }
  }

  async function withdraw() {
    setBusy(true);
    try {
      setStatus(await publicApi.withdrawApplication(token));
      notify('Candidatura encerrada');
      setConfirmingWithdraw(false);
    } catch (err) {
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível desistir agora. Tente de novo.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="public-page apply">
      <header className="apply-top">
        <div className="apply-top__inner">
          <div className="apply-top__brand">
            <BrandMark />
            <span>
              Engenheiros Sem Fronteiras · <strong>{status.organizationName}</strong>
            </span>
          </div>
          <div className="status-hero">
            <div>
              <h1>Olá, {status.firstName}</h1>
              <p className="apply-intro__lead">Sua candidatura ao {status.organizationName}</p>
            </div>
            <div className="status-code">
              <span>
                Código <strong>{status.code}</strong>
              </span>
              <button type="button" className="status-code__copy" onClick={() => void copyLink()}>
                Copiar link
              </button>
            </div>
          </div>
        </div>
      </header>

      <main className="status-main">
        {justSent ? (
          <div className="status-sent">
            <Alert kind="info">
              <strong>Inscrição enviada.</strong> Guarde este link: é por ele que você acompanha a candidatura. Ele não chega
              por e-mail.
            </Alert>
          </div>
        ) : null}

        <div className="status-layout">
          <div className="status-col">
            <section className={`status-moment status-moment--${moment.tone}`}>
              <div className="status-moment__kicker">{moment.kicker}</div>
              <h2>{moment.title}</h2>
              <p>{moment.text}</p>
              {status.message ? (
                <div className="status-moment__message">
                  <div className="status-moment__kicker">Recado da equipe</div>
                  <p>{status.message}</p>
                </div>
              ) : null}
            </section>

            <section className="status-steps" aria-labelledby="status-steps-title">
              <h2 id="status-steps-title">Etapas</h2>
              <ol>
                {STEP_NAMES.map((name, index) => {
                  const done = index < at || (ended && index === at);
                  const now = index === at && !ended;
                  const stopped = ended && index === 3 && status.stage !== 'Aprovada';
                  const skipped = ended && index === 2 && !status.steps.some((s) => s.stage === 'Entrevista');
                  const when = (done || stopped) && !skipped ? stepDate(index) ?? 'Concluída' : skipped ? 'Não houve' : STEP_HINTS[index];
                  return (
                    <li
                      key={name}
                      className={`status-step${done && !stopped && !skipped ? ' status-step--done' : ''}${now ? ' status-step--now' : ''}${stopped ? ' status-step--stop' : ''}`}
                      aria-current={now ? 'step' : undefined}
                    >
                      <span className="status-step__mark" aria-hidden="true">
                        {done && !stopped && !skipped ? <IconCheck size={14} /> : <span />}
                      </span>
                      <div>
                        <div className="status-step__name">{index === 3 ? resultName : name}</div>
                        <div className="status-step__when">{index === 0 ? stepDate(0) ?? STEP_HINTS[0] : when}</div>
                      </div>
                    </li>
                  );
                })}
              </ol>
            </section>
          </div>

          <aside className="status-col status-col--side">
            <section className="panel status-sent-summary">
              <div className="status-summary__head">
                <h2>O que você enviou</h2>
                <span>{formatDateTime(status.createdAt)}</span>
              </div>
              <dl className="status-summary">
                <div>
                  <dt>Quer muito fazer</dt>
                  <dd>{status.lovedTasks.length ? status.lovedTasks.join(', ') : '—'}</dd>
                </div>
                <div>
                  <dt>Causas</dt>
                  <dd>{status.causes.join(', ') || '—'}</dd>
                </div>
                <div>
                  <dt>Tempo</dt>
                  <dd>{status.hours ? `${status.hours} por semana` : '—'}</dd>
                </div>
                <div>
                  <dt>Contato</dt>
                  <dd>
                    {status.email}
                    {status.phone ? <br /> : null}
                    {status.phone}
                    {status.instagram ? <br /> : null}
                    {status.instagram}
                  </dd>
                </div>
              </dl>
            </section>

            {!ended ? (
              <div className="status-actions">
                <Button block onClick={() => setEditingContact(true)}>
                  Atualizar e-mail ou WhatsApp
                </Button>
                <Button block variant="ghost" onClick={() => setConfirmingWithdraw(true)}>
                  Desistir da candidatura
                </Button>
              </div>
            ) : null}

            <p className="status-privacy">
              Quem tem este link vê esta página: não compartilhe. Seus dados são apagados em 12 meses se você não entrar no ESF.
            </p>
          </aside>
        </div>
      </main>

      {editingContact ? (
        <ContactDialog
          status={status}
          token={token}
          onClose={() => setEditingContact(false)}
          onSaved={(updated) => {
            setStatus(updated);
            setEditingContact(false);
            notify('Contato atualizado');
          }}
        />
      ) : null}

      {confirmingWithdraw ? (
        <ConfirmDialog
          title="Desistir da candidatura"
          message="A sua candidatura ao ESF é encerrada e a equipe deixa de te chamar. Para voltar, será preciso se inscrever de novo."
          confirmLabel="Desistir"
          destructive
          busy={busy}
          onConfirm={() => void withdraw()}
          onCancel={() => setConfirmingWithdraw(false)}
        />
      ) : null}
    </div>
  );
}

function ContactDialog({
  status,
  token,
  onClose,
  onSaved
}: {
  status: ApplicationStatus;
  token: string;
  onClose: () => void;
  onSaved: (status: ApplicationStatus) => void;
}) {
  const [email, setEmail] = useState(status.email);
  const [phone, setPhone] = useState(status.phone ?? '');
  const [instagram, setInstagram] = useState(status.instagram ?? '');
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  async function save(event: FormEvent) {
    event.preventDefault();
    if (!email.trim() || !phone.trim() || !instagram.trim()) {
      setError('Preencha o e-mail, o WhatsApp e o Instagram.');
      return;
    }
    setSaving(true);
    try {
      onSaved(await publicApi.updateApplicationContact(token, { email: email.trim(), phone: phone.trim(), instagram: instagram.trim() }));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Não foi possível salvar agora. Tente de novo.');
      setSaving(false);
    }
  }

  return (
    <Modal
      title="Atualizar contato"
      onClose={onClose}
      guardChanges
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" type="submit" form="contact-form" loading={saving}>
            Salvar contato
          </Button>
        </>
      }
    >
      <form id="contact-form" className="form-grid form-grid--single" onSubmit={(e) => void save(e)}>
        <Field label="E-mail" htmlFor="contact-email" required>
          <TextInput id="contact-email" type="email" autoFocus value={email} onChange={(e) => setEmail(e.target.value)} />
        </Field>
        <Field label="WhatsApp" htmlFor="contact-phone" required>
          <TextInput id="contact-phone" type="tel" value={phone} onChange={(e) => setPhone(e.target.value)} />
        </Field>
        <Field label="Instagram" htmlFor="contact-instagram" required>
          <TextInput id="contact-instagram" value={instagram} onChange={(e) => setInstagram(e.target.value)} />
        </Field>
        {error ? <Alert kind="error">{error}</Alert> : null}
      </form>
    </Modal>
  );
}
