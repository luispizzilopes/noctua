import { useState, type FormEvent } from 'react';
import {
  Button,
  FormError,
  FormGrid,
  Input,
  Modal,
  Select,
  Stack,
} from '../../../../components/common';
import { emailSecurityOptions } from '../../../../data/emailLabels';
import type {
  EmailAccountPayload,
  EmailAccountResponse,
  EmailSecurity,
} from '../../../../services/email/emailService';

interface EmailAccountFormModalProps {
  account: EmailAccountResponse | null;
  saving: boolean;
  error: string | null;
  onSave: (values: EmailAccountPayload) => void;
  onClose: () => void;
}

export function EmailAccountFormModal({
  account,
  saving,
  error,
  onSave,
  onClose,
}: EmailAccountFormModalProps) {
  const editing = account !== null;
  const [name, setName] = useState(account?.name ?? '');
  const [host, setHost] = useState(account?.host ?? '');
  const [security, setSecurity] = useState<EmailSecurity>(account?.security ?? 'StartTls');
  const [port, setPort] = useState(String(account?.port ?? 587));
  const [username, setUsername] = useState(account?.username ?? '');
  const [password, setPassword] = useState('');
  const [fromAddress, setFromAddress] = useState(account?.fromAddress ?? '');
  const [fromName, setFromName] = useState(account?.fromName ?? '');

  // Trocar a segurança sugere a porta padrão dela, a menos que a pessoa já tenha escolhido outra.
  function changeSecurity(value: EmailSecurity) {
    const current = emailSecurityOptions.find((option) => option.value === security);
    const next = emailSecurityOptions.find((option) => option.value === value);
    if (current && next && Number(port) === current.port) setPort(String(next.port));
    setSecurity(value);
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSave({
      name: name.trim(),
      host: host.trim(),
      port: Number(port),
      security,
      username: username.trim() || null,
      // Na edição, senha em branco mantém a atual (null); na criação, sem senha também é null.
      password: password || null,
      fromAddress: fromAddress.trim(),
      fromName: fromName.trim() || null,
    });
  }

  const valid = name.trim() && host.trim() && fromAddress.trim() && Number(port) > 0;

  return (
    <Modal
      title={editing ? `Editar ${account.name}` : 'Nova conta de e-mail'}
      onClose={onClose}
      wide
    >
      <form onSubmit={handleSubmit}>
        <Stack $gap={12}>
          <Input
            label="Nome da conta"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Gmail pessoal"
            required
          />
          <FormGrid $min={200}>
            <Input
              label="Servidor SMTP"
              value={host}
              onChange={(e) => setHost(e.target.value)}
              placeholder="smtp.gmail.com"
              required
            />
            <Select
              label="Segurança"
              value={security}
              onChange={(e) => changeSecurity(e.target.value as EmailSecurity)}
              options={emailSecurityOptions.map(({ value, label }) => ({ value, label }))}
            />
            <Input
              label="Porta"
              type="number"
              min={1}
              max={65535}
              value={port}
              onChange={(e) => setPort(e.target.value)}
              required
            />
          </FormGrid>
          <FormGrid $min={240}>
            <Input
              label="Usuário"
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              autoComplete="off"
              placeholder="voce@exemplo.com"
              hint="Deixe em branco se o servidor aceita envio sem login."
            />
            <Input
              label={editing ? 'Nova senha' : 'Senha'}
              type="password"
              autoComplete="new-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              hint={
                editing && account.hasPassword
                  ? 'Deixe em branco para manter a senha atual. A senha salva nunca é exibida.'
                  : 'Guardada cifrada e nunca mais exibida. No Gmail e similares, use uma senha de app.'
              }
            />
          </FormGrid>
          <FormGrid $min={240}>
            <Input
              label="E-mail do remetente"
              type="email"
              value={fromAddress}
              onChange={(e) => setFromAddress(e.target.value)}
              placeholder="voce@exemplo.com"
              required
            />
            <Input
              label="Nome do remetente"
              value={fromName}
              onChange={(e) => setFromName(e.target.value)}
              placeholder="Noctua"
            />
          </FormGrid>
          <FormError message={error} />
          <Stack $gap={8}>
            <Button type="submit" variant="primary" loading={saving} disabled={!valid}>
              Salvar
            </Button>
            <Button onClick={onClose}>Cancelar</Button>
          </Stack>
        </Stack>
      </form>
    </Modal>
  );
}
