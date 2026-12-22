import { Card, Chip, Muted, SectionHeader } from '../../../../components/common';
import type { Tone } from '../../../../components/common';
import { approvalDecisions } from '../../../../data/runStates';
import type { ApprovalDecision, ApprovalResponse } from '../../../../types/run';
import { formatDateTime } from '../../../../utils/formatters';
import { Decision, Item, List } from './ApprovalHistory.styles';

const TONES: Record<ApprovalDecision, Tone> = {
  Pending: 'warn',
  Approved: 'ok',
  AutoApproved: 'info',
  RejectedEnd: 'err',
  RejectedRedo: 'warn',
  Expired: 'muted',
};

interface ApprovalHistoryProps {
  approvals: ApprovalResponse[];
  stepNames: Record<string, string>;
}

// Decisões já tomadas, inclusive a aprovação automática por prazo vencido, que não tem usuário (RN-S26, RN-E09).
export function ApprovalHistory({ approvals, stepNames }: ApprovalHistoryProps) {
  const decided = approvals.filter((approval) => approval.decision !== 'Pending');
  if (decided.length === 0) return null;

  const name = (key: string) => stepNames[key] ?? key;

  return (
    <Card>
      <SectionHeader title="Histórico de decisões" />
      <List>
        {decided.map((approval) => (
          <Item key={approval.id}>
            <Decision>
              <Chip tone={TONES[approval.decision]}>{approvalDecisions[approval.decision]}</Chip>
            </Decision>
            <span>
              {name(approval.sourceStepKey)} → {name(approval.nextStepKey)}
            </span>
            <Muted>
              {approval.decidedAtUtc ? formatDateTime(approval.decidedAtUtc) : ''}
              {approval.extensionCount > 0 && ` · prorrogada ${approval.extensionCount} vez(es)`}
              {approval.comment ? ` · ${approval.comment}` : ''}
            </Muted>
          </Item>
        ))}
      </List>
    </Card>
  );
}
