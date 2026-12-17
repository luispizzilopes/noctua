import { Logo } from '../../common';
import { navItems, navSections } from '../../../data/navItems';
import { SidebarStatus } from './SidebarStatus';
import { Aside, Backdrop, Brand, Footer, Link, SectionLabel } from './Sidebar.styles';

interface SidebarProps {
  open: boolean;
  onNavigate: () => void;
}

export function Sidebar({ open, onNavigate }: SidebarProps) {
  return (
    <>
      {open && <Backdrop onClick={onNavigate} />}
      <Aside $open={open} aria-label="Menu principal">
        <Brand>
          <Logo />
        </Brand>
        <nav>
          {navSections.map((section) => (
            <div key={section.id}>
              <SectionLabel>{section.label}</SectionLabel>
              {navItems
                .filter((item) => item.section === section.id)
                .map(({ path, label, icon: Icon, end }) => (
                  <Link key={path} to={path} end={end} onClick={onNavigate}>
                    <Icon size={16} aria-hidden="true" />
                    {label}
                  </Link>
                ))}
            </div>
          ))}
        </nav>
        <Footer>
          <SidebarStatus />
        </Footer>
      </Aside>
    </>
  );
}
