import { useState, type FormEvent } from 'react';
import {
  Button,
  FormError,
  FormGrid,
  Input,
  Modal,
  Select,
  Stack,
} from '../../../../components/common';
import type {
  ClaudeEffort,
  ModelProfilePayload,
  ModelProfileResponse,
} from '../../../../services/modelProfile/modelProfileService';

interface ModelProfileFormModalProps {
  profile: ModelProfileResponse | null;
  suggestedModels: string[];
  saving: boolean;
  error: string | null;
  onSave: (payload: ModelProfilePayload) => void;
  onClose: () => void;
}

export const EFFORT_LABELS: Record<ClaudeEffort, string> = {
  Low: 'Baixo',
  Medium: 'Médio',
  High: 'Alto',
  XHigh: 'Muito alto',
  Max: 'Máximo',
};

const EFFORT_OPTIONS = [
  { value: '', label: 'Padrão do modelo' },
  ...Object.entries(EFFORT_LABELS).map(([value, label]) => ({ value, label })),
];

export function ModelProfileFormModal({
  profile,
  suggestedModels,
  saving,
  error,
  onSave,
  onClose,
}: ModelProfileFormModalProps) {
  const [name, setName] = useState(profile?.name ?? '');
  const [model, setModel] = useState(profile?.model ?? '');
  const [effort, setEffort] = useState<ClaudeEffort | ''>(profile?.effort ?? '');
  const [maxTurns, setMaxTurns] = useState(profile ? String(profile.maxTurns) : '');
  const [fallbackModel, setFallbackModel] = useState(profile?.fallbackModel ?? '');

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSave({
      name: name.trim(),
      model: model.trim(),
      provider: null,
      effort: effort || null,
      maxTurns: maxTurns ? Number(maxTurns) : null,
      fallbackModel: fallbackModel.trim() || null,
    });
  }

  return (
    <Modal title={profile ? 'Editar perfil de modelo' : 'Novo perfil de modelo'} onClose={onClose}>
      <form onSubmit={handleSubmit}>
        <Stack $gap={12}>
          <Input label="Nome" value={name} onChange={(e) => setName(e.target.value)} required />
          <datalist id="suggested-models">
            {suggestedModels.map((suggested) => (
              <option key={suggested} value={suggested} />
            ))}
          </datalist>
          <FormGrid>
            <Input
              label="Modelo"
              list="suggested-models"
              value={model}
              onChange={(e) => setModel(e.target.value)}
              hint="Apelidos aceitos pelo Claude Code instalado; também aceita texto livre."
              required
            />
            <Input
              label="Modelo reserva"
              list="suggested-models"
              value={fallbackModel}
              onChange={(e) => setFallbackModel(e.target.value)}
              hint="Usado se o principal estiver indisponível."
            />
          </FormGrid>
          <FormGrid>
            <Select
              label="Esforço"
              value={effort}
              onChange={(e) => setEffort(e.target.value as ClaudeEffort | '')}
              options={EFFORT_OPTIONS}
            />
            <Input
              label="Máximo de turnos"
              type="number"
              min={1}
              value={maxTurns}
              onChange={(e) => setMaxTurns(e.target.value)}
              hint="Em branco usa o padrão."
            />
          </FormGrid>
          <FormError message={error} />
          <Stack $gap={8}>
            <Button
              type="submit"
              variant="primary"
              loading={saving}
              disabled={!name.trim() || !model.trim()}
            >
              Salvar
            </Button>
            <Button onClick={onClose}>Cancelar</Button>
          </Stack>
        </Stack>
      </form>
    </Modal>
  );
}
