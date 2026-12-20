import { useEffect, useState } from 'react';
import { NavLink, useLocation } from 'react-router-dom';
import { applicationsApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { BrandMark } from '../ui/BrandMark';
import {
  IconChecklist,
  IconGlobe,
  IconHome,
  IconProjects,
  IconReports,
  IconSettings,
  IconUserPlus,
  IconVolunteers
} from '../ui/Icons';

interface SidebarProps {
  open: boolean;
  organizationName: string;
  onNavigate: () => void;
}

const items = [
  { to: '/', label: 'Início', icon: IconHome, end: true },
  // Programas ficam dentro de Projetos (Projetos › Programas).
  { to: '/projetos', label: 'Projetos', icon: IconProjects, end: false, also: '/programas' },
  { to: '/tarefas', label: 'Tarefas', icon: IconChecklist, end: false },
  { to: '/voluntarios', label: 'Voluntários', icon: IconVolunteers, end: false },
  // Candidaturas: administrador ou quem tem a permissao de recrutamento; o numero e o das inscricoes novas.
  { to: '/candidaturas', label: 'Candidaturas', icon: IconUserPlus, end: false, recruitOnly: true },
  { to: '/relatorios', label: 'Relatórios', icon: IconReports, end: false },
  // Configuracoes e da coordenacao; o voluntario chega na propria conta pelo menu do avatar.
  { to: '/configuracoes', label: 'Configurações', icon: IconSettings, end: false, manageOnly: true },
  // Gestao nacional: numeros de todos os nucleos, os nucleos e os indicadores nacionais.
  { to: '/nacional', label: 'Nacional', icon: IconGlobe, end: false, nationalOnly: true }
];

export function Sidebar({ open, organizationName, onNavigate }: SidebarProps) {
  const { canManage, canRecruit, hasNucleo, isNational } = useAuth();
  const { pathname } = useLocation();
  const [newApplications, setNewApplications] = useState(0);
  // Conta so da gestao nacional nao tem nucleo: so o item Nacional.
  const visible = items.filter((item) =>
    item.nationalOnly
      ? isNational
      : hasNucleo && (!item.manageOnly || canManage) && (!item.recruitOnly || canRecruit)
  );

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

  return (
    <aside className={`sidebar${open ? ' sidebar--open' : ''}`}>
      <div className="sidebar__brand">
        <BrandMark />
        <span>
          <span className="sidebar__name">{organizationName}</span>
          <span className="sidebar__sub">Gestão de projetos</span>
        </span>
      </div>

      <nav className="sidebar__group">
        {visible.map((item) => (
          <NavLink
            key={item.to}
            to={item.to}
            end={item.end}
            onClick={onNavigate}
            className={({ isActive }) =>
              `nav-item${isActive || (item.also !== undefined && pathname.startsWith(item.also)) ? ' nav-item--active' : ''}`
            }
          >
            <item.icon className="nav-item__icon" />
            {item.label}
            {item.recruitOnly && newApplications > 0 ? (
              <span className="nav-item__count num" aria-label={`${newApplications} ${newApplications === 1 ? 'nova' : 'novas'}`}>
                {newApplications}
              </span>
            ) : null}
          </NavLink>
        ))}
      </nav>
    </aside>
  );
}
