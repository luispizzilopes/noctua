import {
  Bell,
  Cpu,
  FolderOpen,
  LayoutDashboard,
  KeyRound,
  Mail,
  ListChecks,
  Play,
  Settings,
  SquareKanban,
  Workflow,
  type LucideIcon,
} from 'lucide-react';

export interface NavItem {
  path: string;
  label: string;
  icon: LucideIcon;
  section: 'principal' | 'destinos' | 'sistema';
  end?: boolean;
}

export const navItems: NavItem[] = [
  { path: '/', label: 'Painel', icon: LayoutDashboard, section: 'principal', end: true },
  { path: '/automations', label: 'Automações', icon: Workflow, section: 'principal' },
  { path: '/runs', label: 'Execuções', icon: Play, section: 'principal' },
  { path: '/boards', label: 'Quadros', icon: SquareKanban, section: 'destinos' },
  { path: '/todos', label: 'TODO lists', icon: ListChecks, section: 'destinos' },
  { path: '/notifications', label: 'Notificações', icon: Bell, section: 'sistema' },
  { path: '/model-profiles', label: 'Perfis de modelo', icon: Cpu, section: 'sistema' },
  { path: '/workspaces', label: 'Espaços de trabalho', icon: FolderOpen, section: 'sistema' },
  { path: '/email', label: 'E-mail', icon: Mail, section: 'sistema' },
  { path: '/secrets', label: 'Cofre de segredos', icon: KeyRound, section: 'sistema' },
  { path: '/settings', label: 'Configurações', icon: Settings, section: 'sistema' },
];

export const navSections: { id: NavItem['section']; label: string }[] = [
  { id: 'principal', label: 'Principal' },
  { id: 'destinos', label: 'Destinos' },
  { id: 'sistema', label: 'Sistema' },
];
