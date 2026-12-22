import { useState } from 'react';
import { Button, FormError, Input, Modal, Stack, Textarea } from '../../../../components/common';
import type { ResumeEffectKind, ResumePayload, ResumeStepOption } from '../../../../types/run';
import { formatDateTime } from '../../../../utils/formatters';
import { Effects, Section, Variables } from './ResumeDialog.styles';

const EFFECT_LABELS: Record<ResumeEffectKind, string> = {
  'pull-request': 'PR aberto',
  branch: 'Branch criada',
  file: 'Arquivo gerado',
  link: 'Link',
};

interface ResumeDialogProps {
  option: ResumeStepOption;
  stepNames: Record<string, string>;
  variables: { name: string; defaultValue?: string | null }[];
  current: Record<string, string>;
  loading: boolean;
  error: string | null;
  onConfirm: (payload: ResumePayload) => void;
  onClose: () => void;
}

// Reexecutar a partir de uma etapa: o que fica reaproveitado, o que já aconteceu fora do Noctua e os ajustes que valem só
// para a nova execução, sem mexer na automação (RN-E12 a RN-E14).
export function ResumeDialog({
  option,
  stepNames,
  variables,
  current,
  loading,
  error,
  onConfirm,
  onClose,
}: ResumeDialogProps) {
  const initial = Object.fromEntries(
    variables.map((variable) => [
      variable.name,
      current[variable.name] ?? variable.defaultValue ?? '',
    ]),
  );
  const [instruction, setInstruction] = useState('');
  const [values, setValues] = useState<Record<string, string>>(initial);

  const name = (key: string) => stepNames[key] ?? key;
  const changed = Object.entries(values).filter(([key, value]) => value !== initial[key]);
  const movesToBlockStart = option.insideRepeat && option.startStepKey !== option.stepKey;
  const touchesRepository = option.effects.some(
    (effect) => effect.kind === 'pull-request' || effect.kind === 'branch',
  );

  function confirm() {
    onConfirm({
      fromStepKey: option.stepKey,
      instructionOverride: instruction.trim() || undefined,
      variableOverrides: changed.length > 0 ? Object.fromEntries(changed) : undefined,
    });
  }

  return (
    <Modal
      title={`Reexecutar a partir de "${option.stepName}"`}
      wide
      onClose={onClose}
      actions={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" loading={loading} onClick={confirm}>
            Reexecutar daqui
          </Button>
        </>
      }
    >
      <Stack $gap={16}>
        <Section>
          <h4>O que será reaproveitado</h4>
          {option.reusedStepKeys.length === 0 ? (
            <p>Nada: a nova execução recomeça do início.</p>
          ) : (
            <p>
              As saídas de <b>{option.reusedStepKeys.map(name).join(', ')}</b> ficam como estão, sem
              chamar o Claude e sem gastar uso
              {option.reusedOutputsAtUtc
                ? ` (de ${formatDateTime(option.reusedOutputsAtUtc)})`
                : ''}
              . Se algo mudou desde então, elas podem estar desatualizadas.
            </p>
          )}
          {movesToBlockStart && (
            <p>
              <b>{option.stepName}</b> está dentro de uma repetição por item: a nova execução começa
              em <b>{option.startStepName}</b> e repete todos os itens.
            </p>
          )}
        </Section>

        {option.warning && (
          <Section>
            <h4>Atenção</h4>
            <p role="alert">{option.warning}</p>
          </Section>
        )}

        {option.effects.length > 0 && (
          <Section>
            <h4>O que já aconteceu fora do Noctua</h4>
            <Effects>
              {option.effects.map((effect) => (
                <li key={`${effect.stepKey}-${effect.kind}-${effect.value}`}>
                  <span>{effect.stepName} · </span>
                  {EFFECT_LABELS[effect.kind]}: {effect.value}
                </li>
              ))}
            </Effects>
            <p>
              Nada disso é desfeito. Refazer uma etapa de código abre uma branch nova, com sufixo de
              refação, e pode gerar outro PR.
              {touchesRepository &&
                ' O repositório parte da branch base atual, e não do estado da execução original.'}
            </p>
          </Section>
        )}

        <Section>
          <h4>Ajustes só para esta execução</h4>
          <Textarea
            label={`Instrução de "${option.stepName}"`}
            value={instruction}
            onChange={(event) => setInstruction(event.target.value)}
            hint="Em branco, vale a instrução da automação. A automação não é alterada."
          />
          {variables.length > 0 && (
            <Variables>
              {variables.map((variable) => (
                <Input
                  key={variable.name}
                  label={variable.name}
                  value={values[variable.name] ?? ''}
                  onChange={(event) =>
                    setValues((previous) => ({ ...previous, [variable.name]: event.target.value }))
                  }
                />
              ))}
            </Variables>
          )}
        </Section>
        <FormError message={error} />
      </Stack>
    </Modal>
  );
}
