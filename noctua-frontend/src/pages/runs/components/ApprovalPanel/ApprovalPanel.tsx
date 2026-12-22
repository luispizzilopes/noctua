import { Fragment, useState } from 'react';
import {
  AlarmClock,
  ArrowRight,
  Check,
  Clock,
  Eye,
  FilePen,
  Globe,
  GitPullRequest,
  Hourglass,
  Info,
  Repeat,
  ShieldAlert,
  ShieldCheck,
  Trash2,
  X,
} from 'lucide-react';
import type { ReactNode } from 'react';
import { Button, FormError, Muted, Stack, Textarea } from '../../../../components/common';
import type { ApprovalResponse, ApprovalReviewResponse, RunResponse } from '../../../../types/run';
import { approvalUrgency } from '../../../../utils/approvalUrgency';
import { formatDateTime, formatRelative } from '../../../../utils/formatters';
import {
  DeadlineBadge,
  Details,
  Dots,
  Effects,
  ExtendRow,
  Flow,
  Footer,
  Header,
  HeaderIcon,
  HeaderText,
  Note,
  Panel,
  Permission,
  Permissions,
  Section,
  SectionTitle,
  Step,
} from './ApprovalPanel.styles';

const EXTENSIONS = [
  { label: '+1 h', minutes: 60 },
  { label: '+24 h', minutes: 24 * 60 },
];

const TONE = { overdue: 'err', soon: 'err', today: 'warn', normal: 'none' } as const;

interface ApprovalPanelProps {
  run: RunResponse;
  approval: ApprovalResponse;
  stepNames: Record<string, string>;
  review: ApprovalReviewResponse | null;
  approving: boolean;
  error: string | null;
  extending: boolean;
  extendError: string | null;
  onApprove: (editedSummary: string | null) => void;
  onReject: () => void;
  onExtend: (minutes: number) => void;
}

// Aprovação pendente: o usuário pode editar o resumo da etapa anterior antes de aprovar (RN-S08).
export function ApprovalPanel({
  run,
  approval,
  stepNames,
  review,
  approving,
  error,
  extending,
  extendError,
  onApprove,
  onReject,
  onExtend,
}: ApprovalPanelProps) {
  const output = run.steps.find((step) => step.id === approval.stepRunId)?.output;
  const original = output?.summary ?? '';
  const [summary, setSummary] = useState(original);
  const edited = summary !== original;
  const name = (key: string) => stepNames[key] ?? key;
  const limitReached = approval.extensionCount >= approval.maxExtensions;
  const urgency = approvalUrgency(approval.expiresAtUtc);

  return (
    <Panel>
      <Header>
        <HeaderIcon aria-hidden>
          {urgency === 'normal' ? <Hourglass size={18} /> : <AlarmClock size={18} />}
        </HeaderIcon>
        <HeaderText>
          <strong>Aprovação pendente</strong>
          <span>Pendente desde {formatDateTime(approval.requestedAtUtc)}</span>
        </HeaderText>
        <DeadlineBadge $tone={TONE[urgency]}>
          <Clock size={13} aria-hidden />
          {urgency === 'overdue'
            ? 'Prazo vencido'
            : `Expira ${formatRelative(approval.expiresAtUtc)}`}
        </DeadlineBadge>
      </Header>

      <Section>
        <SectionTitle>Se você aprovar, a execução segue para</SectionTitle>
        <Flow>
          <Step>
            <small>Concluída</small>
            <b>{name(approval.sourceStepKey)}</b>
          </Step>
          <ArrowRight size={16} aria-hidden />
          <Step $next>
            <small>Será liberada</small>
            <b>{name(approval.nextStepKey)}</b>
          </Step>
        </Flow>
        <Note>
          <Info size={14} aria-hidden />
          <span>
            Expira {formatRelative(approval.expiresAtUtc)} ({formatDateTime(approval.expiresAtUtc)}
            ).{' '}
            {approval.onExpire === 'Continue'
              ? 'Sem resposta no prazo, a execução segue sozinha (RN-S26).'
              : 'Sem resposta no prazo, a execução termina como expirada (RN-S09).'}
          </span>
        </Note>
        <ExtendRow>
          {EXTENSIONS.map((extension) => (
            <Button
              key={extension.minutes}
              size="sm"
              disabled={extending || limitReached}
              onClick={() => onExtend(extension.minutes)}
            >
              <Clock size={13} /> Prorrogar {extension.label}
            </Button>
          ))}
          <Dots>
            <i aria-hidden>
              {Array.from({ length: approval.maxExtensions }, (_, index) => (
                <b key={index} data-used={index < approval.extensionCount} />
              ))}
            </i>
            <span>
              Prorrogações: {approval.extensionCount} de {approval.maxExtensions}
            </span>
          </Dots>
        </ExtendRow>
        <FormError message={extendError} />
      </Section>

      {review && (
        <Section>
          <ReviewEffects review={review} />
        </Section>
      )}

      {output && (
        <Section>
          <Stack $gap={6}>
            <Textarea
              label="Saída da etapa anterior (editável)"
              value={summary}
              onChange={(event) => setSummary(event.target.value)}
            />
            {edited && (
              <Muted>O resumo editado substitui a saída original para as próximas etapas.</Muted>
            )}
          </Stack>
        </Section>
      )}

      {error && (
        <Section>
          <FormError message={error} />
        </Section>
      )}

      <Footer>
        <Button variant="ok" loading={approving} onClick={() => onApprove(edited ? summary : null)}>
          <Check size={14} /> Aprovar
        </Button>
        <Button variant="danger" onClick={onReject}>
          <X size={14} /> Rejeitar
        </Button>
      </Footer>
    </Panel>
  );
}

