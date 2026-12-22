import { useState } from 'react';
import { Check, GitMerge, Pencil, X } from 'lucide-react';
import {
  Button,
  Card,
  Chip,
  EmptyState,
  FormError,
  Input,
  Loading,
  Muted,
  Select,
  useToast,
} from '../../../../components/common';
import { useTagActions, useTags } from '../../../../hooks/useOrganization';
import type { TagResponse } from '../../../../services/organization/organizationService';
import { Actions, ColorInput, MergeRow, TagRow } from './TagsCard.styles';

// Etiquetas cadastradas (RN-A19, RN-A20): renomear, cor, mesclar e quantas automações usam cada uma.
export function TagsCard() {
  const { tags, loading, error, reload } = useTags();
  const { update, merge } = useTagActions();
  const toast = useToast();
  const [renaming, setRenaming] = useState<{ id: string; name: string } | null>(null);
  const [merging, setMerging] = useState<{ id: string; targetId: string } | null>(null);
  const [rowError, setRowError] = useState<{ id: string; message: string } | null>(null);
  // Cor escolhida no seletor e ainda não salva (o seletor dispara a cada arrasto; só salvamos ao soltar).
  const [pendingColors, setPendingColors] = useState<Record<string, string>>({});

  async function save(
    tag: TagResponse,
    payload: { name?: string; color?: string },
    success: string,
  ) {
    setRowError(null);
    const saved = await update.execute(tag.id, payload);
    if (saved) {
      toast.show(success, 'success');
      setRenaming(null);
      reload();
    } else
      setRowError({ id: tag.id, message: update.getErrors()[0] ?? 'Não foi possível salvar.' });
  }

  async function doMerge(source: TagResponse) {
    if (!merging) return;
    setRowError(null);
    const target = tags.find((tag) => tag.id === merging.targetId);
    const merged = await merge.execute(source.id, merging.targetId);
    if (merged) {
      toast.show(`"${source.name}" foi mesclada em "${target?.name ?? merged.name}".`, 'success');
      setMerging(null);
      reload();
    } else
      setRowError({ id: source.id, message: merge.getErrors()[0] ?? 'Não foi possível mesclar.' });
  }

  return (
    <Card title="Etiquetas">
      <Muted>
        Etiquetas não diferenciam maiúsculas de minúsculas. Mesclar junta duas etiquetas numa só,
        sem duplicar.
      </Muted>
      {loading && <Loading />}
      <FormError message={error} />
      {!loading && !error && tags.length === 0 && (
        <EmptyState
          title="Nenhuma etiqueta"
          description="As etiquetas aparecem aqui assim que forem usadas numa automação."
        />
      )}
      {tags.map((tag) => {
        const editing = renaming?.id === tag.id;
        const mergingThis = merging?.id === tag.id;
        return (
          <TagRow key={tag.id}>
            <ColorInput
              type="color"
              aria-label={`Cor de ${tag.name}`}
              value={pendingColors[tag.id] ?? tag.color ?? '#808080'}
              onChange={(event) =>
                setPendingColors((current) => ({ ...current, [tag.id]: event.target.value }))
              }
              onBlur={() => {
                const picked = pendingColors[tag.id]?.toUpperCase();
                setPendingColors(({ [tag.id]: _discarded, ...rest }) => rest);
                if (picked && picked !== tag.color) void save(tag, { color: picked }, 'Cor salva.');
              }}
            />
            {editing ? (
              <Input
                aria-label={`Novo nome de ${tag.name}`}
                value={renaming.name}
                maxLength={30}
                autoFocus
                onChange={(event) => setRenaming({ id: tag.id, name: event.target.value })}
                onKeyDown={(event) => {
                  if (event.key === 'Enter')
                    void save(tag, { name: renaming.name }, 'Etiqueta renomeada.');
                  if (event.key === 'Escape') setRenaming(null);
                }}
              />
            ) : (
              <span>
                {tag.name}{' '}
                <Chip>
                  {tag.automationCount} {tag.automationCount === 1 ? 'automação' : 'automações'}
                </Chip>
              </span>
            )}
            <Actions>
              {editing ? (
                <>
                  <Button
                    size="sm"
                    aria-label="Salvar nome"
                    loading={update.loading}
                    onClick={() => save(tag, { name: renaming.name }, 'Etiqueta renomeada.')}
                  >
                    <Check size={13} />
                  </Button>
                  <Button size="sm" aria-label="Cancelar" onClick={() => setRenaming(null)}>
                    <X size={13} />
                  </Button>
                </>
              ) : (
                <>
                  <Button
                    size="sm"
                    aria-label={`Renomear ${tag.name}`}
                    title="Renomear"
                    onClick={() => setRenaming({ id: tag.id, name: tag.name })}
                  >
                    <Pencil size={13} />
                  </Button>
                  <Button
                    size="sm"
                    aria-label={`Mesclar ${tag.name}`}
                    title="Mesclar em outra etiqueta"
                    disabled={tags.length < 2}
                    onClick={() => setMerging(mergingThis ? null : { id: tag.id, targetId: '' })}
                  >
                    <GitMerge size={13} />
                  </Button>
                  {tag.color && (
                    <Button
                      size="sm"
                      aria-label={`Remover a cor de ${tag.name}`}
                      title="Remover a cor"
                      onClick={() => save(tag, { color: '' }, 'Cor removida.')}
                    >
                      <X size={13} />
                    </Button>
                  )}
                </>
              )}
            </Actions>
            {mergingThis && (
              <MergeRow>
                <span>
                  Mesclar <strong>{tag.name}</strong> em:
                </span>
                <Select
                  aria-label="Etiqueta de destino"
                  value={merging.targetId}
                  placeholder="Etiqueta que fica"
                  onChange={(event) => setMerging({ id: tag.id, targetId: event.target.value })}
                  options={tags
                    .filter((other) => other.id !== tag.id)
                    .map((other) => ({ value: other.id, label: other.name }))}
                />
                <Button
                  size="sm"
                  variant="primary"
                  disabled={!merging.targetId}
                  loading={merge.loading}
                  onClick={() => doMerge(tag)}
                >
                  Mesclar
                </Button>
                <Button size="sm" onClick={() => setMerging(null)}>
                  Cancelar
                </Button>
              </MergeRow>
            )}
            {rowError?.id === tag.id && <FormError message={rowError.message} />}
          </TagRow>
        );
      })}
    </Card>
  );
}
