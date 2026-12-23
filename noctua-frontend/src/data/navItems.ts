import {
  Bell,
  Cpu,
  FolderOpen,
  LayoutDashboard,
  KeyRound,
  Mail,
  MessageSquare,
  ListChecks,
  Play,
  Plug,
  Wrench,
  Settings,
  SquareKanban,
  Workflow,
  type LucideIcon,
} from 'lucide-react';

export interface NavItem {
  path: string;
  label: string;
  icon: LucideIcon;
  end?: boolean;
}

export const navItems: NavItem[] = [
  { path: '/', label: 'Painel', icon: LayoutDashboard, end: true },
  { path: '/automations', label: 'Automações', icon: Workflow },
  { path: '/assistant', label: 'Assistente', icon: MessageSquare },
  { path: '/runs', label: 'Execuções', icon: Play },
  { path: '/boards', label: 'Quadros', icon: SquareKanban },
  { path: '/todos', label: 'Listas', icon: ListChecks },
  { path: '/model-profiles', label: 'Perfis de modelo', icon: Cpu },
  { path: '/workspaces', label: 'Espaços de trabalho', icon: FolderOpen },
  { path: '/tools', label: 'Ferramentas', icon: Wrench },
  { path: '/mcp', label: 'Integrações (MCP)', icon: Plug },
  { path: '/email', label: 'E-mail', icon: Mail },
  { path: '/secrets', label: 'Cofre de segredos', icon: KeyRound },
  { path: '/notifications', label: 'Notificações', icon: Bell },
  { path: '/settings', label: 'Configurações', icon: Settings },
];