// O que o usuário libera ao aprovar: permissões, comandos, sites e onde a próxima etapa roda (RN-S29).
function ReviewEffects({ review }: { review: ApprovalReviewResponse }) {
  const { permissions } = review;
  const items: {
    key: string;
    tone: 'ok' | 'warn' | 'err' | 'muted' | 'info';
    icon: ReactNode;
    text: string;
  }[] = [];
  if (review.unrestricted)
    items.push({
      key: 'unrestricted',
      tone: 'err',
      icon: <ShieldAlert size={15} />,
      text: 'Sem restrições',
    });
  items.push({ key: 'read', tone: 'muted', icon: <Eye size={15} />, text: 'Lê arquivos' });
  if (permissions.writeFiles)
    items.push({
      key: 'write',
      tone: 'warn',
      icon: <FilePen size={15} />,
      text: 'Escreve arquivos',
    });
  if (permissions.deleteFiles)
    items.push({ key: 'delete', tone: 'err', icon: <Trash2 size={15} />, text: 'Apaga arquivos' });
  if (permissions.webAccess)
    items.push({ key: 'web', tone: 'info', icon: <Globe size={15} />, text: 'Acessa a web' });
  if (permissions.pushCode)
    items.push({
      key: 'push',
      tone: 'warn',
      icon: <GitPullRequest size={15} />,
      text: 'Envia código e abre PR',
    });
  if (review.repeatsPerItem)
    items.push({
      key: 'repeat',
      tone: 'muted',
      icon: <Repeat size={15} />,
      text: 'Repete para cada item',
    });
  if (!review.externalEffect)
    items.push({
      key: 'safe',
      tone: 'ok',
      icon: <ShieldCheck size={15} />,
      text: 'Sem efeito externo',
    });

  const details: [string, string][] = [];
  if (permissions.allowedCommands.length > 0)
    details.push(['Comandos', permissions.allowedCommands.join(', ')]);
  if (permissions.webAccess)
    details.push([
      'Sites',
      permissions.allowedSites.length > 0 ? permissions.allowedSites.join(', ') : 'qualquer site',
    ]);
  if (permissions.allowedMcpServers.length > 0)
    details.push(['Integrações', permissions.allowedMcpServers.join(', ')]);
  if (review.workspace)
    details.push(['Espaço de trabalho', `${review.workspace.name} (${review.workspace.path})`]);

  return (
    <Effects aria-label="O que a próxima etapa poderá fazer">
      <SectionTitle>O que {review.nextStepName} poderá fazer</SectionTitle>
      <Permissions>
        {items.map((item) => (
          <Permission key={item.key} $tone={item.tone}>
            {item.icon}
            {item.text}
          </Permission>
        ))}
      </Permissions>
      {details.length > 0 && (
        <Details>
          {details.map(([label, value]) => (
            <Fragment key={label}>
              <dt>{label}</dt>
              <dd>{value}</dd>
            </Fragment>
          ))}
        </Details>
      )}
    </Effects>
  );
}
