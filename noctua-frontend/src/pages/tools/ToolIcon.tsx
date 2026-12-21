import { Braces, type LucideIcon } from 'lucide-react';
import { getToolBrand, type ToolBrand } from './toolIcons';
import { IconTile } from './ToolsPage.styles';

interface BrandTileProps {
  brand: ToolBrand | null;
  fallback?: LucideIcon;
  muted?: boolean;
}

// Quadrado com o logo da marca (ou um ícone genérico quando não há logo).
export function BrandTile({ brand, fallback: Fallback = Braces, muted }: BrandTileProps) {
  return (
    <IconTile $color={brand?.color ?? null} $muted={muted} aria-hidden>
      {brand ? (
        <svg viewBox="0 0 24 24" width="22" height="22" fill="currentColor">
          <path d={brand.path} />
        </svg>
      ) : (
        <Fallback size={20} />
      )}
    </IconTile>
  );
}

export function ToolIcon({ id, muted }: { id: string; muted?: boolean }) {
  return <BrandTile brand={getToolBrand(id)} muted={muted} />;
}
