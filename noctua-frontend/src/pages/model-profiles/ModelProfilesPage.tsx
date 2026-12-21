import { useState } from 'react';
import { Cpu, Pencil, Plus, Star, Trash2 } from 'lucide-react';
import {
  Button,
  CardGrid,
  ConfirmDialog,
  EmptyState,
  FormError,
  ItemCard,
  Loading,
  PageHeader,
  SectionHeader,
  Select,
  Stack,
  StatusDot,
  useToast,
} from '../../components/common';
import {
  useAvailableModels,
  useModelProfileMutations,
  useModelProfiles,
  useModelUsage,
} from '../../hooks/useModelProfiles';
import type {
  ModelProfilePayload,
  ModelProfileResponse,
} from '../../services/modelProfile/modelProfileService';
import { formatCost, formatDuration, formatTokens } from '../../utils/formatters';
import {
  EFFORT_LABELS,
  ModelProfileFormModal,
} from './components/ModelProfileFormModal/ModelProfileFormModal';
import { Content, UsageBar, UsageList, UsageRow } from './ModelProfilesPage.styles';

const PERIODS = [
  { value: '7', label: 'Últimos 7 dias' },
  { value: '30', label: 'Últimos 30 dias' },
];

export function ModelProfilesPage() {
  const { profiles, loading, error, reload } = useModelProfiles();
  const suggestedModels = useAvailableModels();
  const { create, update, setDefault, remove } = useModelProfileMutations();
  const toast = useToast();
  const [days, setDays] = useState('7');
  const { usage } = useModelUsage(Number(days));
  const [editing, setEditing] = useState<ModelProfileResponse | 'new' | null>(null);
  const [deleting, setDeleting] = useState<ModelProfileResponse | null>(null);

  const maxTokens = Math.max(
    0,
    ...(usage?.byModel ?? []).map((row) => row.inputTokens + row.outputTokens),
  );
  const saveMutation = editing === 'new' ? create : update;

  async function handleSave(payload: ModelProfilePayload) {
    const saved =
      editing === 'new'
        ? await create.execute(payload)
        : await update.execute((editing as ModelProfileResponse).id, payload);
    if (saved) {
      toast.show('Perfil salvo.', 'success');
      setEditing(null);
      reload();
    }
  }

  async function handleSetDefault(profile: ModelProfileResponse) {
    const done = await setDefault.execute(profile.id);
    if (done !== null) {
      toast.show(`"${profile.name}" é o perfil padrão.`, 'success');
      reload();
    } else if (setDefault.error) {
      toast.show(setDefault.error, 'error');
    }
  }

  async function handleDelete() {
    if (!deleting) return;
    const done = await remove.execute(deleting.id);
    if (done !== null) {
      toast.show('Perfil excluído.', 'success');
      setDeleting(null);
      reload();
    }
  }

  return (
    <Content>
      <PageHeader
        title="Perfis de modelo"
        subtitle="Modelo, esforço e reserva reutilizáveis nas etapas das automações"
        actions={
          <Button variant="primary" onClick={() => setEditing('new')}>
            <Plus size={14} /> Novo perfil
          </Button>
        }
      />
      <Stack $gap={40}>
        <Stack>
          {loading && <Loading />}
          <FormError message={error} />
          {!loading && profiles.length === 0 && (
            <EmptyState
              framed
              title="Nenhum perfil de modelo"
              description="Um perfil reúne modelo, esforço e reserva para reutilizar nas etapas das automações."
              action={
                <Button variant="primary" onClick={() => setEditing('new')}>
                  <Plus size={14} /> Criar perfil
                </Button>
              }
            />
          )}
          <CardGrid>
            {profiles.map((profile) => (
              <ItemCard
                key={profile.id}
                icon={profile.isDefault ? Star : Cpu}
                mono
                highlight={profile.isDefault}
                title={profile.name}
                subtitle={profile.model}
                badges={
                  profile.isDefault ? <StatusDot tone="accent">Perfil padrão</StatusDot> : undefined
                }
                facts={[
                  {
                    label: 'Esforço',
                    value: profile.effort ? EFFORT_LABELS[profile.effort] : 'Do modelo',
                  },
                  { label: 'Turnos', value: `até ${profile.maxTurns}` },
                  { label: 'Reserva', value: profile.fallbackModel ?? 'Sem reserva' },
                ]}
                actions={
                  <>
                    {!profile.isDefault && (
                      <Button
                        size="sm"
                        onClick={() => handleSetDefault(profile)}
                        disabled={setDefault.loading}
                      >
                        <Star size={14} /> Tornar padrão
                      </Button>
                    )}
                    <Button
                      size="sm"
                      aria-label={`Editar ${profile.name}`}
                      onClick={() => setEditing(profile)}
                    >
                      <Pencil size={14} />
                    </Button>
                    <Button
                      size="sm"
                      variant="danger"
                      aria-label={`Excluir ${profile.name}`}
                      onClick={() => {
                        remove.reset();
                        setDeleting(profile);
                      }}
                    >
                      <Trash2 size={14} />
                    </Button>
                  </>
                }
              />
            ))}
          </CardGrid>
        </Stack>

        <Stack>
          <SectionHeader
            title="Consumo por modelo"
            description="Quanto cada modelo foi usado nas etapas, para decidir onde vale um modelo mais barato."
            actions={
              <Select
                aria-label="Período"
                value={days}
                onChange={(e) => setDays(e.target.value)}
                options={PERIODS}
              />
            }
          />
          {!usage || usage.byModel.length === 0 ? (
            <EmptyState
              title="Sem consumo no período"
              description="Assim que uma automação rodar, o uso de cada modelo aparece aqui."
            />
          ) : (
            <UsageList>
              {usage.byModel.map((row) => {
                const tokens = row.inputTokens + row.outputTokens;
                const percent =
                  maxTokens > 0 ? Math.max(2, Math.round((tokens / maxTokens) * 100)) : 0;
                return (
                  <UsageRow key={row.model}>
                    <span className="model">{row.model}</span>
                    <UsageBar aria-hidden>
                      <span style={{ width: `${percent}%` }} />
                    </UsageBar>
                    <span className="figures">
                      <strong>{formatCost(row.costUsd)}</strong>
                      <span>
                        {formatTokens(row.inputTokens)} entrada · {formatTokens(row.outputTokens)}{' '}
                        saída
                      </span>
                      <span>
                        {row.steps} {row.steps === 1 ? 'etapa' : 'etapas'} ·{' '}
                        {formatDuration(row.durationMs)}
                        {row.switchedInSteps > 0
                          ? ` · ${row.switchedInSteps} ${row.switchedInSteps === 1 ? 'troca' : 'trocas'} para a reserva`
                          : ''}
                      </span>
                    </span>
                  </UsageRow>
                );
              })}
            </UsageList>
          )}
        </Stack>
      </Stack>

      {editing && (
        <ModelProfileFormModal
          profile={editing === 'new' ? null : editing}
          suggestedModels={suggestedModels}
          saving={saveMutation.loading}
          error={saveMutation.error}
          onSave={handleSave}
          onClose={() => setEditing(null)}
        />
      )}
      {deleting && (
        <ConfirmDialog
          title="Excluir perfil"
          confirmLabel="Excluir"
          danger
          loading={remove.loading}
          error={remove.error}
          onConfirm={handleDelete}
          onCancel={() => setDeleting(null)}
        >
          Excluir <strong>{deleting.name}</strong>? Perfis em uso por automações não podem ser
          excluídos.
        </ConfirmDialog>
      )}
    </Content>
  );
}
