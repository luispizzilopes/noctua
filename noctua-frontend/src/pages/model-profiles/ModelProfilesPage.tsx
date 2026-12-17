import { useState } from 'react';
import { Pencil, Plus, Star, Trash2 } from 'lucide-react';
import {
  Button,
  Card,
  Chip,
  ConfirmDialog,
  EmptyState,
  FormError,
  ListItem,
  Loading,
  Muted,
  PageHeader,
  Select,
  Spacer,
  Stack,
  Table,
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
import { Content } from './ModelProfilesPage.styles';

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
        subtitle="Modelo, esforço e reserva reutilizáveis nas etapas das automações."
        actions={
          <Button variant="primary" onClick={() => setEditing('new')}>
            <Plus size={14} /> Novo perfil
          </Button>
        }
      />
      <Stack>
        <Card>
          {loading && <Loading />}
          <FormError message={error} />
          {!loading && profiles.length === 0 && (
            <EmptyState
              title="Nenhum perfil"
              description="Crie um perfil para escolher o modelo das etapas."
            />
          )}
          {profiles.map((profile) => (
            <ListItem key={profile.id}>
              <Stack $gap={2}>
                <strong>{profile.name}</strong>
                <Muted>
                  {profile.model}
                  {profile.fallbackModel ? ` → reserva ${profile.fallbackModel}` : ''}
                  {profile.effort
                    ? ` · esforço ${EFFORT_LABELS[profile.effort].toLowerCase()}`
                    : ''}
                  {` · até ${profile.maxTurns} turnos`}
                </Muted>
              </Stack>
              <Spacer />
              {profile.isDefault ? (
                <Chip tone="accent">Padrão</Chip>
              ) : (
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
            </ListItem>
          ))}
        </Card>

        <Card
          title="Consumo por modelo"
          actions={
            <Select
              aria-label="Período"
              value={days}
              onChange={(e) => setDays(e.target.value)}
              options={PERIODS}
            />
          }
        >
          {!usage || usage.byModel.length === 0 ? (
            <EmptyState title="Sem consumo no período" />
          ) : (
            <Table>
              <thead>
                <tr>
                  <th>Modelo</th>
                  <th>Etapas</th>
                  <th>Tempo</th>
                  <th>Tokens (entrada / saída)</th>
                  <th>Custo</th>
                  <th>Trocas para reserva</th>
                </tr>
              </thead>
              <tbody>
                {usage.byModel.map((row) => (
                  <tr key={row.model}>
                    <td className="mono">{row.model}</td>
                    <td>{row.steps}</td>
                    <td>{formatDuration(row.durationMs)}</td>
                    <td>
                      {formatTokens(row.inputTokens)} / {formatTokens(row.outputTokens)}
                    </td>
                    <td>{formatCost(row.costUsd)}</td>
                    <td>{row.switchedInSteps}</td>
                  </tr>
                ))}
              </tbody>
            </Table>
          )}
        </Card>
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
