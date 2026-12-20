import { OwlMark } from '../OwlMark/OwlMark';
import { Brand } from './Logo.styles';

// iconOnly: só a coruja (barra lateral recolhida); o nome continua para leitores de tela.
export function Logo({ iconOnly = false }: { iconOnly?: boolean }) {
  return (
    <Brand>
      <OwlMark size={28} />
      {iconOnly ? <b className="sr-only">Noctua</b> : <b>Noctua</b>}
    </Brand>
  );
}
