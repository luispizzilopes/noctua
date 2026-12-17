import { useState } from 'react';
import { Button, FormError, Row, Select, Stack, useToast } from '../../../../../components/common';
import { useResolvePendency } from '../../../../../hooks/useAutomation';
import { useWorkspaces } from '../../../../../hooks/useWorkspaces';
import type {
  AutomationResponse,
  PendencyResponse,
} from '../../../../../services/automation/automationService';
import { Banner } from './PendenciesBanner.styles';

interface PendenciesBannerProps {
  automation: AutomationResponse;
  onResolved: (automation: AutomationResponse) => void;
}

// Pendências deixadas pela importação (espaço de trabalho e segredo); bloqueiam a ativação (RN-A13, RN-A14).
export function PendenciesBanner({ automation, onResolved }: PendenciesBannerProps) {
  const { workspaces } = useWorkspaces();
  const resolve = useResolvePendency();
  const toast = useToast();
  const [chosen, setChosen] = useState<Record<string, string>>({});

  async function handleResolve(pendency: PendencyResponse) {
    const updated = await resolve.execute(
      automation.id,
      pendency.id,
      pendency.kind === 'Workspace' ? chosen[pendency.id] || null : null,
    );
    if (updated) {
      toast.show('Pendência resolvida.', 'success');
      onResolved(updated);
    }
  }

  if (automation.pendencies.length === 0) return null;

  return (
    <Banner>
      <strong>Pendências da importação</strong>
      <Stack $gap={8}>
        {automation.pendencies.map((pendency) => (
          <Row key={pendency.id} $wrap>
            {pendency.kind === 'Workspace' ? (
              <>
                <span>
                  Espaço de trabalho <code>{pendency.key}</code> (etapas:{' '}
                  {pendency.steps.join(', ')})
                </span>
                <Select
                  aria-label={`Espaço para ${pendency.key}`}
                  value={chosen[pendency.id] ?? ''}
                  onChange={(event) => setChosen({ ...chosen, [pendency.id]: event.target.value })}
                  options={[
                    { value: '', label: 'Escolha um espaço cadastrado…' },
                    ...workspaces
                      .filter((w) => !pendency.expects || w.kind === pendency.expects)
                      .map((w) => ({ value: w.id, label: w.name })),
                  ]}
                />
                <Button
                  size="sm"
                  disabled={!chosen[pendency.id]}
                  loading={resolve.loading}
                  onClick={() => handleResolve(pendency)}
                >
                  Usar este
                </Button>
              </>
            ) : (
              <>
                <span>
                  Segredo <code>{pendency.key}</code>: cadastre-o em Configurações e confirme.
                </span>
                <Button size="sm" loading={resolve.loading} onClick={() => handleResolve(pendency)}>
                  Já cadastrei
                </Button>
              </>
            )}
          </Row>
        ))}
        <FormError message={resolve.error} />
      </Stack>
    </Banner>
  );
}
