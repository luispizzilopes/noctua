// A coruja do Noctua: silhueta em traço fino, olhos âmbar. Usa a cor do texto no contorno (currentColor).
interface OwlProps {
  size?: number;
  title?: string;
}

export function OwlMark({ size = 28, title }: OwlProps) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 32 32"
      fill="none"
      role={title ? 'img' : undefined}
      aria-label={title}
      aria-hidden={title ? undefined : true}
    >
      <path
        d="M6.5 12 8 4.6l5 3.6q3-.8 6 0l5-3.6 1.5 7.4V19q0 8.6-9.5 8.6T6.5 19Z"
        stroke="currentColor"
        strokeWidth="1.5"
        strokeLinejoin="round"
      />
      <circle cx="12" cy="14.2" r="3.4" stroke="var(--accent)" strokeWidth="1.5" />
      <circle cx="20" cy="14.2" r="3.4" stroke="var(--accent)" strokeWidth="1.5" />
      <circle cx="12.6" cy="14.2" r="1.2" fill="var(--accent)" />
      <circle cx="19.4" cy="14.2" r="1.2" fill="var(--accent)" />
      <path
        d="m14.7 17.6 1.3 2 1.3-2"
        stroke="currentColor"
        strokeWidth="1.5"
        strokeLinejoin="round"
        strokeLinecap="round"
      />
      <path
        d="m12.5 22.2 3.5 2 3.5-2"
        stroke="currentColor"
        strokeWidth="1.5"
        strokeLinecap="round"
        strokeLinejoin="round"
        opacity=".55"
      />
    </svg>
  );
}

// Um olho da coruja: aberto (âmbar) quando algo está rodando, fechado quando a instância está em vigília.
export function OwlEye({ open, size = 16 }: { open: boolean; size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 16 16" fill="none" aria-hidden="true">
      {open ? (
        <>
          <circle cx="8" cy="8" r="6" stroke="var(--accent)" strokeWidth="1.5" />
          <circle cx="8" cy="8" r="2.4" fill="var(--accent)" />
        </>
      ) : (
        <path d="M2.5 8.5q5.5 4 11 0" stroke="var(--dim)" strokeWidth="1.5" strokeLinecap="round" />
      )}
    </svg>
  );
}
