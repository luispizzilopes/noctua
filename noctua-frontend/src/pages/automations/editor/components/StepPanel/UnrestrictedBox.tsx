import { useState } from 'react';
import { Button, Input, Muted, Row, Stack } from '../../../../../components/common';
import type { StepDocument } from '../../../../../types/automation';
import { DangerBox } from './StepPanel.styles';

interface UnrestrictedBoxProps {
  step: StepDocument;
  onChange: (patch: Partial<StepDocument>) => void;
}

// Modo "sem restrições" (RN-P04): o Claude passa a rodar sem pedir permissão. Exige confirmação dupla.
export function UnrestrictedBox({ step, onChange }: UnrestrictedBoxProps) {
  const [understood, setUnderstood] = useState(false);
  const [typed, setTyped] = useState('');
  const enabled = step.unrestricted ?? false;
  const matches = typed.trim() === step.name.trim() && step.name.trim() !== '';

  if (enabled) {
    return (
      <DangerBox>
        <strong>Modo "sem restrições" ligado</strong>
        <span>Esta etapa pode fazer qualquer coisa na sua máquina, sem pedir permissão.</span>
        <div>
          <Button
            size="sm"
            onClick={() => onChange({ unrestricted: false, unrestrictedConfirmation: null })}
          >
            Desligar
          </Button>
        </div>
      </DangerBox>
    );
  }

  return (
    <DangerBox>
      <strong>Modo "sem restrições"</strong>
      <Muted>
        Roda a etapa sem as permissões acima, com acesso total à sua máquina. Use só em automações
        em que você confia por completo.
      </Muted>
      <Stack $gap={8}>
        <Row>
          <input
            id={`unrestricted-${step.key}`}
            type="checkbox"
            checked={understood}
            onChange={(event) => setUnderstood(event.target.checked)}
          />
          <label htmlFor={`unrestricted-${step.key}`}>Entendo os riscos</label>
        </Row>
        <Input
          label={`Digite o nome da etapa ("${step.name}") para confirmar`}
          value={typed}
          onChange={(event) => setTyped(event.target.value)}
        />
        <div>
          <Button
            size="sm"
            variant="danger"
            disabled={!understood || !matches}
            onClick={() =>
              onChange({
                unrestricted: true,
                unrestrictedConfirmation: { confirmed: true, stepName: typed.trim() },
              })
            }
          >
            Ligar modo sem restrições
          </Button>
        </div>
      </Stack>
    </DangerBox>
  );
}
