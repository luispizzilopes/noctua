import { Folder, GitBranch, X } from 'lucide-react';
import { FormError } from '../../../../components/common';
import type { PathFacts } from '../../../../services/assistant/assistantService';
import type { WorkspaceResponse } from '../../../../services/workspace/workspaceService';
import { WorkspacePicker } from '../WorkspacePicker/WorkspacePicker';
import { Attached, Bar, Picker, Remove } from './AttachedWorkspaces.styles';

interface AttachedWorkspacesProps {
  workspaces: WorkspaceResponse[];
  attached: PathFacts[];
  disabled: boolean;
  error: string | null;
  onAttach: (workspace: WorkspaceResponse) => void;
  onRemove: (key: string) => void;
}

// Pastas dos espaços de trabalho anexadas à conversa: seguem com todas as mensagens, e o Claude as usa ao montar ou
// editar a automação em vez de perguntar o caminho.
export function AttachedWorkspaces({
  workspaces,
  attached,
  disabled,
  error,
  onAttach,
  onRemove,
}: AttachedWorkspacesProps) {
  return (
    <>
      <Bar>
        {attached.map((facts) => (
          <Attached key={facts.key} title={facts.path}>
            {facts.kind === 'Repository' ? <GitBranch size={14} /> : <Folder size={14} />}
            <span>{facts.name}</span>
            <Remove
              type="button"
              aria-label={`Remover ${facts.name} da conversa`}
              disabled={disabled}
              onClick={() => onRemove(facts.key)}
            >
              <X size={14} />
            </Remove>
          </Attached>
        ))}
        <Picker>
          <WorkspacePicker
            workspaces={workspaces}
            exclude={attached.map((facts) => facts.path)}
            disabled={disabled}
            placeholder="Anexar pasta de um espaço de trabalho"
            onPick={onAttach}
          />
        </Picker>
      </Bar>
      <FormError message={error} />
    </>
  );
}
