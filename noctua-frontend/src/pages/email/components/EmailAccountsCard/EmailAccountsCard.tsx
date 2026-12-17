import { useState } from 'react';
import { Pencil, Plus, Send, Trash2 } from 'lucide-react';
import {
  Button,
  Card,
  Chip,
  ConfirmDialog,
  EmptyState,
  FormError,
  ListItem,
  Loading,
  Muted,
  Spacer,
  Stack,
  useToast,
} from '../../../../components/common';
import { emailSecurityOptions } from '../../../../data/emailLabels';
import { useEmailAccountMutations, useEmailAccounts } from '../../../../hooks/useEmail';
import type {
  EmailAccountPayload,
  EmailAccountResponse,
} from '../../../../services/email/emailService';
import { EmailAccountFormModal } from './EmailAccountFormModal';
import { EmailAccountTestModal } from './EmailAccountTestModal';

export function EmailAccountsCard() {
  const { accounts, loading, error, reload } = useEmailAccounts();
  const { create, update, remove, test } = useEmailAccountMutations();
  const toast = useToast();
  const [editing, setEditing] = useState<EmailAccountResponse | 'new' | null>(null);
  const [deleting, setDeleting] = useState<EmailAccountResponse | null>(null);
  const [testing, setTesting] = useState<EmailAccountResponse | null>(null);
  const [testSent, setTestSent] = useState(false);

  const saveMutation = editing === 'new' ? create : update;

  async function handleSave(values: EmailAccountPayload) {
    const saved =
      editing === 'new'
        ? await create.execute(values)
        : editing && (await update.execute(editing.id, values));
    if (saved) {
      toast.show('Conta salva.', 'success');
      setEditing(null);
      reload();
    }
  }

  async function handleDelete() {
    if (!deleting) return;
    const done = await remove.execute(deleting.id);
    if (done !== null) {
      toast.show('Conta excluída.', 'success');
      setDeleting(null);
      reload();
    }
  }

  async function handleTest(to: string) {
    if (!testing) return;
    setTestSent(false);
    const done = await test.execute(testing.id, to);
    if (done !== null) setTestSent(true);
  }

  return (
    <Card
      title="Contas de e-mail"
      actions={
        <Button
          size="sm"
          onClick={() => {
            create.reset();
            setEditing('new');
          }}
        >
          <Plus size={14} /> Adicionar
        </Button>
      }
    >
      <Stack $gap={8}>
        <Muted>
          Servidor SMTP que as automações usam para enviar e-mail. A senha é cifrada, mascarada nos
          logs e nunca exibida depois de salva.
        </Muted>
        {loading && <Loading />}
        <FormError message={error} />
        {!loading && accounts.length === 0 && (
          <EmptyState
            title="Nenhuma conta de e-mail"
            description="Cadastre uma conta SMTP para que as automações possam enviar e-mails."
          />
        )}
        <div>
          {accounts.map((account) => (
            <ListItem key={account.id}>
              <Stack $gap={2}>
                <strong>{account.name}</strong>
                <Muted>
                  {account.fromAddress} · {account.host}:{account.port} ·{' '}
                  {
                    emailSecurityOptions
                      .find((o) => o.value === account.security)
                      ?.label.split(' (')[0]
                  }
                </Muted>
              </Stack>
              <Spacer />
              {!account.readable && <Chip tone="err">Senha ilegível</Chip>}
              <Button
                size="sm"
                aria-label={`Testar ${account.name}`}
                onClick={() => {
                  test.reset();
                  setTestSent(false);
                  setTesting(account);
                }}
              >
                <Send size={14} />
              </Button>
              <Button
                size="sm"
                aria-label={`Editar ${account.name}`}
                onClick={() => {
                  update.reset();
                  setEditing(account);
                }}
              >
                <Pencil size={14} />
              </Button>
              <Button
                size="sm"
                variant="danger"
                aria-label={`Excluir ${account.name}`}
                onClick={() => {
                  remove.reset();
                  setDeleting(account);
                }}
              >
                <Trash2 size={14} />
              </Button>
            </ListItem>
          ))}
        </div>
      </Stack>
      {editing && (
        <EmailAccountFormModal
          account={editing === 'new' ? null : editing}
          saving={saveMutation.loading}
          error={saveMutation.error}
          onSave={handleSave}
          onClose={() => setEditing(null)}
        />
      )}
      {testing && (
        <EmailAccountTestModal
          account={testing}
          sending={test.loading}
          error={test.error}
          sent={testSent}
          onSend={handleTest}
          onClose={() => setTesting(null)}
        />
      )}
      {deleting && (
        <ConfirmDialog
          title="Excluir conta de e-mail"
          confirmLabel="Excluir"
          danger
          loading={remove.loading}
          error={remove.error}
          onConfirm={handleDelete}
          onCancel={() => setDeleting(null)}
        >
          Excluir <strong>{deleting.name}</strong>? Contas usadas por alguma automação não podem ser
          excluídas.
        </ConfirmDialog>
      )}
    </Card>
  );
}
