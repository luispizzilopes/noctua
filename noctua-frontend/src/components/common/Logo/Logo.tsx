import { OwlMark } from '../OwlMark/OwlMark';
import { Brand } from './Logo.styles';

export function Logo() {
  return (
    <Brand>
      <OwlMark size={28} />
      <b>Noctua</b>
    </Brand>
  );
}
