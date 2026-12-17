import { useState, type FormEvent } from 'react';
import { Button, FormError, Input, Modal, Muted, Stack } from '../../../../components/common';
import type { EmailAccountResponse } from '../../../../services/email/emailService';

interface EmailAccountTestModalProps {
  account: EmailAccountResponse;
  sending: boolean;
  error: string | null;
  sent: boolean;
  onSend: (to: string) => void;
  onClose: () => void;
}

// Envia uma mensagem de teste pela conta, para conferir servidor, porta e login antes de usá-la numa automação.
export function EmailAccountTestModal({
  account,
  sending,
  error,
  sent,
  onSend,
  onClose,
}: EmailAccountTestModalProps) {
  const [to, setTo] = useState(account.fromAddress);

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSend(to.trim());
  }

  return (
    <Modal title={`Testar ${account.name}`} onClose={onClose}>
      <form onSubmit={handleSubmit}>
        <Stack $gap={12}>
          <Muted>Envia uma mensagem de teste usando esta conta.</Muted>
          <Input
            label="Enviar para"
            type="email"
            value={to}
            onChange={(e) => setTo(e.target.value)}
            required
          />
          <FormError message={error} />
          {sent && !error && (
            <Muted role="status">Mensagem enviada. Confira a caixa de entrada.</Muted>
          )}
          <Stack $gap={8}>
            <Button type="submit" variant="primary" loading={sending} disabled={!to.trim()}>
              Enviar teste
            </Button>
            <Button onClick={onClose}>Fechar</Button>
          </Stack>
        </Stack>
      </form>
    </Modal>
  );
}
