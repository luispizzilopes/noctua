import { PageHeader, Stack } from '../../components/common';
import { ClaudeAccessCard } from './components/ClaudeAccessCard/ClaudeAccessCard';
import { InstanceCard } from './components/InstanceCard/InstanceCard';
import { LimitsCard } from './components/LimitsCard/LimitsCard';
import { SecretsCard } from './components/SecretsCard/SecretsCard';
import { WorkspacesCard } from './components/WorkspacesCard/WorkspacesCard';
import { Content } from './SettingsPage.styles';

export function SettingsPage() {
  return (
    <Content>
      <PageHeader
        title="Configurações"
        subtitle="Acesso ao Claude, pastas de trabalho, segredos e limites da instância."
      />
      <Stack>
        <ClaudeAccessCard />
        <WorkspacesCard />
        <SecretsCard />
        <LimitsCard />
        <InstanceCard />
      </Stack>
    </Content>
  );
}
