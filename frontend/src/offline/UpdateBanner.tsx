import { useEffect, useState } from 'react';
import { Alert } from '../components/ui/Feedback';
import { onNewVersion } from './offline';

/**
 * Faixa no topo quando uma versao nova da plataforma foi publicada e esta aba ainda roda a anterior. Nao recarrega
 * sozinha: a pessoa pode estar no meio de um texto; o "Atualizar" recarrega quando ela quiser.
 */
export function UpdateBanner() {
  const [ready, setReady] = useState(false);

  useEffect(() => onNewVersion(() => setReady(true)), []);

  if (!ready) return null;

  return (
    <div className="offline-banner" role="status">
      <Alert kind="info">
        <div className="load-error">
          <span>
            <strong>Versão nova da plataforma.</strong> Atualize para ver as novidades; o que não foi salvo nesta tela se
            perde.
          </span>
          <button type="button" className="btn btn--sm" onClick={() => window.location.reload()}>
            Atualizar
          </button>
        </div>
      </Alert>
    </div>
  );
}
