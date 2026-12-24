import { useState } from 'react';
import { ApiError } from '../../api/client';
import { accessApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { useToast } from '../../context/ToastContext';
import type { AccessLink, UserRole, Volunteer } from '../../types/api';
import { accessLinkStatus, formatDate, roleDescription, roleLabel, whatsAppHref } from '../../utils/format';
import { Button } from '../ui/Button';
import { Field, Select, TextInput } from '../ui/Field';
import { Alert, ConfirmDialog, EmptyState } from '../ui/Feedback';
import { IconCheck, IconSearch, IconWhatsApp } from '../ui/Icons';
import { Modal } from '../ui/Modal';
import { accessLinkUrl, accessMessage } from './AccessLinkModals';

/** O perfil de administrador se da um a um, em "Novo acesso". */
const ROLES: UserRole[] = ['Usuario', 'Coordenador'];

/** O maximo por pedido, o mesmo da API (GrantManyAccessRequest). */
const MAX_PER_REQUEST = 200;

interface GrantManyAccessModalProps {
  volunteers: Volunteer[];
  onClose: () => void;
  /** Acessos criados: quem abriu recarrega a lista. */
  onGranted: () => void;
}

/**
 * Acesso para varios voluntarios de uma vez (a chegada do nucleo na plataforma): escolhe as pessoas e sai um link para
 * cada uma. Quem ja tem o acesso criado e ainda nao entrou aparece junto, para receber um link novo.
 */
export function GrantManyAccessModal({ volunteers, onClose, onGranted }: GrantManyAccessModalProps) {
  const { isAdmin } = useAuth();
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [search, setSearch] = useState('');
  const [role, setRole] = useState<UserRole>('Usuario');
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [result, setResult] = useState<{ sent: GrantedPerson[]; failed: FailedPerson[] } | null>(null);

  // Quem faz parte do nucleo hoje e ainda nao entrou na plataforma.
  const waiting = volunteers.filter(
    (item) =>
      !item.anonymized &&
      (item.status === 'Ativo' || item.status === 'Afastado') &&
      (!item.access || (item.access.isActive && item.access.pending && (isAdmin || item.access.role !== 'Administrador')))
  );
  const eligible = waiting.filter((item) => item.email);
  const withoutEmail = waiting.filter((item) => !item.email);

  const term = search.trim().toLowerCase();
  const visible = eligible.filter((item) => !term || `${item.name} ${item.email}`.toLowerCase().includes(term));
  const allVisible = visible.length > 0 && visible.every((item) => selected.has(item.id));

  function toggle(ids: string[], on: boolean) {
    setError(null);
    setSelected((current) => {
      const next = new Set(current);
      ids.forEach((id) => (on ? next.add(id) : next.delete(id)));
      return next;
    });
  }

  async function grant() {
    if (selected.size === 0) {
      setError('Escolha ao menos uma pessoa.');
      return;
    }
    if (selected.size > MAX_PER_REQUEST) {
      setError(`Escolha até ${MAX_PER_REQUEST} pessoas por vez.`);
      return;
    }
    setSaving(true);
    setError(null);
    try {
      const people = new Map(eligible.map((item) => [item.id, item]));
      const items = await accessApi.grantMany([...selected], role);
      const sent: GrantedPerson[] = [];
      const failed: FailedPerson[] = [];
      for (const item of items) {
        const volunteer = people.get(item.volunteerId);
        if (!volunteer) continue;
        if (item.link) sent.push({ volunteer, link: item.link });
        else failed.push({ name: volunteer.name, reason: item.error ?? 'Não foi possível gerar o link.' });
      }
      setResult({ sent, failed });
      onGranted();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Não foi possível gerar os links.');
    } finally {
      setSaving(false);
    }
  }

  if (result) return <SendLinksModal sent={result.sent} failed={result.failed} onClose={onClose} />;

  return (
    <Modal
      guardChanges
      title="Dar acesso em lote"
      subtitle="Um link de primeiro acesso para cada pessoa."
      onClose={onClose}
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" loading={saving} onClick={() => void grant()}>
            {selected.size === 0 ? 'Gerar links' : selected.size === 1 ? 'Gerar 1 link' : `Gerar ${selected.size} links`}
          </Button>
        </>
      }
    >
      <div className="form-grid form-grid--single">
        {error ? <Alert kind="error">{error}</Alert> : null}

        {eligible.length === 0 ? (
          <EmptyState
            title="Ninguém esperando acesso"
            description={
              withoutEmail.length > 0
                ? 'Todos os voluntários com e-mail no cadastro já entraram na plataforma.'
                : 'Todos os voluntários do núcleo já entraram na plataforma.'
            }
          />
        ) : (
          <>
            <Field label="Perfil de acesso" htmlFor="grant-many-role" required hint={roleDescription[role]}>
              <Select id="grant-many-role" value={role} onChange={(event) => setRole(event.target.value as UserRole)}>
                {ROLES.map((value) => (
                  <option key={value} value={value}>
                    {roleLabel(value)}
                  </option>
                ))}
              </Select>
            </Field>

            <div className="access-batch">
              <span className="search">
                <IconSearch className="search__icon" />
                <TextInput
                  placeholder="Buscar por nome ou e-mail"
                  aria-label="Buscar voluntários"
                  value={search}
                  onChange={(event) => setSearch(event.target.value)}
                />
              </span>

              {visible.length === 0 ? (
                <p className="field__hint">Nenhum voluntário com essa busca.</p>
              ) : (
                <>
                  <label className="checkbox access-batch__all">
                    <input
                      type="checkbox"
                      checked={allVisible}
                      onChange={(event) =>
                        toggle(
                          visible.map((item) => item.id),
                          event.target.checked
                        )
                      }
                    />
                    Todos ({visible.length})
                  </label>
                  <ul className="access-batch__list">
                    {visible.map((item) => (
                      <li key={item.id}>
                        <label className="checkbox access-batch__person">
                          <input
                            type="checkbox"
                            checked={selected.has(item.id)}
                            onChange={(event) => toggle([item.id], event.target.checked)}
                          />
                          <span className="access-batch__name">
                            {item.name}
                            <span className="table__secondary">
                              {item.email}
                              {item.access
                                ? ` · ${roleLabel(item.access.role)}, ainda não entrou: ${accessLinkStatus(item.access.linkExpiresAt)}`
                                : ''}
                            </span>
                          </span>
                        </label>
                      </li>
                    ))}
                  </ul>
                </>
              )}
            </div>
          </>
        )}

        {withoutEmail.length > 0 ? (
          <p className="field__hint">
            Sem e-mail no cadastro, que é o login: {withoutEmail.map((item) => item.name).join(', ')}.
          </p>
        ) : null}
      </div>
    </Modal>
  );
}

