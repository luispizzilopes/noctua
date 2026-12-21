import { type ReactNode } from 'react';
import { ArrowRight, Plus } from 'lucide-react';
import { Arrow, Body, Box, Create, Foot, Head } from './OverviewCard.styles';

interface OverviewCardProps {
  title: string;
  subtitle?: string;
  /** O que fica à esquerda do título (um anel de progresso, um ícone). */
  leading?: ReactNode;
  /** A prévia do conteúdo da coleção. */
  children?: ReactNode;
  /** Linha pequena no pé do cartão (ex.: quando foi atualizado). */
  footer?: string;
  onOpen: () => void;
}

// Cartão de uma coleção na tela que lista todas: a prévia do que há dentro e o cartão inteiro abre a coleção.
export function OverviewCard({
  title,
  subtitle,
  leading,
  children,
  footer,
  onOpen,
}: OverviewCardProps) {
  return (
    <Box onClick={onOpen}>
      <Head>
        {leading}
        <div>
          <h3>
            <button
              type="button"
              onClick={(event) => {
                event.stopPropagation();
                onOpen();
              }}
            >
              {title}
            </button>
          </h3>
          {subtitle && <p>{subtitle}</p>}
        </div>
        <Arrow aria-hidden>
          <ArrowRight size={16} />
        </Arrow>
      </Head>
      {children && <Body>{children}</Body>}
      {footer && <Foot>{footer}</Foot>}
    </Box>
  );
}

// Último cartão da grade: o jeito mais evidente de criar uma coleção nova.
export function CreateTile({ label, onClick }: { label: string; onClick: () => void }) {
  return (
    <Create type="button" onClick={onClick}>
      <Plus size={18} aria-hidden /> {label}
    </Create>
  );
}
