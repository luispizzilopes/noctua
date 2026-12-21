import { Search } from 'lucide-react';
import { Box } from './SearchField.styles';

interface SearchFieldProps {
  value: string;
  onChange: (value: string) => void;
  placeholder?: string;
}

export function SearchField({ value, onChange, placeholder = 'Buscar' }: SearchFieldProps) {
  return (
    <Box>
      <Search size={14} aria-hidden />
      <input
        type="search"
        aria-label={placeholder}
        placeholder={placeholder}
        value={value}
        onChange={(event) => onChange(event.target.value)}
      />
    </Box>
  );
}
