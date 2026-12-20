/**
 * Nome da secao de cada endereco, igual ao item marcado no menu. Usado no topo (AppLayout) e no "voltar" da Agenda,
 * que nao tem item no menu e abre por cima de qualquer tela.
 */
const titles: Array<{ match: RegExp; title: string }> = [
  { match: /^\/$/, title: 'Início' },
  { match: /^\/projetos/, title: 'Projetos' },
  { match: /^\/programas/, title: 'Projetos' },
  { match: /^\/tarefas/, title: 'Tarefas' },
  { match: /^\/agenda/, title: 'Agenda' },
  { match: /^\/voluntarios/, title: 'Voluntários' },
  { match: /^\/candidaturas/, title: 'Candidaturas' },
  { match: /^\/relatorios/, title: 'Relatórios' },
  { match: /^\/configuracoes/, title: 'Configurações' },
  { match: /^\/ajuda/, title: 'Ajuda' },
  { match: /^\/nacional/, title: 'Gestão nacional' }
];

export function sectionTitle(pathname: string) {
  return titles.find((entry) => entry.match.test(pathname))?.title ?? 'Plataforma';
}

/** Tela de onde a Agenda foi aberta pelo icone do topo (por aba do navegador: vale ao recarregar a Agenda). */
const AGENDA_ORIGIN_KEY = 'esf.agenda.origem';

export function rememberAgendaOrigin(path: string) {
  try {
    sessionStorage.setItem(AGENDA_ORIGIN_KEY, path);
  } catch {
    // Sem armazenamento (navegacao privada restrita): a Agenda fica sem o "voltar".
  }
}

/** Endereco e nome da tela de onde a Agenda foi aberta, ou null quando ela foi aberta direto por um link. */
export function agendaOrigin(): { path: string; title: string } | null {
  let path: string | null = null;
  try {
    path = sessionStorage.getItem(AGENDA_ORIGIN_KEY);
  } catch {
    return null;
  }
  if (!path || !path.startsWith('/') || path.startsWith('/agenda')) return null;
  return { path, title: sectionTitle(path.split('?')[0]) };
}
