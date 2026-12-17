import { useRealtime } from '../../../contexts/RealtimeContext';
import { Banner } from './ConnectionBanner.styles';

// Aparece só quando a conexão com a instância cai; o conteúdo da tela é mantido.
export function ConnectionBanner() {
  const { status } = useRealtime();
  if (status === 'connected' || status === 'connecting') return null;

  return (
    <Banner role="status">
      {status === 'reconnecting'
        ? 'Reconectando…'
        : 'Sem conexão com a instância. Tentando de novo…'}
    </Banner>
  );
}