interface GrantedPerson {
  volunteer: Volunteer;
  link: AccessLink;
}

interface FailedPerson {
  name: string;
  reason: string;
}

/** Os links gerados, um por linha, para mandar a cada pessoa. So aparecem aqui: fechar antes de mandar pede confirmacao. */
function SendLinksModal({ sent, failed, onClose }: { sent: GrantedPerson[]; failed: FailedPerson[]; onClose: () => void }) {
  const { notify, notifyError } = useToast();
  const [done, setDone] = useState<Set<string>>(new Set());
  const [leaving, setLeaving] = useState(false);
  const missing = sent.length - done.size;

  function markDone(ids: string[]) {
    setDone((current) => new Set([...current, ...ids]));
  }

  async function copy(text: string, ids: string[], message: string) {
    try {
      await navigator.clipboard.writeText(text);
      markDone(ids);
      notify(message);
    } catch {
      notifyError('Não foi possível copiar neste navegador.');
    }
  }

  const everyLink = sent.map((item) => `${item.volunteer.name}: ${accessLinkUrl(item.link)}`).join('\n');

  return (
    <>
      <Modal
        title={sent.length === 1 ? '1 link gerado' : `${sent.length} links gerados`}
        subtitle={sent.length > 0 ? `Mandados ou copiados: ${done.size} de ${sent.length}` : undefined}
        onClose={() => (missing > 0 ? setLeaving(true) : onClose())}
        footer={
          <>
            {sent.length > 1 ? (
              <Button
                onClick={() =>
                  void copy(
                    everyLink,
                    sent.map((item) => item.volunteer.id),
                    'Lista copiada'
                  )
                }
              >
                Copiar a lista
              </Button>
            ) : null}
            <Button variant="primary" onClick={() => (missing > 0 ? setLeaving(true) : onClose())}>
              Fechar
            </Button>
          </>
        }
      >
        <div className="stack stack--tight">
          {sent.length > 0 ? (
            <Alert kind="info">
              Cada link é de uma pessoa só: mande em conversa particular, nunca no grupo. Vale até{' '}
              {formatDate(sent[0].link.expiresAt)}, uma vez, e não aparece de novo depois de fechar.
            </Alert>
          ) : null}

          <ul className="access-batch__list">
            {sent.map(({ volunteer, link }) => {
              const message = accessMessage(volunteer.name, link, true);
              const whatsApp = whatsAppHref(volunteer.phone);
              return (
                <li key={volunteer.id} className="access-batch__result">
                  <span className="access-batch__name">
                    {volunteer.name}
                    <span className="table__secondary">{volunteer.email}</span>
                  </span>
                  <span className="access-batch__actions">
                    {done.has(volunteer.id) ? (
                      <span className="access-batch__done" title="Já mandado ou copiado">
                        <IconCheck size={16} />
                        <span className="sr-only">Já mandado ou copiado</span>
                      </span>
                    ) : null}
                    {whatsApp ? (
                      <a
                        className="btn btn--sm"
                        href={`${whatsApp}?text=${encodeURIComponent(message)}`}
                        target="_blank"
                        rel="noopener noreferrer"
                        aria-label={`Mandar o link de ${volunteer.name} pelo WhatsApp`}
                        onClick={() => markDone([volunteer.id])}
                      >
                        <IconWhatsApp size={15} />
                        WhatsApp
                      </a>
                    ) : null}
                    <Button
                      small
                      aria-label={`Copiar a mensagem para ${volunteer.name}`}
                      onClick={() => void copy(message, [volunteer.id], 'Mensagem copiada')}
                    >
                      Copiar
                    </Button>
                  </span>
                </li>
              );
            })}
          </ul>

          {failed.length > 0 ? (
            <Alert kind="error">
              {failed.length === 1 ? 'Um link não saiu.' : `${failed.length} links não saíram.`}
              <ul className="access-batch__failed">
                {failed.map((item) => (
                  <li key={item.name}>
                    {item.name}: {item.reason}
                  </li>
                ))}
              </ul>
            </Alert>
          ) : null}
        </div>
      </Modal>

      {leaving ? (
        <ConfirmDialog
          title="Fechar sem mandar todos?"
          message={`${missing === 1 ? 'Falta mandar 1 link, que some' : `Faltam ${missing} links, que somem`} ao fechar. Dá para gerar outros depois, em Acesso em lote.`}
          confirmLabel="Fechar assim mesmo"
          onCancel={() => setLeaving(false)}
          onConfirm={onClose}
        />
      ) : null}
    </>
  );
}
