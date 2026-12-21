import { type ReactNode } from 'react';
import type { LucideIcon } from 'lucide-react';
import { Actions, Badges, Box, Facts, Head, IconTile, Titles } from './ItemCard.styles';

interface ItemCardProps {
  icon: LucideIcon;
  title: string;
  // Dado principal em mono (caminho, e-mail, modelo…).
  subtitle?: string;
  description?: string;
  badges?: ReactNode;
  // Pares rótulo/valor curtos.
  facts?: { label: string; value: ReactNode }[];
  actions?: ReactNode;
  // Item em destaque (ex.: o perfil padrão): borda e ícone no âmbar.
  highlight?: boolean;
  // Item com problema: borda de erro.
  alert?: boolean;
  mono?: boolean;
}

export function ItemCard({
  icon: Icon,
  title,
  subtitle,
  description,
  badges,
  facts,
  actions,
  highlight = false,
  alert = false,
  mono = false,
}: ItemCardProps) {
  return (
    <Box $highlight={highlight} $alert={alert}>
      <Head>
        <IconTile $highlight={highlight} aria-hidden>
          <Icon size={18} />
        </IconTile>
        <Titles $mono={mono}>
          <h4>{title}</h4>
          {subtitle && <p title={subtitle}>{subtitle}</p>}
        </Titles>
      </Head>
      {description && <small>{description}</small>}
      {badges && <Badges>{badges}</Badges>}
      {facts && facts.length > 0 && (
        <Facts>
          {facts.map((fact) => (
            <div key={fact.label}>
              <dt>{fact.label}</dt>
              <dd>{fact.value}</dd>
            </div>
          ))}
        </Facts>
      )}
      {actions && <Actions>{actions}</Actions>}
    </Box>
  );
}
