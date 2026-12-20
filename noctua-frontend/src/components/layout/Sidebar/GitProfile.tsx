import type { GitProfile as GitProfileData } from '../../../services/instance/instanceService';
import { GitIcon } from './GitIcon';
import { Avatar, Mini, Profile, Who } from './GitProfile.styles';

// O perfil de git configurado na máquina (user.name e user.email), só para exibir.
// Sem git conectado (nem nome nem e-mail), não mostra nada.
export function GitProfile({
  profile,
  compact = false,
}: {
  profile: GitProfileData | null;
  compact?: boolean;
}) {
  if (!profile || (!profile.name && !profile.email)) return null;

  const title = [profile.name, profile.email].filter(Boolean).join(' · ');
  // Barra recolhida: só o ícone, com o nome e o e-mail no tooltip.
  if (compact)
    return (
      <Mini title={title} role="img" aria-label={`Perfil do git: ${title}`}>
        <Avatar aria-hidden="true">
          <GitIcon size={16} />
        </Avatar>
      </Mini>
    );

  return (
    <Profile title={title}>
      <Avatar aria-hidden="true">
        <GitIcon size={16} />
      </Avatar>
      <Who>
        <strong>{profile.name ?? profile.email}</strong>
        {profile.name && profile.email && <span>{profile.email}</span>}
      </Who>
    </Profile>
  );
}
