import { useState } from 'react';
import { FolderInput, Pause, Play, Tag, Tags, X } from 'lucide-react';
import { Button, Input, Select } from '../../../../components/common';
import type { BulkAction } from '../../../../services/organization/organizationService';
import { Bar, Divider, Group, Summary } from './BulkBar.styles';

export interface BulkFolderOption {
  id: string;
  label: string;
}

interface BulkBarProps {
  title: string;
  subtitle?: string;
  folders: BulkFolderOption[];
  tagNames: string[];
  busy: boolean;
  // Só na seleção explícita: limpar a seleção.
  onClear?: () => void;
  onRequest: (action: BulkAction) => void;
}

const ROOT = '__root__';

// Ações em lote (RN-A21) sobre uma seleção, uma pasta ou uma etiqueta; quem a usa pede a confirmação e executa.
export function BulkBar({
  title,
  subtitle,
  folders,
  tagNames,
  busy,
  onClear,
  onRequest,
}: BulkBarProps) {
  const [destination, setDestination] = useState('');
  const [tag, setTag] = useState('');

  return (
    <Bar role="toolbar" aria-label="Ações em lote">
      <Summary>
        <strong>{title}</strong>
        {subtitle && <small>{subtitle}</small>}
      </Summary>
      <Group>
        <Button size="sm" disabled={busy} onClick={() => onRequest({ kind: 'Activate' })}>
          <Play size={13} /> Ativar
        </Button>
        <Button size="sm" disabled={busy} onClick={() => onRequest({ kind: 'Pause' })}>
          <Pause size={13} /> Pausar
        </Button>
      </Group>
      <Divider />
      <Group>
        <Select
          aria-label="Mover para a pasta"
          value={destination}
          placeholder="Mover para…"
          onChange={(event) => setDestination(event.target.value)}
          options={[{ value: ROOT, label: 'Sem pasta (raiz)' }].concat(
            folders.map((folder) => ({ value: folder.id, label: folder.label })),
          )}
        />
        <Button
          size="sm"
          disabled={busy || !destination}
          onClick={() =>
            onRequest({ kind: 'Move', folderId: destination === ROOT ? null : destination })
          }
        >
          <FolderInput size={13} /> Mover
        </Button>
      </Group>
      <Divider />
      <Group>
        <Input
          aria-label="Etiqueta"
          placeholder="Etiqueta"
          list="bulk-tag-names"
          value={tag}
          maxLength={30}
          onChange={(event) => setTag(event.target.value)}
        />
        <datalist id="bulk-tag-names">
          {tagNames.map((name) => (
            <option key={name} value={name} />
          ))}
        </datalist>
        <Button
          size="sm"
          disabled={busy || !tag.trim()}
          onClick={() => onRequest({ kind: 'AddTag', tag: tag.trim() })}
        >
          <Tag size={13} /> Adicionar
        </Button>
        <Button
          size="sm"
          disabled={busy || !tag.trim()}
          onClick={() => onRequest({ kind: 'RemoveTag', tag: tag.trim() })}
        >
          <Tags size={13} /> Remover
        </Button>
      </Group>
      {onClear && (
        <Button size="sm" aria-label="Limpar seleção" title="Limpar seleção" onClick={onClear}>
          <X size={13} />
        </Button>
      )}
    </Bar>
  );
}
