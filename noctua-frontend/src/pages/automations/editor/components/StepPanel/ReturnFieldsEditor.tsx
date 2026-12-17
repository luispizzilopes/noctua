import { Plus, Trash2 } from 'lucide-react';
import { Button, Input, Muted, Row, Select, Stack } from '../../../../../components/common';
import type { ReturnField, ReturnFieldType } from '../../../../../types/automation';
import { FieldCard, FieldGrid, FieldHead, FieldWide } from './StepPanel.styles';

const TYPE_OPTIONS: { value: ReturnFieldType; label: string }[] = [
  { value: 'Text', label: 'Texto' },
  { value: 'Number', label: 'Número' },
  { value: 'Boolean', label: 'Sim/Não' },
  { value: 'TextList', label: 'Lista de textos' },
  { value: 'ObjectList', label: 'Lista de objetos' },
];

interface ReturnFieldsEditorProps {
  fields: ReturnField[] | null | undefined;
  onChange: (fields: ReturnField[] | null) => void;
}

// Campos que a etapa devolve além do retorno padrão (RN-S12, RN-S13); o Claude é pedido nesse formato.
export function ReturnFieldsEditor({ fields, onChange }: ReturnFieldsEditorProps) {
  const list = fields ?? [];
  const set = (index: number, patch: Partial<ReturnField>) =>
    onChange(list.map((field, i) => (i === index ? { ...field, ...patch } : field)));

  return (
    <Stack $gap={10}>
      <Muted>
        Os campos ficam disponíveis para as etapas seguintes (<code>{'{etapas.chave.campo}'}</code>
        ), condições e repetição por item. Retorno fora do formato gera nova tentativa.
      </Muted>
      {fields === null || fields === undefined ? (
        <Muted>Usando o retorno esperado do tipo de ação.</Muted>
      ) : (
        list.map((field, index) => (
          <FieldCard key={index}>
            <FieldHead>
              <span>Campo {index + 1}</span>
              <Button
                size="sm"
                variant="danger"
                aria-label="Remover campo"
                onClick={() => onChange(list.filter((_, i) => i !== index))}
              >
                <Trash2 size={13} />
              </Button>
            </FieldHead>
            <FieldGrid>
              <Input
                label="Nome"
                placeholder="nome"
                value={field.name}
                onChange={(e) => set(index, { name: e.target.value })}
              />
              <Select
                label="Tipo"
                value={field.type}
                onChange={(e) => set(index, { type: e.target.value as ReturnFieldType })}
                options={TYPE_OPTIONS}
              />
              {field.type === 'Number' && (
                <>
                  <Input
                    label="Mínimo"
                    type="number"
                    value={field.min ?? ''}
                    onChange={(e) =>
                      set(index, { min: e.target.value === '' ? null : Number(e.target.value) })
                    }
                  />
                  <Input
                    label="Máximo"
                    type="number"
                    value={field.max ?? ''}
                    onChange={(e) =>
                      set(index, { max: e.target.value === '' ? null : Number(e.target.value) })
                    }
                  />
                </>
              )}
              <FieldWide>
                <Input
                  label="Descrição"
                  placeholder="O que este campo contém"
                  value={field.description ?? ''}
                  onChange={(e) => set(index, { description: e.target.value || null })}
                />
              </FieldWide>
            </FieldGrid>
          </FieldCard>
        ))
      )}
      <Row $wrap $gap={8}>
        <Button size="sm" onClick={() => onChange([...list, { name: '', type: 'Text' }])}>
          <Plus size={13} /> Adicionar campo
        </Button>
        {fields !== null && fields !== undefined && (
          <Button size="sm" onClick={() => onChange(null)}>
            Voltar ao padrão do tipo
          </Button>
        )}
      </Row>
    </Stack>
  );
}
