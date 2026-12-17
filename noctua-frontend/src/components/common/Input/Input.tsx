import { type InputHTMLAttributes } from 'react';
import { Field, Hint, StyledInput } from './Input.styles';

interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  label?: string;
  error?: string | null;
  hint?: string;
}

export function Input({ label, error, hint, ...rest }: InputProps) {
  return (
    <Field>
      {label}
      <StyledInput $invalid={Boolean(error)} {...rest} />
      {error ? <Hint $error>{error}</Hint> : hint ? <Hint>{hint}</Hint> : null}
    </Field>
  );
}
