import { Suspense, useEffect, useState } from 'react';
import { Link, Navigate, Outlet, useLocation } from 'react-router-dom';
import { organizationApi } from '../../api/endpoints';
import { useAuth } from '../../context/AuthContext';
import { OfflineBanner } from '../../offline/OfflineBanner';
import { UpdateBanner } from '../../offline/UpdateBanner';
import { Loading } from '../ui/Feedback';
import { IconCalendarDays, IconMenu } from '../ui/Icons';
import { AccountMenu } from './AccountMenu';
import { BottomBar } from './BottomBar';
import { GlobalSearch } from './GlobalSearch';
import { NewTaskButton, NewTaskHost } from './NewTask';
import { NotificationBell } from './NotificationBell';
import { TermsGate } from './TermsGate';
import { Sidebar } from './Sidebar';
import { agendaOrigin, rememberAgendaOrigin, sectionTitle } from './sections';

/** Conta so da gestao nacional (sem nucleo) so usa estas telas; o resto e de dentro de um nucleo. */
const nationalOnlyPaths = /^\/(nacional|configuracoes|ajuda)(\/|$)/;

export function AppLayout() {
  const location = useLocation();
  const { canManage, hasNucleo } = useAuth();
  const [menuOpen, setMenuOpen] = useState(false);
  const [organizationName, setOrganizationName] = useState(hasNucleo ? 'Engenheiros Sem Fronteiras' : 'Gestão nacional');

  useEffect(() => {
    if (!hasNucleo) return;
    organizationApi
      .get()
      .then((organization) => setOrganizationName(organization.name))
      .catch(() => undefined);
  }, [hasNucleo]);

  useEffect(() => setMenuOpen(false), [location.pathname]);

  if (!hasNucleo && !nationalOnlyPaths.test(location.pathname)) return <Navigate to="/nacional" replace />;

  // Para o voluntario comum, Configuracoes e so a propria conta.
  const title =
    !canManage && location.pathname.startsWith('/configuracoes')
      ? 'Minha conta'
      : sectionTitle(location.pathname);
  // Na Agenda, o icone do calendario volta para a tela de onde ela foi aberta (liga e desliga, como o menu).
  const onAgenda = location.pathname.startsWith('/agenda');
  const agendaBack = onAgenda ? agendaOrigin() : null;

  return (
    <div className="app">
      <Sidebar open={menuOpen} organizationName={organizationName} onNavigate={() => setMenuOpen(false)} />
      {menuOpen ? <div className="scrim" onClick={() => setMenuOpen(false)} /> : null}

      <div className="main">
        <header className={`header${hasNucleo ? ' header--search' : ''}`}>
          <button
            type="button"
            className="icon-button sidebar__toggle"
            onClick={() => setMenuOpen((value) => !value)}
            aria-label="Abrir menu"
          >
            <IconMenu size={18} />
          </button>

          <span className="header__title">{title}</span>
          <span className="header__spacer" />

          {/* Busca, agenda e avisos sao do dia a dia do nucleo. A Agenda nao tem item no menu: fica aqui, a um toque de
              qualquer tela, tambem no celular. */}
          {hasNucleo ? (
            <>
              <GlobalSearch />
              <NewTaskButton />
              <Link
                to={agendaBack ? agendaBack.path : '/agenda'}
                className={`icon-button header__agenda${onAgenda ? ' header__agenda--active' : ''}`}
                aria-label={agendaBack ? `Fechar a Agenda e voltar para ${agendaBack.title}` : 'Agenda'}
                title={agendaBack ? `Voltar para ${agendaBack.title}` : 'Agenda'}
                aria-current={onAgenda ? 'page' : undefined}
                onClick={() => {
                  if (!onAgenda) rememberAgendaOrigin(location.pathname + location.search);
                }}
              >
                <IconCalendarDays size={19} />
              </Link>
              <NotificationBell />
            </>
          ) : null}

          <div className="header__user">
            <AccountMenu />
          </div>
        </header>

        <main className="content">
          <UpdateBanner />
          <OfflineBanner />
          {/* A tela aberta carrega sob demanda (App.tsx): enquanto chega, o menu e o topo continuam no lugar. */}
          <Suspense fallback={<Loading />}>
            <Outlet />
          </Suspense>
        </main>

        {hasNucleo ? (
          <>
            <BottomBar />
            <NewTaskHost />
          </>
        ) : null}

        <TermsGate />
      </div>
    </div>
  );
}
