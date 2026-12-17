import { useEffect, type ReactNode } from 'react';
import { Actions, Box, Overlay, Title } from './Modal.styles';

interface ModalProps {
  title: string;
  onClose: () => void;
  children: ReactNode;
  actions?: ReactNode;
  wide?: boolean;
}

export function Modal({ title, onClose, children, actions, wide = false }: ModalProps) {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  return (
    <Overlay onMouseDown={(event) => event.target === event.currentTarget && onClose()}>
      <Box role="dialog" aria-modal="true" aria-label={title} $wide={wide}>
        <Title>{title}</Title>
        {children}
        {actions && <Actions>{actions}</Actions>}
      </Box>
    </Overlay>
  );
}
