import { useEffect } from 'react';

/**
 * Leva a busca digitada para a URL (?busca=) 300 ms depois da ultima tecla (regra F6). So grava quando muda: ao abrir a
 * tela nao ha o que gravar. E nao grava se a pessoa ja clicou em outra tela: com a rede lenta, esta continua viva
 * enquanto a proxima baixa, e gravar aqui traria a pessoa de volta.
 */
export function useSearchInUrl(
  search: string,
  inUrl: string,
  updateParams: (changes: Record<string, string | null>) => void
) {
  useEffect(() => {
    const next = search.trim();
    if (next === inUrl) return;
    const page = window.location.pathname;
    const timer = window.setTimeout(() => {
      if (window.location.pathname === page) updateParams({ busca: next || null });
    }, 300);
    return () => window.clearTimeout(timer);
  }, [search, inUrl, updateParams]);
}
