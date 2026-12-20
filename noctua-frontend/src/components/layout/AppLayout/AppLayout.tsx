import { useCallback, useEffect, useState } from 'react';
import { Outlet, useLocation } from 'react-router-dom';
import { useMediaQuery } from '../../../hooks/useMediaQuery';
import { ConnectionBanner } from '../ConnectionBanner/ConnectionBanner';
import { Header } from '../Header/Header';
import { MENU_ID, Sidebar } from '../Sidebar/Sidebar';
import { Content, Main, Page, Shell } from './AppLayout.styles';

const STORAGE_KEY = 'noctua:sidebar';
// Abaixo disto a barra já nasce recolhida (só ícones), para sobrar espaço ao conteúdo.
const WIDE_SCREEN = 1100;

function initialCollapsed(): boolean {
  try {
    const saved = localStorage.getItem(STORAGE_KEY);
    if (saved === 'collapsed') return true;
    if (saved === 'expanded') return false;
  } catch {
    // Sem armazenamento (janela privada, por exemplo): vale o padrão pela largura da tela.
  }
  return typeof window !== 'undefined' && window.innerWidth < WIDE_SCREEN;
}

export function AppLayout() {
  const isMobile = useMediaQuery('(max-width: 860px)');
  const [menuOpen, setMenuOpen] = useState(false);
  const [collapsed, setCollapsed] = useState(initialCollapsed);
  // A entrada anima a troca de seção (primeiro segmento da rota), não a troca de quadro ou de aba dentro dela.
  const section = useLocation().pathname.split('/')[1] ?? '';

  const closeMenu = useCallback(() => setMenuOpen(false), []);

  // A gaveta só existe no celular: se a janela cresce, ela fecha em vez de ficar "aberta" por trás da coluna fixa.
  useEffect(() => {
    if (!isMobile) setMenuOpen(false);
  }, [isMobile]);

  function toggleCollapsed() {
    setCollapsed((current) => {
      const next = !current;
      try {
        localStorage.setItem(STORAGE_KEY, next ? 'collapsed' : 'expanded');
      } catch {
        // Só deixa de lembrar a escolha.
      }
      return next;
    });
  }

  return (
    <Shell>
      <Sidebar
        open={menuOpen}
        collapsed={collapsed}
        isMobile={isMobile}
        onNavigate={closeMenu}
        onToggleCollapsed={toggleCollapsed}
      />
      {/* Com a gaveta aberta, o resto da página fica inerte: o foco e o leitor de tela ficam só no menu. */}
      <Main inert={isMobile && menuOpen}>
        <Header menuOpen={menuOpen} menuId={MENU_ID} onMenu={() => setMenuOpen(true)} />
        <ConnectionBanner />
        <Content>
          <Page key={section}>
            <Outlet />
          </Page>
        </Content>
      </Main>
    </Shell>
  );
}
