import { PageHeader } from '../../components/common';
import { SecretsCard } from './components/SecretsCard/SecretsCard';
import { Content } from './SecretsPage.styles';

export function SecretsPage() {
  return (
    <Content>
      <PageHeader
        title="Cofre de segredos"
        subtitle="Valores sensíveis que as automações usam sem expô-los no prompt"
      />
      <SecretsCard />
    </Content>
  );
}
