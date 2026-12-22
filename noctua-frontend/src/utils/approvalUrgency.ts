export type ApprovalUrgency = 'overdue' | 'soon' | 'today' | 'normal';

const HOUR = 60 * 60 * 1000;

// Quão perto do prazo está uma aprovação pendente: vencida, na última hora (quando o aviso é enviado, RN-S09), nas próximas
// 6 horas ou com folga. O painel usa para ordenar a atenção do usuário.
export function approvalUrgency(expiresAtUtc: string, now: Date = new Date()): ApprovalUrgency {
  const remaining = new Date(expiresAtUtc).getTime() - now.getTime();
  if (remaining <= 0) return 'overdue';
  if (remaining <= HOUR) return 'soon';
  if (remaining <= 6 * HOUR) return 'today';
  return 'normal';
}
