import type { GitProfile as GitProfileData } from '../../../services/instance/instanceService';
import { Avatar, Profile, Who } from './GitProfile.styles';

export function initials(name: string | null, email: string | null): string {
  // Sem nome, as iniciais vêm da parte do e-mail antes do @.
  const source = (name ?? email?.split('@')[0] ?? '').trim();
  if (!source) return '?';
  const parts = source.split(/[\s@._-]+/).filter(Boolean);
  const letters = parts.length > 1 ? parts[0][0] + parts[parts.length - 1][0] : source.slice(0, 2);
  return letters.toUpperCase();
}

// O perfil de git configurado na máquina (user.name e user.email), só para exibir.
export function GitProfile({ profile }: { profile: GitProfileData | null }) {
  if (!profile || (!profile.name && !profile.email)) {
    return (
      <Profile title='Defina com: git config --global user.name "Seu Nome"'>
        <Avatar aria-hidden="true">?</Avatar>
        <Who>
          <strong>Git sem perfil</strong>
          <span>user.name não configurado</span>
        </Who>
      </Profile>
    );
  }

  return (
    <Profile title={[profile.name, profile.email].filter(Boolean).join(' · ')}>
      <Avatar aria-hidden="true">{initials(profile.name, profile.email)}</Avatar>
      <Who>
        <strong>{profile.name ?? profile.email}</strong>
        {profile.name && profile.email && <span>{profile.email}</span>}
      </Who>
    </Profile>
  );
}
