import { useState } from 'react';
import { Outlet } from 'react-router-dom';
import { ConnectionBanner } from '../ConnectionBanner/ConnectionBanner';
import { Header } from '../Header/Header';
import { Sidebar } from '../Sidebar/Sidebar';
import { Content, Main, Shell } from './AppLayout.styles';

export function AppLayout() {
  const [menuOpen, setMenuOpen] = useState(false);

  return (
    <Shell>
      <Sidebar open={menuOpen} onNavigate={() => setMenuOpen(false)} />
      <Main>
        <Header onMenu={() => setMenuOpen(true)} />
        <ConnectionBanner />
        <Content>
          <Outlet />
        </Content>
      </Main>
    </Shell>
  );
}
