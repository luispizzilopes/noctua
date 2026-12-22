import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import type { LinkDocument } from '../../../../../types/automation';
import { LinkPanel } from './LinkPanel';

function Harness({
  initial,
  targetHasEffect = false,
  onLink,
}: {
  initial: LinkDocument;
  targetHasEffect?: boolean;
  onLink?: (link: LinkDocument) => void;
}) {
  const [link, setLink] = useState(initial);
  return (
    <LinkPanel
      fromName="Pesquisa"
      toName="Plano"
      link={link}
      position={0}
      total={1}
      approvalDeadlineHours={null}
      targetHasEffect={targetHasEffect}
      onChange={(patch) => {
        const next = { ...link, ...patch };
        setLink(next);
        onLink?.(next);
      }}
      onMove={vi.fn()}
      onRemove={vi.fn()}
    />
  );
}

describe('LinkPanel — política de aprovação', () => {
  it('só mostra "Quando o prazo vencer" em ligação que exige aprovação', () => {
    render(<Harness initial={{ to: 'plano' }} />);
    expect(screen.queryByRole('combobox', { name: 'Quando o prazo vencer' })).toBeNull();
  });

  it('escolher "Seguir automaticamente" grava a política na ligação', async () => {
    const onLink = vi.fn();
    render(<Harness initial={{ to: 'plano', requiresApproval: true }} onLink={onLink} />);

    await userEvent.click(screen.getByRole('combobox', { name: 'Quando o prazo vencer' }));
    await userEvent.click(screen.getByRole('option', { name: 'Seguir automaticamente' }));

    expect(onLink).toHaveBeenLastCalledWith(
      expect.objectContaining({ approvalPolicy: { onExpire: 'Continue' } }),
    );
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('avisa quando a etapa de destino tem efeito externo', async () => {
    render(
      <Harness
        initial={{ to: 'plano', requiresApproval: true, approvalPolicy: { onExpire: 'Continue' } }}
        targetHasEffect
      />,
    );

    expect(screen.getByRole('alert').textContent).toContain('não pode seguir sozinha');
  });

  it('a política padrão volta a null para o documento não carregar o que é padrão', async () => {
    const onLink = vi.fn();
    render(
      <Harness
        initial={{ to: 'plano', requiresApproval: true, approvalPolicy: { onExpire: 'Continue' } }}
        onLink={onLink}
      />,
    );

    await userEvent.click(screen.getByRole('combobox', { name: 'Quando o prazo vencer' }));
    await userEvent.click(screen.getByRole('option', { name: 'Expirar a execução (padrão)' }));

    expect(onLink).toHaveBeenLastCalledWith(expect.objectContaining({ approvalPolicy: null }));
  });

  it('limita as prorrogações a 0–10', async () => {
    const onLink = vi.fn();
    render(<Harness initial={{ to: 'plano', requiresApproval: true }} onLink={onLink} />);

    const input = screen.getByLabelText(/Prorrogações permitidas/);
    await userEvent.clear(input);
    await userEvent.type(input, '99');

    expect(onLink).toHaveBeenLastCalledWith(
      expect.objectContaining({ approvalPolicy: { onExpire: 'Expire', maxExtensions: 10 } }),
    );
  });

  it('desligar a aprovação limpa a política', async () => {
    const onLink = vi.fn();
    render(
      <Harness
        initial={{ to: 'plano', requiresApproval: true, approvalPolicy: { onExpire: 'Continue' } }}
        onLink={onLink}
      />,
    );

    await userEvent.click(screen.getByRole('switch', { name: 'Exigir aprovação' }));

    expect(onLink).toHaveBeenLastCalledWith(
      expect.objectContaining({ requiresApproval: false, approvalPolicy: null }),
    );
  });
});
