import {
  Archive,
  ArchiveRestore,
  Copy,
  Download,
  Folder,
  Pause,
  Play,
  RotateCw,
  Trash2,
} from 'lucide-react';
import {
  Button,
  Chip,
  ClickableRow,
  Muted,
  Row,
  StatusChip,
  Table,
  TagChip,
} from '../../../../components/common';
import { automationStatuses } from '../../../../data/automationStatus';
import type { AutomationSummaryResponse } from '../../../../services/automation/automationService';
import { formatDateTime } from '../../../../utils/formatters';
import { AUTOMATIONS_MIME } from '../FolderTree/FolderTree';
import { Checkbox, Description, FolderLabel, Name, Tags } from './AutomationsTable.styles';

export type AutomationAction =
  'activate' | 'pause' | 'resume' | 'unarchive' | 'duplicate' | 'export' | 'archive' | 'delete';

interface AutomationsTableProps {
  automations: AutomationSummaryResponse[];
  destinationName: (automation: AutomationSummaryResponse) => string | null;
  busyId: string | null;
  onOpen: (automation: AutomationSummaryResponse) => void;
  onAction: (action: AutomationAction, automation: AutomationSummaryResponse) => void;
  // Seleção para ações em lote e arrastar para uma pasta (RN-A21). Sem `onToggle` a tabela não mostra caixas.
  selectedIds?: ReadonlySet<string>;
  onToggle?: (id: string) => void;
  onToggleAll?: (checked: boolean) => void;
  tagColor?: (name: string) => string | null;
  // Caminho da pasta de cada automação, quando a lista mostra mais de uma pasta.
  folderPath?: (automation: AutomationSummaryResponse) => string | null;
}

// Ação principal conforme o estado (RN-A05, RN-A07, RN-E07).
function primaryAction(status: AutomationSummaryResponse['status']) {
  switch (status) {
    case 'Draft':
      return { action: 'activate', label: 'Ativar', icon: Play } as const;
    case 'Active':
      return { action: 'pause', label: 'Pausar', icon: Pause } as const;
    case 'Paused':
      return { action: 'resume', label: 'Retomar', icon: Play } as const;
    case 'Suspended':
      return { action: 'resume', label: 'Reativar', icon: RotateCw } as const;
    case 'Archived':
      return { action: 'unarchive', label: 'Desarquivar', icon: ArchiveRestore } as const;
  }
}

export function AutomationsTable({
  automations,
  destinationName,
  busyId,
  onOpen,
  onAction,
  selectedIds,
  onToggle,
  onToggleAll,
  tagColor,
  folderPath,
}: AutomationsTableProps) {
  const selectable = Boolean(onToggle);
  const allSelected = automations.length > 0 && automations.every((a) => selectedIds?.has(a.id));
  return (
    <Table stack>
      <thead>
        <tr>
          {selectable && (
            <th style={{ width: 32 }} data-select-all>
              <Checkbox
                type="checkbox"
                aria-label="Selecionar todas"
                checked={allSelected}
                onChange={(event) => onToggleAll?.(event.target.checked)}
              />
            </th>
          )}
          <th>Automação</th>
          <th>Estado</th>
          <th>Fluxo</th>
          <th>Destino</th>
          <th>Atualizada</th>
          <th aria-label="Ações" />
        </tr>
      </thead>
      <tbody>
        {automations.map((automation) => {
          const status = automationStatuses[automation.status];
          const primary = primaryAction(automation.status);
          const PrimaryIcon = primary.icon;
          const busy = busyId === automation.id;
          const stop = (action: AutomationAction) => (event: React.MouseEvent) => {
            event.stopPropagation();
            onAction(action, automation);
          };
          return (
            <ClickableRow
              key={automation.id}
              onClick={() => onOpen(automation)}
              data-selectable={selectable || undefined}
              draggable={selectable}
              onDragStart={(event) => {
                // Arrastar uma automação marcada leva toda a seleção; uma não marcada vai sozinha.
                const ids = selectedIds?.has(automation.id) ? [...selectedIds] : [automation.id];
                event.dataTransfer.setData(AUTOMATIONS_MIME, JSON.stringify(ids));
                event.dataTransfer.effectAllowed = 'move';
              }}
            >
              {selectable && (
                <td data-select onClick={(event) => event.stopPropagation()}>
                  <Checkbox
                    type="checkbox"
                    aria-label={`Selecionar ${automation.name}`}
                    checked={selectedIds?.has(automation.id) ?? false}
                    onChange={() => onToggle?.(automation.id)}
                  />
                </td>
              )}
              <td>
                <Name>{automation.name}</Name>
                {automation.description && (
                  <Description>
                    <Muted>{automation.description}</Muted>
                  </Description>
                )}
                {folderPath?.(automation) && (
                  <FolderLabel title={`Pasta: ${folderPath(automation)}`}>
                    <Folder size={13} aria-hidden="true" />
                    <span>{folderPath(automation)}</span>
                  </FolderLabel>
                )}
                {automation.tags.length > 0 && (
                  <Tags>
                    {automation.tags.map((tag) => (
                      <TagChip key={tag} name={tag} color={tagColor?.(tag) ?? null} />
                    ))}
                  </Tags>
                )}
              </td>
              <td>
                <Row $gap={6} $wrap>
                  <StatusChip tone={status.tone} label={status.label} />
                  {automation.hasUnrestrictedStep && <Chip tone="err">Sem restrições</Chip>}
                </Row>
              </td>
              <td>
                <Muted>
                  {automation.stepCount} {automation.stepCount === 1 ? 'etapa' : 'etapas'} ·{' '}
                  {automation.triggerCount} {automation.triggerCount === 1 ? 'gatilho' : 'gatilhos'}{' '}
                  · v{automation.currentVersion}
                </Muted>
              </td>
              <td data-label="Destino">{destinationName(automation) ?? <Muted>—</Muted>}</td>
              <td data-label="Atualizada">
                <Muted>{formatDateTime(automation.updatedAtUtc)}</Muted>
              </td>
              <td data-actions>
                <Row $gap={6}>
                  <Button size="sm" disabled={busy} onClick={stop(primary.action)}>
                    <PrimaryIcon size={13} /> {primary.label}
                  </Button>
                  <Button
                    size="sm"
                    aria-label="Duplicar"
                    title="Duplicar"
                    disabled={busy}
                    onClick={stop('duplicate')}
                  >
                    <Copy size={13} />
                  </Button>
                  <Button
                    size="sm"
                    aria-label="Exportar"
                    title="Exportar"
                    disabled={busy}
                    onClick={stop('export')}
                  >
                    <Download size={13} />
                  </Button>
                  {automation.status !== 'Archived' && (
                    <Button
                      size="sm"
                      aria-label="Arquivar"
                      title="Arquivar"
                      disabled={busy}
                      onClick={stop('archive')}
                    >
                      <Archive size={13} />
                    </Button>
                  )}
                  <Button
                    size="sm"
                    variant="danger"
                    aria-label="Excluir"
                    title="Excluir"
                    disabled={busy}
                    onClick={stop('delete')}
                  >
                    <Trash2 size={13} />
                  </Button>
                </Row>
              </td>
            </ClickableRow>
          );
        })}
      </tbody>
    </Table>
  );
}
