import { useEffect, useLayoutEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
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

// Enter envia, Shift+Enter quebra a linha. O campo esvazia na hora de enviar (a resposta do Claude demora); se o envio falhar
// ou for cancelado, o texto volta, a menos que a pessoa já tenha começado a escrever outra coisa.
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

  // O campo cresce com o texto até o max-height do CSS; depois disso rola por dentro.
  useLayoutEffect(() => {
    const field = area.current;
    if (!field) return;
    field.style.height = 'auto';
    field.style.height = `${field.scrollHeight}px`;
  }, [text]);

  async function submit() {
    const message = text;
    if (!message.trim() || sending || disabled) return;
    setText('');
    if (!(await onSend(message))) setText((current) => current || message);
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
        <Muted className="hint">Enter envia · Shift+Enter quebra a linha</Muted>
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
