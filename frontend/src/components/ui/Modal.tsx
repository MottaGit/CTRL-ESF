import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Button } from './Button';
import { IconClose } from './Icons';

interface ModalProps {
  title: string;
  subtitle?: string;
  size?: 'narrow' | 'default' | 'wide' | 'item';
  onClose: () => void;
  footer?: ReactNode;
  children: ReactNode;
  /** false: sem botao de fechar, sem Esc e sem clique fora (ex.: aceite obrigatorio da politica). */
  closable?: boolean;
  /**
   * Janela de formulario: depois que a pessoa digitou ou escolheu algo, o clique fora e o Esc (os dois que acontecem
   * sem querer) perguntam antes de fechar. O X e o "Cancelar" continuam fechando direto.
   */
  guardChanges?: boolean;
  /** Cabecalho no lugar do titulo em texto (ex.: titulo editavel no lugar); o `title` continua sendo o nome da janela. */
  heading?: ReactNode;
  /** Acoes no cabecalho, antes do X (ex.: o menu "..."). */
  actions?: ReactNode;
  /**
   * false: a janela nao poe entrada no historico do celular, porque quem abre ja cuida disso pelo endereco (ex.: a
   * tarefa aberta por `?tarefa=id`, que o "voltar" fecha sozinho).
   */
  history?: boolean;
}

// Modais abertos, do mais antigo ao mais recente: um pode abrir por cima de outro (ex.: "Novo programa" dentro do
// formulario de projeto). Esc fecha so o de cima, e a pagina so volta a rolar quando o ultimo fecha.
const openModals: symbol[] = [];

// ---------- celular: o "voltar" do aparelho fecha a janela (M2) ----------
// Cada janela de conteudo ou formulario aberta no celular poe uma entrada no historico, com o mesmo endereco e uma
// marca (esfModal). O "voltar" tira a entrada e a janela fecha; fechar pela tela (X, Cancelar, salvar) tira a entrada
// com history.back(). Essas voltas "proprias" sao contadas para nenhuma janela confundi-las com o voltar da pessoa, e
// uma janela que abre enquanto ha volta pendente so poe a entrada depois dela.
const MOBILE_QUERY = '(max-width: 900px)';
const liveEntries = new Set<string>();
let pendingBacks = 0;
let afterBacks: Array<() => void> = [];
let ownPop: Event | null = null;

function goBackOnce() {
  pendingBacks++;
  window.history.back();
}

if (typeof window !== 'undefined') {
  // Registrado antes de qualquer janela: roda primeiro em cada "popstate".
  window.addEventListener('popstate', (event) => {
    if (pendingBacks > 0) {
      pendingBacks--;
      ownPop = event;
      if (pendingBacks === 0) {
        const run = afterBacks;
        afterBacks = [];
        run.forEach((push) => push());
      }
      return;
    }
    // Entrada de uma janela que ja fechou (ex.: saiu dela por um link): pula para nao precisar de dois "voltar".
    const token = (window.history.state as { esfModal?: string } | null)?.esfModal;
    if (token && !liveEntries.has(token)) {
      goBackOnce();
    }
  });
}

function entryToken(): string | undefined {
  return (window.history.state as { esfModal?: string } | null)?.esfModal;
}

