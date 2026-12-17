import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import { ArrowUp, Square } from 'lucide-react';
import { Button, Muted } from '../../../../components/common';
import { Bar, Box } from './Composer.styles';

interface ComposerProps {
  sending: boolean;
  disabled: boolean;
  placeholder: string;
  focusToken: number;
  onSend: (text: string) => Promise<boolean>;
  onCancel: () => void;
}

// Enter envia, Shift+Enter quebra a linha. O texto só some depois de enviado com sucesso.
export function Composer({
  sending,
  disabled,
  placeholder,
  focusToken,
  onSend,
  onCancel,
}: ComposerProps) {
  const [text, setText] = useState('');
  const area = useRef<HTMLTextAreaElement>(null);

  useEffect(() => {
    area.current?.focus();
  }, [focusToken]);

  async function submit() {
    if (!text.trim() || sending || disabled) return;
    if (await onSend(text)) setText('');
  }

  function handleKey(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key === 'Enter' && !event.shiftKey && !event.nativeEvent.isComposing) {
      event.preventDefault();
      void submit();
    }
  }

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    void submit();
  }

  return (
    <Box onSubmit={handleSubmit}>
      <textarea
        ref={area}
        aria-label="Mensagem para o Claude"
        placeholder={placeholder}
        value={text}
        disabled={disabled}
        onChange={(event) => setText(event.target.value)}
        onKeyDown={handleKey}
      />
      <Bar>
        <Muted>Enter envia · Shift+Enter quebra a linha</Muted>
        {sending ? (
          <Button onClick={onCancel}>
            <Square size={13} /> Cancelar
          </Button>
        ) : (
          <Button type="submit" variant="primary" disabled={!text.trim() || disabled}>
            <ArrowUp size={14} /> Enviar
          </Button>
        )}
      </Bar>
    </Box>
  );
}
