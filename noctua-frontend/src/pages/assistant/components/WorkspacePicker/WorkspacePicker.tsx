import { useMemo } from 'react';
import { Select, type SelectOption } from '../../../../components/common';
import type { WorkspaceResponse } from '../../../../services/workspace/workspaceService';
import type { WorkspaceKind } from '../../../../types/automation';

interface WorkspacePickerProps {
  workspaces: WorkspaceResponse[];
  /** Só aparecem espaços deste tipo (um pedido de repositório não lista pastas comuns). Sem isso, todos. */
  expects?: WorkspaceKind;
  /** Caminhos que já estão na conversa e não precisam aparecer de novo. */
  exclude?: string[];
  disabled?: boolean;
  placeholder?: string;
  onPick: (workspace: WorkspaceResponse) => void;
}

// Lista os espaços de trabalho cadastrados para escolher uma pasta sem digitar o caminho. É um menu de ação: nada fica
// "selecionado" aqui, quem recebe o espaço escolhido decide o que fazer com ele.
export function WorkspacePicker({
  workspaces,
  expects,
  exclude = [],
  disabled,
  placeholder = 'Escolher um espaço de trabalho',
  onPick,
}: WorkspacePickerProps) {
  const available = useMemo(
    () =>
      workspaces.filter(
        (workspace) =>
          workspace.available &&
          (!expects || expects === 'Folder' || workspace.kind === expects) &&
          !exclude.includes(workspace.path),
      ),
    [workspaces, expects, exclude],
  );

  const options = useMemo<SelectOption[]>(
    () =>
      available.map((workspace) => ({
        value: workspace.id,
        label: `${workspace.name} · ${workspace.kind === 'Repository' ? 'repositório git' : 'pasta'}`,
      })),
    [available],
  );

  return (
    <Select
      aria-label="Espaço de trabalho"
      options={options}
      value=""
      disabled={disabled || options.length === 0}
      placeholder={options.length === 0 ? 'Nenhum espaço de trabalho disponível' : placeholder}
      onChange={(event) => {
        const picked = available.find((workspace) => workspace.id === event.target.value);
        if (picked) onPick(picked);
      }}
    />
  );
}
