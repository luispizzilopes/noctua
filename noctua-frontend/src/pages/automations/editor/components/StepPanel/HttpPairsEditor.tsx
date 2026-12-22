import { Plus, Trash2 } from 'lucide-react';
import { Button, Input, Muted, Stack } from '../../../../../components/common';
import type { HttpPair } from '../../../../../types/automation';
import { PairRow } from './StepHttpForm.styles';
import { SecretPicker, secretReference } from './SecretPicker';

interface HttpPairsEditorProps {
  /** Nome da lista para os rótulos acessíveis ("Header", "Parâmetro"). */
  noun: string;
  pairs: HttpPair[];
  namePlaceholder?: string;
  valuePlaceholder?: string;
  onChange: (pairs: HttpPair[]) => void;
}

// Linhas nome/valor de headers, parâmetros de query e campos de formulário. O valor aceita {variavel}, {etapas.x.campo} e,
// pelo seletor, {segredos.NOME}.
export function HttpPairsEditor({
  noun,
  pairs,
  namePlaceholder,
  valuePlaceholder,
  onChange,
}: HttpPairsEditorProps) {
  const set = (index: number, patch: Partial<HttpPair>) =>
    onChange(pairs.map((pair, i) => (i === index ? { ...pair, ...patch } : pair)));

  return (
    <Stack $gap={8}>
      {pairs.length === 0 && <Muted>Nenhum item. Use “Adicionar” para incluir.</Muted>}
      {pairs.map((pair, index) => (
        <PairRow key={index}>
          <Input
            aria-label={`${noun} ${index + 1}: nome`}
            label={index === 0 ? 'Nome' : undefined}
            value={pair.name}
            placeholder={namePlaceholder}
            onChange={(event) => set(index, { name: event.target.value })}
          />
          <Input
            aria-label={`${noun} ${index + 1}: valor`}
            label={index === 0 ? 'Valor' : undefined}
            value={pair.value}
            placeholder={valuePlaceholder}
            onChange={(event) => set(index, { value: event.target.value })}
          />
          <SecretPicker
            label={`${noun} ${index + 1}: inserir segredo`}
            onPick={(name) => set(index, { value: pair.value + secretReference(name) })}
          />
          <Button
            size="sm"
            variant="danger"
            aria-label={`Remover ${noun.toLowerCase()} ${index + 1}`}
            onClick={() => onChange(pairs.filter((_, i) => i !== index))}
          >
            <Trash2 size={13} />
          </Button>
        </PairRow>
      ))}
      <div>
        <Button size="sm" onClick={() => onChange([...pairs, { name: '', value: '' }])}>
          <Plus size={13} /> Adicionar {noun.toLowerCase()}
        </Button>
      </div>
    </Stack>
  );
}
