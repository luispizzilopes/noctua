import { type SelectHTMLAttributes } from 'react';
import { Field, Hint, StyledSelect } from './Select.styles';

export interface SelectOption {
  value: string;
  label: string;
}

interface SelectProps extends SelectHTMLAttributes<HTMLSelectElement> {
  label?: string;
  error?: string | null;
  options: SelectOption[];
}

export function Select({ label, error, options, ...rest }: SelectProps) {
  return (
    <Field>
      {label}
      <StyledSelect {...rest}>
        {options.map((option) => (
          <option key={option.value} value={option.value}>
            {option.label}
          </option>
        ))}
      </StyledSelect>
      {error && <Hint $error>{error}</Hint>}
    </Field>
  );
}
