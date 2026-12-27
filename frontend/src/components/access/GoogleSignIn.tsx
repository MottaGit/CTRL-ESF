import { useEffect, useRef, useState } from 'react';
import { ApiError } from '../../api/client';
import { authApi } from '../../api/endpoints';
import type { LoginResponse } from '../../types/api';

const SCRIPT_URL = 'https://accounts.google.com/gsi/client';

/** O pouco que usamos da biblioteca do Google (Google Identity Services). */
interface GoogleAccounts {
  accounts: {
    id: {
      initialize: (config: { client_id: string; callback: (response: { credential: string }) => void }) => void;
      renderButton: (parent: HTMLElement, options: Record<string, string | number>) => void;
    };
  };
}

declare global {
  interface Window {
    google?: GoogleAccounts;
  }
}

let script: Promise<GoogleAccounts> | null = null;

/** Busca a biblioteca uma vez so, e so em tela que mostra o botao: o resto da plataforma nao fala com o Google. */
function loadGoogle() {
  script ??= new Promise<GoogleAccounts>((resolve, reject) => {
    const element = document.createElement('script');
    element.src = SCRIPT_URL;
    element.async = true;
    element.onload = () => (window.google ? resolve(window.google) : reject(new Error('Biblioteca do Google incompleta.')));
    element.onerror = () => reject(new Error('Biblioteca do Google bloqueada ou fora do ar.'));
    document.head.appendChild(element);
  }).catch((error) => {
    script = null;
    throw error;
  });
  return script;
}

interface GoogleSignInProps {
  onSignedIn: (result: LoginResponse) => void;
  /** null: comecou uma tentativa nova, a mensagem anterior some. */
  onError: (message: string | null) => void;
}

/**
 * "ou" + botao "Continuar com o Google", para quem ja tem acesso com aquele e-mail. Nao aparece quando a plataforma nao tem o
 * login do Google configurado ou quando o botao nao carrega (bloqueador, sem internet): fica so e-mail e senha.
 */
export function GoogleSignIn({ onSignedIn, onError }: GoogleSignInProps) {
  const [clientId, setClientId] = useState<string | null>(null);
  const [ready, setReady] = useState(false);
  const [entering, setEntering] = useState(false);
  const holder = useRef<HTMLDivElement>(null);
  // O Google guarda a funcao da primeira vez; por aqui ela sempre chama a versao atual da tela.
  const handlers = useRef({ onSignedIn, onError });
  handlers.current = { onSignedIn, onError };

  useEffect(() => {
    let active = true;
    authApi
      .loginOptions()
      .then((options) => active && setClientId(options.googleClientId ?? null))
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    if (!clientId) return;
    let active = true;

    async function enter(credential: string) {
      handlers.current.onError(null);
      setEntering(true);
      try {
        const result = await authApi.loginWithGoogle(credential);
        if (active) handlers.current.onSignedIn(result);
      } catch (err) {
        if (active) handlers.current.onError(err instanceof ApiError ? err.message : 'Não foi possível entrar com o Google.');
      } finally {
        if (active) setEntering(false);
      }
    }

    loadGoogle()
      .then((google) => {
        if (!active || !holder.current) return;
        google.accounts.id.initialize({ client_id: clientId, callback: ({ credential }) => void enter(credential) });
        google.accounts.id.renderButton(holder.current, {
          type: 'standard',
          theme: 'outline',
          size: 'large',
          text: 'continue_with',
          logo_alignment: 'center',
          locale: 'pt-BR',
          width: Math.min(400, holder.current.offsetWidth)
        });
        setReady(true);
      })
      .catch(() => undefined);

    return () => {
      active = false;
    };
  }, [clientId]);

  if (!clientId) return null;

  return (
    <div className={`login__google${ready ? '' : ' login__google--loading'}`} aria-busy={entering}>
      <p className="login__or">{entering ? 'Entrando com o Google…' : 'ou'}</p>
      <div ref={holder} className="login__google-button" />
    </div>
  );
}
