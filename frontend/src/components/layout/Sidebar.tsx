import { useEffect, useState, type ReactNode } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { applicationsApi, projectsApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { shortProjectName } from '../../utils/projectName';
import { BrandMark } from '../ui/BrandMark';

interface SidebarProps {
  open: boolean;
  organizationName: string;
  onNavigate: () => void;
}

/** Secoes do menu, so com palavras: o icone de cada uma fica na barra de baixo do celular. */
const sections = [
  { to: '/', label: 'Início' },
  // Programas ficam dentro de Projetos (Projetos › Programas).
  { to: '/projetos', label: 'Projetos', also: '/programas' },
  { to: '/tarefas', label: 'Tarefas' },
  { to: '/voluntarios', label: 'Voluntários' },
  // Candidaturas: administrador ou quem tem a permissao de recrutamento; o numero e o das inscricoes novas.
  { to: '/candidaturas', label: 'Candidaturas', recruitOnly: true },
  { to: '/relatorios', label: 'Relatórios' },
  // Gestao nacional: numeros de todos os nucleos, os nucleos e os indicadores nacionais.
  { to: '/nacional', label: 'Nacional', nationalOnly: true }
];

/** Quantos projetos o menu mostra; os outros ficam em "Todos os seus". */
const PROJECT_LIMIT = 6;

export function Sidebar({ open, organizationName, onNavigate }: SidebarProps) {
  const { canManage, canRecruit, hasNucleo, isNational } = useAuth();
  const { pathname } = useLocation();
  const [newApplications, setNewApplications] = useState(0);
  const projects = useMyProjects(pathname);
  const shownProjects = projects.slice(0, PROJECT_LIMIT);

  // Conta so da gestao nacional nao tem nucleo: so o item Nacional.
  const visible = sections.filter((item) => (item.nationalOnly ? isNational : hasNucleo && (!item.recruitOnly || canRecruit)));

  // Inscricoes novas: busca ao abrir e a cada troca de tela (quem le uma inscricao muda o numero).
  useEffect(() => {
    if (!canRecruit) return;
    let active = true;
    applicationsApi
      .formSettings()
      .then((settings) => active && setNewApplications(settings.newCount))
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, [canRecruit, pathname]);

  const isAt = (path: string) => pathname === path || (path !== '/' && pathname.startsWith(`${path}/`));
  // Um item marcado por vez: no projeto que esta em "Seus projetos", a marca vai para ele e sai de "Projetos".
  const openProject = shownProjects.find((project) => isAt(`/projetos/${project.id}`));

  return (
    <aside className={`sidebar${open ? ' sidebar--open' : ''}`}>
      <div className="sidebar__brand">
        <BrandMark />
        <span className="sidebar__name">{organizationName}</span>
      </div>

      <nav aria-label="Seções">
        {visible.map((item) => (
          <NavItem
            key={item.to}
            to={item.to}
            active={!openProject && (isAt(item.to) || (item.also !== undefined && isAt(item.also)))}
            onNavigate={onNavigate}
          >
            {item.label}
            {item.recruitOnly && newApplications > 0 ? (
              <span className="nav-item__count num" aria-label={`${newApplications} ${newApplications === 1 ? 'nova' : 'novas'}`}>
                {newApplications}
              </span>
            ) : null}
          </NavItem>
        ))}
      </nav>

      {shownProjects.length > 0 ? (
        <nav aria-labelledby="menu-seus-projetos">
          <h2 className="sidebar__label" id="menu-seus-projetos">
            Seus projetos
          </h2>
          {shownProjects.map((project) => (
            <NavItem
              key={project.id}
              to={`/projetos/${project.id}`}
              active={project === openProject}
              title={project.name}
              onNavigate={onNavigate}
            >
              <span className="nav-item__text">{project.title}</span>
            </NavItem>
          ))}
          {projects.length > PROJECT_LIMIT ? (
            <Link className="nav-item nav-item--more" to="/projetos?meus=1" onClick={onNavigate}>
              Todos os seus ({projects.length})
            </Link>
          ) : null}
        </nav>
      ) : null}

      {/* Configuracoes e da coordenacao; o voluntario chega na propria conta pelo menu do avatar. */}
      {canManage ? (
        <nav className="sidebar__foot" aria-label="Administração">
          <NavItem to="/configuracoes" active={isAt('/configuracoes')} onNavigate={onNavigate}>
            Configurações
          </NavItem>
        </nav>
      ) : null}
    </aside>
  );
}

interface NavItemProps {
  to: string;
  active: boolean;
  title?: string;
  onNavigate: () => void;
  children: ReactNode;
}

function NavItem({ to, active, title, onNavigate, children }: NavItemProps) {
  return (
    <Link
      to={to}
      title={title}
      onClick={onNavigate}
      className={`nav-item${active ? ' nav-item--active' : ''}`}
      aria-current={active ? 'page' : undefined}
    >
      {children}
    </Link>
  );
}

/**
 * Projetos em planejamento ou andamento em que a pessoa e responsavel ou esta na equipe, os mesmos do diario do Inicio.
 * Busca ao abrir, ao trocar de projeto e ao sair da area de projetos: e la que se cria projeto e se muda a equipe.
 */
function useMyProjects(pathname: string) {
  const { user, hasNucleo } = useAuth();
  const volunteerId = hasNucleo ? user?.volunteerId : null;
  const [projects, setProjects] = useState<Array<{ id: string; name: string; title: string }>>([]);
  const projectPath = pathname.startsWith('/projetos') ? pathname : '';

  useEffect(() => {
    if (!volunteerId) {
      setProjects([]);
      return;
    }
    let active = true;
    projectsApi
      .list({ memberVolunteerId: volunteerId })
      .then((list) => {
        if (!active) return;
        const mine = list
          .filter((project) => project.status === 'Planejamento' || project.status === 'EmAndamento')
          .map(({ id, name, programName }) => ({ id, name, title: shortProjectName(name, programName).title }));
        // Pelo nome que aparece: na ordem do nome inteiro (com o programa na frente), a lista parecia embaralhada.
        setProjects(mine.sort((a, b) => a.title.localeCompare(b.title, 'pt-BR')));
      })
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, [volunteerId, projectPath]);

  return projects;
}