export function Modal({
  title,
  subtitle,
  size = 'default',
  onClose,
  footer,
  children,
  closable = true,
  guardChanges = false,
  heading,
  actions,
  history = true
}: ModalProps) {
  const dialogRef = useRef<HTMLDivElement>(null);
  // Algo foi digitado ou escolhido dentro da janela (eventos input/change de qualquer campo, inclusive o editor).
  const touchedRef = useRef(false);
  const [confirmingDiscard, setConfirmingDiscard] = useState(false);
  const onCloseRef = useRef(onClose);
  onCloseRef.current = onClose;
  const guardRef = useRef(guardChanges);
  guardRef.current = guardChanges;
  // Confirmacao (estreita) continua pequena e fora do historico; o resto ocupa a tela toda no celular.
  const full = size !== 'narrow';

  // Celular: o "voltar" do aparelho fecha a janela (ver o comeco do arquivo).
  useEffect(() => {
    if (!history || !closable || !full || !window.matchMedia(MOBILE_QUERY).matches) return;
    const token = `m${Date.now().toString(36)}${Math.random().toString(36).slice(2, 8)}`;
    let pushed = false;

    const onPop = (event: PopStateEvent) => {
      if (event === ownPop || entryToken() === token) return;
      // A pessoa voltou: com algo preenchido, a entrada volta e a janela pergunta antes de descartar.
      if (guardRef.current && touchedRef.current) {
        window.history.pushState({ ...(window.history.state as object | null), esfModal: token }, '');
        setConfirmingDiscard(true);
        return;
      }
      pushed = false;
      onCloseRef.current();
    };
    const push = () => {
      window.history.pushState({ ...(window.history.state as object | null), esfModal: token }, '');
      pushed = true;
      window.addEventListener('popstate', onPop);
    };

    liveEntries.add(token);
    if (pendingBacks > 0) afterBacks.push(push);
    else push();

    return () => {
      window.removeEventListener('popstate', onPop);
      liveEntries.delete(token);
      afterBacks = afterBacks.filter((fn) => fn !== push);
      // Fechou pela tela: tira a entrada que a janela pos, se ela ainda e a de cima.
      if (pushed && entryToken() === token) goBackOnce();
    };
    // A janela decide uma vez, ao abrir.
  }, []);

  // Fechar "sem querer" (Esc, clique fora): pergunta antes quando ha algo preenchido.
  const requestCloseRef = useRef<() => void>(() => undefined);
  requestCloseRef.current = () => {
    if (!closable) return;
    if (guardChanges && touchedRef.current) setConfirmingDiscard(true);
    else onClose();
  };

  // Trocar de modo (ex.: ler -> editar) recomeca a contagem do que foi preenchido.
  useEffect(() => {
    touchedRef.current = false;
  }, [guardChanges]);

  useEffect(() => {
    const node = dialogRef.current;
    if (!node) return;
    const markTouched = () => {
      touchedRef.current = true;
    };
    node.addEventListener('input', markTouched);
    node.addEventListener('change', markTouched);
    return () => {
      node.removeEventListener('input', markTouched);
      node.removeEventListener('change', markTouched);
    };
  }, []);

  useEffect(() => {
    const id = Symbol('modal');
    openModals.push(id);
    const handleKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && openModals[openModals.length - 1] === id) requestCloseRef.current();
    };
    document.addEventListener('keydown', handleKey);
    document.body.style.overflow = 'hidden';
    return () => {
      document.removeEventListener('keydown', handleKey);
      openModals.splice(openModals.indexOf(id), 1);
      if (openModals.length === 0) document.body.style.overflow = '';
    };
  }, []);

  const sizeClass =
    size === 'wide' ? ' modal--wide' : size === 'item' ? ' modal--item' : size === 'narrow' ? ' modal--narrow' : '';

  return (
    <div
      className={`modal-backdrop${full ? ' modal-backdrop--full' : ''}`}
      onMouseDown={(event) => event.target === event.currentTarget && requestCloseRef.current()}
    >
      <div className={`modal${sizeClass}`} role="dialog" aria-modal="true" aria-label={title} ref={dialogRef}>
        <div className="modal__head">
          <div className="modal__heading">
            {heading ?? <div className="modal__title">{title}</div>}
            {subtitle ? <div className="modal__subtitle">{subtitle}</div> : null}
          </div>
          {actions ? <div className="modal__actions">{actions}</div> : null}
          {closable ? (
            <button
              type="button"
              className={`icon-button${actions ? '' : ' ml-auto'}`}
              onClick={onClose}
              aria-label="Fechar"
            >
              <IconClose />
            </button>
          ) : null}
        </div>
        <div className="modal__body">{children}</div>
        {footer ? <div className="modal__foot">{footer}</div> : null}
      </div>

      {confirmingDiscard ? (
        <Modal
          title="Descartar o que foi preenchido?"
          size="narrow"
          onClose={() => setConfirmingDiscard(false)}
          footer={
            <>
              <Button onClick={() => setConfirmingDiscard(false)}>Continuar preenchendo</Button>
              <Button variant="danger" onClick={onClose}>
                Descartar
              </Button>
            </>
          }
        >
          <p className="text-muted">
            O que você preencheu em “{title}” ainda não foi salvo e será perdido.
          </p>
        </Modal>
      ) : null}
    </div>
  );
}
