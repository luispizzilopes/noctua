import { FormGrid, Input, Select } from '../../../../components/common';
import type {
  ImportAction,
  ImportConflict,
} from '../../../../services/portability/portabilityService';

export interface Choice {
  action: ImportAction;
  newName: string;
}

const LABELS: Record<ImportAction, string> = {
  UseExisting: 'Usar o que já existe',
  Copy: 'Criar uma cópia com novo nome',
  Replace: 'Substituir o existente',
};

interface ConflictChoiceProps {
  conflict: ImportConflict;
  choice: Choice;
  onChange: (choice: Choice) => void;
}

// O nome já existe: a pessoa decide entre copiar, substituir ou reaproveitar (RN-A15).
export function ConflictChoice({ conflict, choice, onChange }: ConflictChoiceProps) {
  return (
    <FormGrid>
      <Select
        label={`Já existe "${conflict.existingName}"`}
        value={choice.action}
        onChange={(event) => onChange({ ...choice, action: event.target.value as ImportAction })}
        options={conflict.actions.map((action) => ({ value: action, label: LABELS[action] }))}
      />
      {choice.action === 'Copy' && (
        <Input
          label="Novo nome"
          value={choice.newName}
          onChange={(event) => onChange({ ...choice, newName: event.target.value })}
        />
      )}
    </FormGrid>
  );
}
