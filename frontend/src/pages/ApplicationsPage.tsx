import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { applicationsApi } from '../api/endpoints';
import { Button } from '../components/ui/Button';
import { EmptyState, LoadError, Loading } from '../components/ui/Feedback';
import { TextInput } from '../components/ui/Field';
import { IconLink, IconSearch } from '../components/ui/Icons';
import { Menu } from '../components/ui/Menu';
import { ScrollTabs } from '../components/ui/ScrollTabs';
import { useToast } from '../context/ToastContext';
import type { ApplicationFormSettings, ApplicationListItem, ApplicationStage } from '../types/api';
import {
  APPLICATION_AREAS,
  OPEN_STAGES,
  applicationAreaLabel,
  applicationStageClass,
  applicationStageLabel,
  fitOf
} from '../utils/applications';
import { formatDate } from '../utils/format';
import { useLatestRequest } from '../utils/useLatestRequest';

/** Abas da lista: "em andamento" junta as tres etapas em que a equipe ainda precisa agir. */
const TABS: Array<{ key: string; label: string; stages: ApplicationStage[] }> = [
  { key: 'andamento', label: 'Em andamento', stages: OPEN_STAGES },
  { key: 'novas', label: 'Novas', stages: ['Inscrita'] },
  { key: 'triagem', label: 'Triagem', stages: ['Triagem'] },
  { key: 'entrevista', label: 'Entrevista', stages: ['Entrevista'] },
  { key: 'aprovadas', label: 'Aprovadas', stages: ['Aprovada'] },
  { key: 'encerradas', label: 'Encerradas', stages: ['NaoAprovada', 'Desistiu'] }
];

export function applicationFormLink(token: string) {
  return `${window.location.origin}/inscricao/${token}`;
}

/** "ha 3 dias" a partir da data de inscricao (no dia de Brasilia basta a conta em dias). */
function daysAgo(value: string) {
  const days = Math.floor((Date.now() - new Date(value).getTime()) / 86400000);
  if (days <= 0) return 'hoje';
  if (days === 1) return 'ontem';
  return `há ${days} dias`;
}

/** Quatro barrinhas, uma por area, com a mais forte escrita ao lado. */
function FitMini({ item }: { item: ApplicationListItem }) {
  const description = APPLICATION_AREAS.map((area) => `${applicationAreaLabel(area)} ${fitOf(item, area)}%`).join(', ');
  return (
    <span className="fit-mini" title={description} aria-label={`Encaixe: ${description}`}>
      <span className="fit-mini__bars" aria-hidden="true">
        {APPLICATION_AREAS.map((area) => (
          <span
            key={area}
            className={`fit-mini__bar${area === item.topArea ? ' fit-mini__bar--top' : ''}`}
            style={{ height: `${Math.max(8, fitOf(item, area))}%` }}
          />
        ))}
      </span>
      <span>
        {applicationAreaLabel(item.topArea)} <span className="text-muted num">{fitOf(item, item.topArea)}%</span>
      </span>
    </span>
  );
}

/** Cartao do link de inscricao do nucleo: copiar, pausar ou retomar e trocar o codigo. */
function FormLinkPanel({ settings, onChange }: { settings: ApplicationFormSettings; onChange: (s: ApplicationFormSettings) => void }) {
  const { notify, notifyError } = useToast();
  const [busy, setBusy] = useState(false);
  const link = settings.token ? applicationFormLink(settings.token) : null;

  async function run(action: () => Promise<ApplicationFormSettings>, done: string) {
    setBusy(true);
    try {
      onChange(await action());
      notify(done);
    } catch (err) {
      notifyError(err instanceof ApiError ? err.message : 'Não foi possível mudar o link agora.');
    } finally {
      setBusy(false);
    }
  }

  async function copy() {
    if (!link) return;
    try {
      await navigator.clipboard.writeText(link);
      notify('Link copiado');
    } catch {
      notifyError('Não foi possível copiar. Selecione o link e copie.');
    }
  }

  return (
    <section className="panel form-link">
      <span className={`form-link__state${settings.open ? ' form-link__state--open' : ''}`}>
        <span className="badge__dot" aria-hidden="true" />
        {settings.open ? 'Inscrições abertas' : 'Inscrições pausadas'}
      </span>
      {settings.open && link ? (
        <>
          <TextInput className="form-link__url" readOnly value={link} aria-label="Link de inscrição" onFocus={(e) => e.target.select()} />
          <Button icon={<IconLink size={15} />} onClick={() => void copy()}>
            Copiar link
          </Button>
          <Button variant="ghost" loading={busy} onClick={() => void run(() => applicationsApi.setFormOpen(false), 'Inscrições pausadas')}>
            Pausar
          </Button>
          <Menu
            label="Mais ações do link"
            items={[
              {
                label: 'Trocar o link (o atual para de funcionar)',
                onSelect: () => void run(() => applicationsApi.newFormLink(), 'Link trocado')
              }
            ]}
          />
        </>
      ) : (
        <>
          <span className="form-link__hint">
            {settings.token
              ? 'O link está desligado: quem abrir vê que as inscrições estão pausadas.'
              : 'Ligue para ter um link de inscrição que fica sempre aberto. Divulgue onde quiser.'}
          </span>
          <Button variant="primary" loading={busy} onClick={() => void run(() => applicationsApi.setFormOpen(true), 'Inscrições abertas')}>
            {settings.token ? 'Retomar inscrições' : 'Abrir inscrições'}
          </Button>
        </>
      )}
    </section>
  );
}

