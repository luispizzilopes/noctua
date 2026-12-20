import { useEffect, useRef } from 'react';
import { PanelLeftClose, PanelLeftOpen, X } from 'lucide-react';
import { Logo } from '../../common';
import { navItems } from '../../../data/navItems';
import { SidebarStatus } from './SidebarStatus';
import {
  Aside,
  Backdrop,
  CloseButton,
  CollapseButton,
  Footer,
  Label,
  Link,
  Nav,
  Top,
} from './Sidebar.styles';

interface SidebarProps {
  /** Celular: a gaveta está aberta. */
  open: boolean;
  /** Desktop: a barra está recolhida, só com os ícones. */
  collapsed: boolean;
  /** Largura de celular: o menu é uma gaveta e nunca aparece recolhido. */
  isMobile: boolean;
  onNavigate: () => void;
  onToggleCollapsed: () => void;
}

export const MENU_ID = 'menu-principal';

export function Sidebar({
  open,
  collapsed,
  isMobile,
  onNavigate,
  onToggleCollapsed,
}: SidebarProps) {
  const compact = collapsed && !isMobile;
  const closeButton = useRef<HTMLButtonElement>(null);
  const close = useRef(onNavigate);
  close.current = onNavigate;

  // Gaveta aberta: o foco vai para o botão de fechar, Esc fecha e, ao fechar, o foco volta a quem abriu o menu.
  useEffect(() => {
    if (!open || !isMobile) return;
    const opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    closeButton.current?.focus();

    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') close.current();
    };
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('keydown', onKey);
      opener?.focus();
    };
  }, [open, isMobile]);

  const Toggle = compact ? PanelLeftOpen : PanelLeftClose;
  const toggleLabel = compact ? 'Expandir menu' : 'Recolher menu';

  return (
    <>
      <Backdrop $open={open} aria-hidden="true" onClick={onNavigate} />
      {/* Gaveta fechada no celular fica inerte: os links fora da tela não entram na ordem do Tab. */}
      <Aside
        id={MENU_ID}
        $open={open}
        $compact={compact}
        aria-label="Menu principal"
        inert={isMobile && !open}
      >
        <Top $compact={compact}>
          <Logo iconOnly={compact} />
          <CloseButton
            ref={closeButton}
            type="button"
            aria-label="Fechar menu"
            onClick={onNavigate}
          >
            <X size={18} />
          </CloseButton>
        </Top>
        <Nav aria-label="Páginas">
          {navItems.map(({ path, label, icon: Icon, end }) => (
            <Link
              key={path}
              to={path}
              end={end}
              $compact={compact}
              aria-label={label}
              title={compact ? label : undefined}
              onClick={onNavigate}
            >
              <Icon size={18} aria-hidden="true" />
              <Label>{label}</Label>
            </Link>
          ))}
        </Nav>
        <Footer $compact={compact}>
          <CollapseButton
            type="button"
            $compact={compact}
            aria-label={toggleLabel}
            aria-expanded={!compact}
            aria-controls={MENU_ID}
            title={compact ? toggleLabel : undefined}
            onClick={onToggleCollapsed}
          >
            <Toggle size={18} aria-hidden="true" />
            {!compact && 'Recolher menu'}
          </CollapseButton>
          <SidebarStatus compact={compact} />
        </Footer>
      </Aside>
    </>
  );
}
