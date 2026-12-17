import { PageHeader } from '../../components/common';
import { WorkspacesCard } from './components/WorkspacesCard/WorkspacesCard';
import { Content } from './WorkspacesPage.styles';

export function WorkspacesPage() {
  return (
    <Content>
      <PageHeader
        title="Espaços de trabalho"
        subtitle="Pastas do seu computador em que as automações podem trabalhar"
      />
      <WorkspacesCard />
    </Content>
  );
}
