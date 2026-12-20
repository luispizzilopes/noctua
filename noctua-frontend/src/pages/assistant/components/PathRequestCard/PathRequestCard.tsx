import { useState, type FormEvent } from 'react';
import { Button, Card, FormError, Input, Muted, Row, Stack } from '../../../../components/common';
import { useOperatingSystem } from '../../../../contexts/InstanceContext';
import type { PathFacts, PathNeed } from '../../../../services/assistant/assistantService';
import type { WorkspaceResponse } from '../../../../services/workspace/workspaceService';
import { pathExample } from '../../../../utils/pathExample';
import { WorkspacePicker } from '../WorkspacePicker/WorkspacePicker';

interface PathRequestCardProps {
  need: PathNeed;
  workspaces: WorkspaceResponse[];
  facts: PathFacts | undefined;
  disabled: boolean;
  onValidate: (need: PathNeed, path: string) => Promise<{ facts?: PathFacts; error?: string }>;
}

export function describeFacts(facts: PathFacts): string {
  const kind = facts.kind === 'Repository' ? 'repositório git' : 'pasta';
  const branch = facts.defaultBranch ? ` · branch ${facts.defaultBranch}` : '';
  return `${kind}${branch}`;
}

// O Claude pediu um caminho: o Noctua valida (existe, tipo, não é pasta sensível) e só os fatos voltam ao Claude.
export function PathRequestCard({
  need,
  workspaces,
  facts,
  disabled,
  onValidate,
}: PathRequestCardProps) {
  const operatingSystem = useOperatingSystem();
  const [path, setPath] = useState('');
  const [checking, setChecking] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function check(value: string) {
    setChecking(true);
    setError(null);
    const result = await onValidate(need, value);
    setChecking(false);
    if (result.error) setError(result.error);
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (path.trim()) void check(path);
  }

  return (
    <Card title={need.label}>
      {facts ? (
        <Stack $gap={4}>
          <code>{facts.path}</code>
          <Muted>
            {describeFacts(facts)}
            {facts.projectFiles.length > 0 ? ` · ${facts.projectFiles.join(', ')}` : ''}
          </Muted>
        </Stack>
      ) : (
        <form onSubmit={handleSubmit}>
          <Stack $gap={12}>
            {workspaces.length > 0 && (
              <>
                <WorkspacePicker
                  workspaces={workspaces}
                  expects={need.expects}
                  disabled={disabled || checking}
                  onPick={(workspace) => void check(workspace.path)}
                />
                <Muted>ou informe outro caminho:</Muted>
              </>
            )}
            <Input
              label={
                need.expects === 'Repository' ? 'Caminho do repositório git' : 'Caminho da pasta'
              }
              placeholder={pathExample(operatingSystem)}
              value={path}
              disabled={disabled}
              onChange={(event) => setPath(event.target.value)}
              hint="Só tipo, nome e branch são enviados ao Claude; o conteúdo da pasta não é lido."
            />
            <FormError message={error} />
            <Row>
              <Button
                type="submit"
                variant="primary"
                loading={checking}
                disabled={disabled || !path.trim()}
              >
                Validar e usar
              </Button>
            </Row>
          </Stack>
        </form>
      )}
    </Card>
  );
}
