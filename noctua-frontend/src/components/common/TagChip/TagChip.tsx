import { Chip } from '../Chip/Chip';
import { ColorDot } from './TagChip.styles';

interface TagChipProps {
  name: string;
  // #RRGGBB cadastrado na etiqueta; sem cor, só o texto.
  color?: string | null;
}

export function TagChip({ name, color }: TagChipProps) {
  return (
    <Chip>
      {color && <ColorDot $color={color} aria-hidden />}
      {name}
    </Chip>
  );
}
