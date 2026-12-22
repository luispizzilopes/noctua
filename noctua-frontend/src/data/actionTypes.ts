import {
  Code2,
  Database,
  FilePen,
  Globe,
  Mail,
  ListTree,
  SquareTerminal,
  Wand2,
  Webhook,
  type LucideIcon,
  Timer,
  PhoneIncoming,
} from 'lucide-react';
import type { ActionType } from '../types/automation';

// Rótulos e ícones dos tipos de ação; as permissões padrão de cada tipo vêm do backend (permissions ausente).
export const actionTypes: Record<
  ActionType,
  { label: string; description: string; icon: LucideIcon }
> = {
  WebResearch: {
    label: 'Pesquisa na web',
    description: 'Busca e resume informações online.',
    icon: Globe,
  },
  DataCollection: {
    label: 'Coleta de dados',
    description: 'Reúne dados de fontes liberadas.',
    icon: Database,
  },
  Files: {
    label: 'Arquivos',
    description: 'Lê e edita arquivos do espaço de trabalho.',
    icon: FilePen,
  },
  Code: { label: 'Código', description: 'Altera código, roda comandos e abre PR.', icon: Code2 },
  Planning: { label: 'Planejamento', description: 'Produz planos e decisões.', icon: ListTree },
  Script: { label: 'Script', description: 'Executa comandos liberados.', icon: SquareTerminal },
  Free: { label: 'Livre', description: 'Instrução aberta, sem tipo definido.', icon: Wand2 },
  Email: {
    label: 'E-mail',
    description: 'Envia um e-mail com o que as etapas anteriores produziram, sem usar o Claude.',
    icon: Mail,
  },
  Http: {
    label: 'HTTP',
    description: 'Envia uma requisição a um serviço e entrega a resposta, sem usar o Claude.',
    icon: Webhook,
  },
  HttpPolling: {
    label: 'HTTP com polling',
    description:
      'Envia uma requisição e consulta um endpoint de status até concluir, sem usar o Claude.',
    icon: Timer,
  },
  HttpCallback: {
    label: 'HTTP com callback',
    description:
      'Envia uma requisição e espera o serviço chamar de volta, sem usar o Claude nem consultar.',
    icon: PhoneIncoming,
  },
};

export const actionTypeOptions = (Object.keys(actionTypes) as ActionType[]).map((value) => ({
  value,
  label: actionTypes[value].label,
}));