/**
 * Candidaturas de voluntarios do nucleo (/candidaturas): o link de inscricao e a lista por etapa, com a area em que
 * cada pessoa mais encaixa. So administrador ou quem tem a permissao de recrutamento.
 */
export function ApplicationsPage() {
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const tabKey = TABS.some((t) => t.key === params.get('etapa')) ? params.get('etapa')! : 'andamento';
  const tab = TABS.find((t) => t.key === tabKey)!;
  const debounced = params.get('busca') ?? '';
  const [search, setSearch] = useState(debounced);
  const [items, setItems] = useState<ApplicationListItem[]>([]);
  const [settings, setSettings] = useState<ApplicationFormSettings | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const updateParams = useCallback(
    (changes: Record<string, string | null>) => {
      setParams(
        (current) => {
          const next = new URLSearchParams(current);
          Object.entries(changes).forEach(([key, value]) => (value ? next.set(key, value) : next.delete(key)));
          return next;
        },
        { replace: true }
      );
    },
    [setParams]
  );

  useEffect(() => {
    const timer = window.setTimeout(() => updateParams({ busca: search.trim() || null }), 300);
    return () => window.clearTimeout(timer);
  }, [search, updateParams]);

  const startRequest = useLatestRequest();
  const load = useCallback(async () => {
    const isCurrent = startRequest();
    setLoading(true);
    setError(null);
    try {
      const [list, form] = await Promise.all([applicationsApi.list(null, debounced || undefined), applicationsApi.formSettings()]);
      if (!isCurrent()) return;
      setItems(list);
      setSettings(form);
    } catch (err) {
      if (isCurrent()) setError(err instanceof ApiError ? err.message : 'Não foi possível carregar as candidaturas.');
    } finally {
      if (isCurrent()) setLoading(false);
    }
  }, [startRequest, debounced]);

  useEffect(() => {
    void load();
  }, [load]);

  const counts = useMemo(
    () => Object.fromEntries(TABS.map((t) => [t.key, items.filter((item) => t.stages.includes(item.stage)).length])),
    [items]
  );
  const shown = items.filter((item) => tab.stages.includes(item.stage));

  return (
    <>
      <div className="page-head">
        <div className="page-head__text">
          <h1>Candidaturas</h1>
          {settings && settings.newCount > 0 ? (
            <p className="page-head__desc">
              {settings.newCount === 1 ? '1 inscrição nova esperando leitura' : `${settings.newCount} inscrições novas esperando leitura`}
            </p>
          ) : null}
        </div>
      </div>

      {settings ? <FormLinkPanel settings={settings} onChange={setSettings} /> : null}

      <ScrollTabs activeKey={tabKey}>
        {TABS.map((item) => (
          <button
            key={item.key}
            type="button"
            className={`tab${item.key === tabKey ? ' tab--active' : ''}`}
            onClick={() => updateParams({ etapa: item.key === 'andamento' ? null : item.key })}
          >
            {item.label}
            {!loading ? <span className="tab__count num">{counts[item.key]}</span> : null}
          </button>
        ))}
      </ScrollTabs>

      <div className="toolbar">
        <span className="search">
          <IconSearch className="search__icon" />
          <TextInput
            placeholder="Buscar por nome, e-mail ou código"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            aria-label="Buscar candidaturas"
          />
        </span>
      </div>

      {error ? (
        <LoadError message={error} onRetry={() => void load()} />
      ) : (
        <section className="panel">
          {loading ? (
            <Loading label="Carregando candidaturas…" />
          ) : items.length === 0 && !debounced ? (
            <EmptyState
              title="Nenhuma candidatura ainda"
              description="Quando alguém se inscrever pelo link do núcleo, a candidatura aparece aqui com a área em que a pessoa mais encaixa."
            />
          ) : shown.length === 0 ? (
            <EmptyState
              title={debounced ? 'Nenhuma candidatura com essa busca' : `Nada em "${tab.label}"`}
              description={debounced ? 'Confira o nome ou o código, ou veja as outras abas.' : 'As candidaturas desta etapa aparecem aqui.'}
              action={debounced ? <Button onClick={() => setSearch('')}>Limpar busca</Button> : undefined}
            />
          ) : (
            <div className="table-wrap">
              <table className="table table--cards applications-table">
                <thead>
                  <tr>
                    <th>Nome</th>
                    <th>Etapa</th>
                    <th>Encaixe</th>
                    <th>Causas</th>
                    <th>Tempo</th>
                    <th>Inscrição</th>
                  </tr>
                </thead>
                <tbody>
                  {shown.map((item) => (
                    <tr key={item.id} className="applications-table__row" onClick={() => navigate(`/candidaturas/${item.id}`)}>
                      <td className="cell--main">
                        <a
                          href={`/candidaturas/${item.id}`}
                          className="applications-table__name"
                          onClick={(event) => {
                            event.preventDefault();
                            navigate(`/candidaturas/${item.id}`);
                          }}
                        >
                          {item.name}
                        </a>
                        <div className="table__secondary">
                          {[item.course, item.institution].filter(Boolean).join(' · ') || item.code}
                        </div>
                      </td>
                      <td data-label="Etapa">
                        <span className={`badge ${applicationStageClass[item.stage]}`}>{applicationStageLabel(item.stage)}</span>
                      </td>
                      <td data-label="Encaixe">{item.anonymized ? '—' : <FitMini item={item} />}</td>
                      <td data-label="Causas" className="cell--grow">
                        {item.causes.join(', ') || '—'}
                      </td>
                      <td data-label="Tempo">{item.hours ?? '—'}</td>
                      <td data-label="Inscrição" title={formatDate(item.createdAt)}>
                        {daysAgo(item.createdAt)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}
    </>
  );
}
