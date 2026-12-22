import { Link, useNavigate } from 'react-router-dom';
import { AlarmClock, Check, Clock, Eye, Hourglass, X } from 'lucide-react';
import { Button } from '../../../../components/common';
import type { PendingApproval } from '../../../../services/dashboard/dashboardService';
import { approvalUrgency, type ApprovalUrgency } from '../../../../utils/approvalUrgency';
import { formatDateTime } from '../../../../utils/formatters';
import { Actions, Icon, Item, List, Main } from './PendingApprovals.styles';

const TONE: Record<ApprovalUrgency, 'err' | 'warn' | 'none'> = {
  overdue: 'err',
  soon: 'err',
  today: 'warn',
  normal: 'none',
};

interface PendingApprovalsProps {
  approvals: PendingApproval[];
  approving: boolean;
  extending: boolean;
  onApprove: (approval: PendingApproval) => void;
  onReject: (approval: PendingApproval) => void;
  onExtend: (approval: PendingApproval, minutes: number) => void;
}

// Uma linha por aprovação: a automação, quando entrou em pendência e as ações (RN-S08, RN-S26 a RN-S29).
// O ícone acompanha a urgência do prazo, que o detalhe da execução mostra por inteiro.
export function PendingApprovals({
  approvals,
  approving,
  extending,
  onApprove,
  onReject,
  onExtend,
}: PendingApprovalsProps) {
  const navigate = useNavigate();
  return (
    <List>
      {approvals.map((approval) => {
        const urgency = approvalUrgency(approval.expiresAtUtc);
        const canExtend = approval.extensionCount < approval.maxExtensions;
        return (
          <Item key={approval.runId}>
            <Icon $tone={TONE[urgency]} aria-hidden>
              {urgency === 'normal' ? <Hourglass size={18} /> : <AlarmClock size={18} />}
            </Icon>
            <Main>
              <Link to={`/runs/${approval.runId}`}>{approval.automationName}</Link>
              <span>Pendente desde {formatDateTime(approval.requestedAtUtc)}</span>
            </Main>
            <Actions>
              <Button size="sm" onClick={() => navigate(`/runs/${approval.runId}`)}>
                <Eye size={13} /> Revisar
              </Button>
              <Button
                size="sm"
                disabled={extending || !canExtend}
                onClick={() => onExtend(approval, 60)}
                title={
                  canExtend ? 'Prorrogar o prazo em 1 hora' : 'Limite de prorrogações atingido'
                }
              >
                <Clock size={13} /> +1 h
              </Button>
              <Button
                size="sm"
                variant="ok"
                loading={approving}
                onClick={() => onApprove(approval)}
              >
                <Check size={13} /> Aprovar
              </Button>
              <Button size="sm" variant="danger" onClick={() => onReject(approval)}>
                <X size={13} /> Rejeitar
              </Button>
            </Actions>
          </Item>
        );
      })}
    </List>
  );
}
