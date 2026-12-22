import { Plus, Trash2 } from 'lucide-react';
import {
  Button,
  Card,
  FormGrid,
  Input,
  Muted,
  Select,
  Stack,
  TagPicker,
  Textarea,
} from '../../../../../components/common';
import { useModelProfiles } from '../../../../../hooks/useModelProfiles';
import { useTags } from '../../../../../hooks/useOrganization';
import type { AutomationDocument, VariableDocument } from '../../../../../types/automation';
import { withSettings } from '../../../../../utils/automationDraft';
import { VariableRow } from './GeneralTab.styles';

interface GeneralTabProps {
  draft: AutomationDocument;
  onChange: (patch: Partial<AutomationDocument>) => void;
}

const numberOrNull = (value: string) => (value === '' ? null : Number(value));

export function GeneralTab({ draft, onChange }: GeneralTabProps) {
  const { profiles } = useModelProfiles();
  const { tags: knownTags } = useTags();
  const variables = draft.variables ?? [];
  const settings = draft.settings ?? {};

  const setVariable = (index: number, patch: Partial<VariableDocument>) =>
    onChange({
      variables: variables.map((variable, i) =>
        i === index ? { ...variable, ...patch } : variable,
      ),
    });

  return (
    <Stack>
      <Card title="Identificação">
        <Stack $gap={12}>
          <Input
            label="Nome"
            value={draft.name}
            onChange={(event) => onChange({ name: event.target.value })}
            hint="Único na instância."
            required
          />
          <Textarea
            label="Descrição"
            value={draft.description ?? ''}
            onChange={(event) => onChange({ description: event.target.value || null })}
          />
          <TagPicker
            label="Etiquetas"
            tags={draft.tags ?? []}
            suggestions={knownTags}
            onChange={(tags) => onChange({ tags })}
            hint="Sem diferenciar maiúsculas: uma grafia equivalente reaproveita a etiqueta que já existe (RN-A19)."
          />
          <Select
            label="Perfil de modelo padrão"
            value={draft.modelProfileId ?? ''}
            onChange={(event) => onChange({ modelProfileId: event.target.value || null })}
            options={[
              { value: '', label: 'Perfil padrão da instância' },
              ...profiles.map((profile) => ({
                value: profile.id,
                label: `${profile.name} (${profile.model})`,
              })),
            ]}
          />
        </Stack>
      </Card>

      <Card
        title="Variáveis"
        actions={
          <Button
            size="sm"
            onClick={() => onChange({ variables: [...variables, { name: '', defaultValue: '' }] })}
          >
            <Plus size={14} /> Adicionar
          </Button>
        }
      >
        <Stack $gap={10}>
          <Muted>
            Use <code>{'{nome}'}</code> nas instruções de qualquer etapa; o valor é substituído na
            execução (RN-A03).
          </Muted>
          {variables.length === 0 && <Muted>Nenhuma variável.</Muted>}
          {variables.map((variable, index) => (
            <VariableRow key={index}>
              <Input
                aria-label="Nome da variável"
                placeholder="nome"
                value={variable.name}
                onChange={(event) => setVariable(index, { name: event.target.value })}
              />
              <Input
                aria-label="Valor padrão"
                placeholder="valor padrão"
                value={variable.defaultValue ?? ''}
                onChange={(event) => setVariable(index, { defaultValue: event.target.value })}
              />
              <Input
                aria-label="Descrição da variável"
                placeholder="descrição"
                value={variable.description ?? ''}
                onChange={(event) =>
                  setVariable(index, { description: event.target.value || null })
                }
              />
              <Button
                size="sm"
                variant="danger"
                aria-label="Remover variável"
                onClick={() => onChange({ variables: variables.filter((_, i) => i !== index) })}
              >
                <Trash2 size={14} />
              </Button>
            </VariableRow>
          ))}
        </Stack>
      </Card>

      <Card title="Orçamento e aprovações">
        <FormGrid>
          <Input
            label="Máximo de execuções por dia"
            type="number"
            min={1}
            value={settings.maxRunsPerDay ?? ''}
            onChange={(event) =>
              onChange(withSettings(draft, { maxRunsPerDay: numberOrNull(event.target.value) }))
            }
            hint="Em branco: sem limite (RN-L05)."
          />
          <Input
            label="Custo máximo por mês (US$)"
            type="number"
            min={0}
            step="0.01"
            value={settings.maxCostPerMonth ?? ''}
            onChange={(event) =>
              onChange(withSettings(draft, { maxCostPerMonth: numberOrNull(event.target.value) }))
            }
            hint="Em branco: sem limite."
          />
          <Input
            label="Prazo de aprovação (h)"
            type="number"
            min={1}
            value={settings.approvalDeadlineHours ?? ''}
            onChange={(event) =>
              onChange(
                withSettings(draft, { approvalDeadlineHours: numberOrNull(event.target.value) }),
              )
            }
            hint="Em branco: o padrão da instância."
          />
        </FormGrid>
      </Card>
    </Stack>
  );
}
