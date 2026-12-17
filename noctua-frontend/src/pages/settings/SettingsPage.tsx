import { PageHeader, Stack } from '../../components/common';
import { ClaudeAccessCard } from './components/ClaudeAccessCard/ClaudeAccessCard';
import { InstanceCard } from './components/InstanceCard/InstanceCard';
import { LimitsCard } from './components/LimitsCard/LimitsCard';
import { Content } from './SettingsPage.styles';

export function SettingsPage() {
  return (
    <Content>
      <PageHeader title="Configurações" subtitle="Acesso ao Claude e limites da instância" />
      <Stack>
        <ClaudeAccessCard />
        <LimitsCard />
        <InstanceCard />
      </Stack>
    </Content>
  );
}
