import { type TextareaHTMLAttributes } from 'react';
import { Field, Hint, StyledTextarea } from './Textarea.styles';

interface TextareaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  label?: string;
  error?: string | null;
  hint?: string;
}

export function Textarea({ label, error, hint, ...rest }: TextareaProps) {
  return (
    <Field>
      {label}
      <StyledTextarea $invalid={Boolean(error)} {...rest} />
      {error ? <Hint $error>{error}</Hint> : hint ? <Hint>{hint}</Hint> : null}
    </Field>
  );
}
