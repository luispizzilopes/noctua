import { useState } from 'react';
import {
  Button,
  EmptyState,
  FormError,
  Input,
  Loading,
  Modal,
  Muted,
  Stack,
} from '../../../../components/common';
import { useAutomationTemplates } from '../../../../hooks/useAutomations';
import type { AutomationTemplateResponse } from '../../../../services/automation/automationService';
import { TemplateCard, TemplateGrid } from './TemplatePickerModal.styles';

interface TemplatePickerModalProps {
  creating: boolean;
  error: string | null;
  onPick: (template: AutomationTemplateResponse, name: string | undefined) => void;
  onClose: () => void;
}

export function TemplatePickerModal({
  creating,
  error,
  onPick,
  onClose,
}: TemplatePickerModalProps) {
  const { templates, loading, error: loadError } = useAutomationTemplates();
  const [selected, setSelected] = useState<AutomationTemplateResponse | null>(null);
  const [name, setName] = useState('');

  return (
    <Modal
      title="Criar a partir de um modelo"
      onClose={onClose}
      wide
      actions={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button
            variant="primary"
            loading={creating}
            disabled={!selected}
            onClick={() => selected && onPick(selected, name.trim() || undefined)}
          >
            Criar automação
          </Button>
        </>
      }
    >
      <Stack $gap={12}>
        {loading && <Loading />}
        <FormError message={loadError} />
        {!loading && templates.length === 0 && <EmptyState title="Nenhum modelo disponível" />}
        <TemplateGrid>
          {templates.map((template) => (
            <TemplateCard
              key={template.key}
              type="button"
              $selected={selected?.key === template.key}
              onClick={() => {
                setSelected(template);
                setName('');
              }}
            >
              <strong>{template.name}</strong>
              <Muted>{template.description}</Muted>
              <Muted>
                {template.stepCount} {template.stepCount === 1 ? 'etapa' : 'etapas'}
              </Muted>
            </TemplateCard>
          ))}
        </TemplateGrid>
        {selected && (
          <Input
            label="Nome da automação"
            placeholder={selected.name}
            value={name}
            onChange={(event) => setName(event.target.value)}
            hint="Em branco usa o nome do modelo."
          />
        )}
        <FormError message={error} />
      </Stack>
    </Modal>
  );
}
