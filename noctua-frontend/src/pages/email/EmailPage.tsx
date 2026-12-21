import { PageHeader, Stack } from '../../components/common';
import { EmailAccountsCard } from './components/EmailAccountsCard/EmailAccountsCard';
import { EmailTemplatesCard } from './components/EmailTemplatesCard/EmailTemplatesCard';
import { Content } from './EmailPage.styles';

export function EmailPage() {
  return (
    <Content>
      <PageHeader
        title="E-mail"
        subtitle="Contas SMTP e modelos que as automações usam para enviar e-mail"
      />
      <Stack $gap={40}>
        <EmailAccountsCard />
        <EmailTemplatesCard />
      </Stack>
    </Content>
  );
}
