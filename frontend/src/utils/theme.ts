import { useSyncExternalStore } from 'react';

/** "aparelho" segue o claro ou escuro do celular ou do computador, e muda junto com ele. */
export type ThemeChoice = 'claro' | 'escuro' | 'aparelho';

export const THEME_CHOICES: Array<{ key: ThemeChoice; label: string; hint: string }> = [
  { key: 'claro', label: 'Claro', hint: 'Sempre claro neste aparelho' },
  { key: 'escuro', label: 'Escuro', hint: 'Sempre escuro neste aparelho' },
  { key: 'aparelho', label: 'Do aparelho', hint: 'Igual ao tema do seu celular ou computador' }
];

/** Vale para o aparelho, nao para a conta: continua depois do "Sair". */
const THEME_KEY = 'esf.tema';

/** Cor da barra do navegador no celular: a mesma do topo da tela (--bg). */
const BAR_COLOR = { light: '#f3f5f2', dark: '#121614' };

const systemDark = window.matchMedia('(prefers-color-scheme: dark)');
const listeners = new Set<() => void>();

let choice = readChoice();

function readChoice(): ThemeChoice {
  try {
    const saved = localStorage.getItem(THEME_KEY);
    return saved === 'claro' || saved === 'escuro' ? saved : 'aparelho';
  } catch {
    return 'aparelho';
  }
}

/** Poe o tema no <html>. O index.html faz o mesmo antes do primeiro desenho: mudou aqui, mude la. */
function apply() {
  const theme = choice === 'escuro' || (choice === 'aparelho' && systemDark.matches) ? 'dark' : 'light';
  document.documentElement.dataset.theme = theme;
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', BAR_COLOR[theme]);
}

function setChoice(next: ThemeChoice) {
  choice = next;
  try {
    localStorage.setItem(THEME_KEY, next);
  } catch {
    // Sem armazenamento (navegacao privada restrita): vale ate fechar a aba.
  }
  apply();
  listeners.forEach((listener) => listener());
}

/** Acompanha o tema do aparelho e a troca feita em outra aba. */
export function startTheme() {
  apply();
  systemDark.addEventListener('change', apply);
  window.addEventListener('storage', (event) => {
    if (event.key !== THEME_KEY) return;
    choice = readChoice();
    apply();
    listeners.forEach((listener) => listener());
  });
}

/** O tema escolhido e a funcao que troca (menu da conta). */
export function useThemeChoice() {
  const current = useSyncExternalStore(
    (listener) => {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    () => choice
  );
  return [current, setChoice] as const;
}
