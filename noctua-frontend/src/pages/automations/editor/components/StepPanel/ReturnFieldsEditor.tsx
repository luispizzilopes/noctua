import { Plus, Trash2 } from 'lucide-react';
import { Button, Input, Muted, Select, Stack } from '../../../../../components/common';
import type { ReturnField, ReturnFieldType } from '../../../../../types/automation';
import { FieldRow } from './StepPanel.styles';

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
          <FieldRow key={index}>
            <Input
              aria-label="Nome do campo"
              placeholder="nome"
              value={field.name}
              onChange={(e) => set(index, { name: e.target.value })}
            />
            <Select
              aria-label="Tipo do campo"
              value={field.type}
              onChange={(e) => set(index, { type: e.target.value as ReturnFieldType })}
              options={TYPE_OPTIONS}
            />
            {field.type === 'Number' && (
              <>
                <Input
                  aria-label="Mínimo"
                  type="number"
                  placeholder="mín."
                  value={field.min ?? ''}
                  onChange={(e) =>
                    set(index, { min: e.target.value === '' ? null : Number(e.target.value) })
                  }
                />
                <Input
                  aria-label="Máximo"
                  type="number"
                  placeholder="máx."
                  value={field.max ?? ''}
                  onChange={(e) =>
                    set(index, { max: e.target.value === '' ? null : Number(e.target.value) })
                  }
                />
              </>
            )}
            <Input
              aria-label="Descrição do campo"
              placeholder="descrição"
              value={field.description ?? ''}
              onChange={(e) => set(index, { description: e.target.value || null })}
            />
            <Button
              size="sm"
              variant="danger"
              aria-label="Remover campo"
              onClick={() => onChange(list.filter((_, i) => i !== index))}
            >
              <Trash2 size={13} />
            </Button>
          </FieldRow>
        ))
      )}
      <div>
        <Button size="sm" onClick={() => onChange([...list, { name: '', type: 'Text' }])}>
          <Plus size={13} /> Adicionar campo
        </Button>
        {fields !== null && fields !== undefined && (
          <Button size="sm" onClick={() => onChange(null)}>
            Voltar ao padrão do tipo
          </Button>
        )}
      </div>
    </Stack>
  );
}
