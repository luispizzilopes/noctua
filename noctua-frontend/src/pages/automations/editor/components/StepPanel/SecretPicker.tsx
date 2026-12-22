import { Select } from '../../../../../components/common';
import { useSecrets } from '../../../../../hooks/useSecrets';

interface SecretPickerProps {
  /** Recebe o nome do segredo escolhido; quem chama grava `{segredos.NOME}` (o valor nunca chega à tela). */
  onPick: (name: string) => void;
  label?: string;
}

// Lista só os nomes cadastrados no cofre (RN-P10): inserir um grava a referência {segredos.NOME}, nunca o valor.
export function SecretPicker({ onPick, label = 'Inserir segredo' }: SecretPickerProps) {
  const { secrets } = useSecrets();

  return (
    <Select
      aria-label={label}
      value=""
      placeholder={secrets.length === 0 ? 'Sem segredos' : 'Segredo…'}
      disabled={secrets.length === 0}
      options={secrets.map((secret) => ({ value: secret.name, label: secret.name }))}
      onChange={(event) => event.target.value && onPick(event.target.value)}
    />
  );
}

export const secretReference = (name: string) => `{segredos.${name}}`;
