import { Brand } from './Logo.styles';

export function Logo() {
  return (
    <Brand>
      <svg viewBox="0 0 32 32" aria-hidden="true">
        <rect width="32" height="32" rx="8" fill="var(--panel)" />
        <circle cx="16" cy="16" r="8" fill="var(--accent)" />
        <circle cx="19" cy="14" r="7" fill="var(--panel)" />
      </svg>
      <div>
        <b>Noctua</b>
        <small>automações com Claude</small>
      </div>
    </Brand>
  );
}
