import { useState } from 'react';
import { Outlet, useLocation } from 'react-router-dom';
import { ConnectionBanner } from '../ConnectionBanner/ConnectionBanner';
import { Header } from '../Header/Header';
import { Sidebar } from '../Sidebar/Sidebar';
import { Content, Main, Page, Shell } from './AppLayout.styles';

export function AppLayout() {
  const [menuOpen, setMenuOpen] = useState(false);
  // A entrada anima a troca de seção (primeiro segmento da rota), não a troca de quadro ou de aba dentro dela.
  const section = useLocation().pathname.split('/')[1] ?? '';

  return (
    <Shell>
      <Sidebar open={menuOpen} onNavigate={() => setMenuOpen(false)} />
      <Main>
        <Header onMenu={() => setMenuOpen(true)} />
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
