import type { TimelineView } from '../../../../hooks/useTimelineView';
import { Group, Option } from './TimelineViewSwitch.styles';

const OPTIONS: { id: TimelineView; label: string }[] = [
  { id: 'detailed', label: 'Detalhada' },
  { id: 'simple', label: 'Simplificada' },
];

interface TimelineViewSwitchProps {
  value: TimelineView;
  onChange: (view: TimelineView) => void;
}

export function TimelineViewSwitch({ value, onChange }: TimelineViewSwitchProps) {
  return (
    <Group role="group" aria-label="Versão da linha do tempo">
      {OPTIONS.map((option) => (
        <Option
          key={option.id}
          type="button"
          $active={option.id === value}
          aria-pressed={option.id === value}
          onClick={() => onChange(option.id)}
        >
          {option.label}
        </Option>
      ))}
    </Group>
  );
}
