import { useState, type FormEvent } from 'react';
import { Button, Card, FormError, Input, Muted, Row, Stack } from '../../../../components/common';
import { useOperatingSystem } from '../../../../contexts/InstanceContext';
import type { PathFacts, PathNeed } from '../../../../services/assistant/assistantService';
import { pathExample } from '../../../../utils/pathExample';

interface PathRequestCardProps {
  need: PathNeed;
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
export function PathRequestCard({ need, facts, disabled, onValidate }: PathRequestCardProps) {
  const operatingSystem = useOperatingSystem();
  const [path, setPath] = useState('');
  const [checking, setChecking] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (!path.trim()) return;
    setChecking(true);
    setError(null);
    const result = await onValidate(need, path);
    setChecking(false);
    if (result.error) setError(result.error);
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
