import type { ActionType, StepDocument } from '../types/automation';

// Espelho, só para avisar na tela, de ApprovalPolicy.HasExternalEffect do backend (RN-S27). O backend decide: ele
// recusa "seguir automaticamente" ao salvar e ao ativar. Quando a etapa não tem permissões próprias valem os padrões
// do tipo de ação (Etapas e cascata): estes tipos escrevem arquivos ou rodam comandos por padrão.
const WRITES_BY_DEFAULT: ActionType[] = ['DataCollection', 'Files', 'Code', 'Planning'];
const COMMANDS_BY_DEFAULT: ActionType[] = ['Code'];

export function stepHasExternalEffect(
  step: Pick<StepDocument, 'actionType' | 'permissions' | 'unrestricted'>,
): boolean {
  if (
    step.unrestricted ||
    step.actionType === 'Email' ||
    step.actionType === 'Http' ||
    step.actionType === 'HttpPolling' ||
    step.actionType === 'HttpCallback'
  )
    return true;

  const permissions = step.permissions;
  if (!permissions) {
    return (
      WRITES_BY_DEFAULT.includes(step.actionType) || COMMANDS_BY_DEFAULT.includes(step.actionType)
    );
  }

  return (
    permissions.writeFiles ||
    permissions.deleteFiles ||
    permissions.pushCode ||
    permissions.allowedCommands.length > 0 ||
    permissions.allowedMcpServers.length > 0
  );
}
