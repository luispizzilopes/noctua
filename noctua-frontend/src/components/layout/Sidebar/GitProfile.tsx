import type { GitProfile as GitProfileData } from '../../../services/instance/instanceService';
import { GitIcon } from './GitIcon';
import { Avatar, Profile, Who } from './GitProfile.styles';

// O perfil de git configurado na máquina (user.name e user.email), só para exibir.
// Sem git conectado (nem nome nem e-mail), não mostra nada.
export function GitProfile({ profile }: { profile: GitProfileData | null }) {
  if (!profile || (!profile.name && !profile.email)) return null;

  return (
    <Profile title={[profile.name, profile.email].filter(Boolean).join(' · ')}>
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
