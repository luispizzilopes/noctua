import { useMemo, useState, type FormEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  DndContext,
  PointerSensor,
  closestCenter,
  useSensor,
  useSensors,
  type DragEndEvent,
} from '@dnd-kit/core';
import { SortableContext, arrayMove, verticalListSortingStrategy } from '@dnd-kit/sortable';
import { ListChecks, Plus } from 'lucide-react';
import {
  Button,
  CollectionTabs,
  ConfirmDialog,
  EmptyState,
  FormError,
  Loading,
  PageHeader,
  Stack,
  useToast,
  type TabbedItem,
} from '../../components/common';
import { TaskDetailModal } from '../../components/forms/TaskDetailModal/TaskDetailModal';
import { useTodoLists } from '../../hooks/useTodoLists';
import { useTodoItems, useTodoMutations } from '../../hooks/useTodoList';
import { useTodoSummaries } from '../../hooks/useTodoSummaries';
import type { TodoItemResponse } from '../../services/todo/todoService';
import { NameDialog } from '../boards/components/NameDialog/NameDialog';
import { ListsOverview } from './components/ListsOverview/ListsOverview';
import { DoneSection } from './components/DoneSection/DoneSection';
import { ListHeader } from './components/ListHeader/ListHeader';
import { TodoItemRow } from './components/TodoItemRow/TodoItemRow';
import { AddForm, Group, Hint, Items, Panel, SectionTitle } from './TodosPage.styles';

type Dialog =
  | { type: 'new-list' }
  | { type: 'delete-list' }
  | { type: 'item'; itemId: string }
  | { type: 'delete-item'; item: TodoItemResponse }
  | null;

export function TodosPage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const toast = useToast();
  const { lists, loading: loadingLists, reload: reloadLists } = useTodoLists();
  const { items, setItems, loading, error, refresh } = useTodoItems(id);
  const summaries = useTodoSummaries(lists);
  const m = useTodoMutations();
  const [dialog, setDialog] = useState<Dialog>(null);
  const [title, setTitle] = useState('');
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 5 } }));

  const ordered = useMemo(() => [...items].sort((a, b) => a.position - b.position), [items]);
  const pending = useMemo(() => ordered.filter((item) => item.status !== 'Completed'), [ordered]);
  // As concluídas mais recentes primeiro: é o que a pessoa quer conferir ao voltar à lista.
  const done = useMemo(
    () =>
      ordered
        .filter((item) => item.status === 'Completed')
        .sort((a, b) => (b.completedAtUtc ?? '').localeCompare(a.completedAtUtc ?? '')),
    [ordered],
  );

  const tabItems = useMemo<TabbedItem[]>(
    () =>
      lists.map((list) => {
        // A lista aberta usa os itens carregados (sempre em dia); as outras, o resumo.
        const summary =
          list.id === id && !loading
            ? { done: done.length, total: ordered.length }
            : summaries[list.id];
        return {
          id: list.id,
          name: list.name,
          progress: summary,
          meta: summary?.total === 0 ? 'Vazia' : undefined,
        };
      }),
    [lists, id, loading, done.length, ordered.length, summaries],
  );

  if (loadingLists) return <Loading />;
  if (lists.length === 0 && dialog?.type !== 'new-list') {
    return (
      <>
        <PageHeader title="Listas" />
        <EmptyState
          title="Nenhuma lista"
          description="Crie uma lista para receber tarefas das automações ou anotar as suas."
          action={
            <Button variant="primary" onClick={() => setDialog({ type: 'new-list' })}>
              Nova lista
            </Button>
          }
        />
      </>
    );
  }

  const current = lists.find((list) => list.id === id);
  const openItem =
    dialog?.type === 'item' ? items.find((item) => item.id === dialog.itemId) : undefined;

  async function handleAdd(event: FormEvent) {
    event.preventDefault();
    if (!id || !title.trim()) return;
    const created = await m.addItem.execute(id, {
      title: title.trim(),
      summary: null,
      labels: [],
      date: null,
      artifacts: [],
    });
    if (created) {
      setTitle('');
      refresh();
    }
  }

  async function handleToggle(item: TodoItemResponse) {
    if (!id) return;
    // O item muda de seção na hora; o servidor confirma e a lista é relida (também se der erro, para voltar ao real).
    const completing = item.status !== 'Completed';
    setItems(
      items.map((current) =>
        current.id === item.id
          ? {
              ...current,
              status: completing ? 'Completed' : 'Pending',
              completedAtUtc: completing ? new Date().toISOString() : null,
            }
          : current,
      ),
    );
    const updated = await m.toggleItem.execute(id, item.id);
    if (!updated) toast.show(m.toggleItem.error ?? 'Não foi possível alterar.', 'error');
    refresh();
  }

  async function handleDragEnd(event: DragEndEvent) {
    if (!id || !event.over || event.active.id === event.over.id) return;
    // Só as pendentes se arrastam, mas o servidor conta a posição entre todos os itens da lista.
    const from = ordered.findIndex((item) => item.id === event.active.id);
    const to = ordered.findIndex((item) => item.id === event.over?.id);
    if (from < 0 || to < 0) return;
    const reordered = arrayMove(ordered, from, to);
    // Atualização otimista; o servidor devolve a posição definitiva.
    setItems(reordered.map((item, index) => ({ ...item, position: index })));
    const moved = await m.moveItem.execute(id, String(event.active.id), to);
    if (!moved) {
      toast.show(m.moveItem.error ?? 'Não foi possível reordenar.', 'error');
      refresh();
    }
  }

  function openDetails(item: TodoItemResponse) {
    m.updateItem.reset();
    setDialog({ type: 'item', itemId: item.id });
  }

  if (!id) {
    return (
      <>
        <PageHeader
          title="Listas"
          subtitle="Tarefas das automações e as suas próprias. Escolha uma lista para abrir"
          actions={
            <Button variant="primary" onClick={() => setDialog({ type: 'new-list' })}>
              <Plus size={14} /> Nova lista
            </Button>
          }
        />
        <ListsOverview
          lists={lists}
          summaries={summaries}
          onOpen={(list) => navigate(`/todos/${list.id}`)}
          onCreate={() => setDialog({ type: 'new-list' })}
        />
        {dialog?.type === 'new-list' && (
          <NameDialog
            title="Nova lista"
            label="Nome"
            loading={m.createList.loading}
            error={m.createList.error}
            onClose={() => setDialog(null)}
            onSave={async (name) => {
              const created = await m.createList.execute(name);
              if (created) {
                setDialog(null);
                reloadLists();
                navigate(`/todos/${created.id}`);
              }
            }}
          />
        )}
      </>
    );
  }

  return (
    <>
      <PageHeader title="Listas" subtitle="Tarefas das automações e as suas próprias" />
      <Stack $gap={20}>
        <CollectionTabs
          title="Listas"
          icon={ListChecks}
          items={tabItems}
          activeId={id}
          createLabel="Nova lista"
          emptyText="Nenhuma lista ainda."
          onSelect={(listId) => navigate(`/todos/${listId}`)}
          onCreate={() => setDialog({ type: 'new-list' })}
          showAllLabel="Todas as listas"
          onShowAll={() => navigate('/todos')}
        />

        <Panel>
          {current && (
            <ListHeader
              name={current.name}
              pending={pending.length}
              done={done.length}
              onDelete={() => {
                m.removeList.reset();
                setDialog({ type: 'delete-list' });
              }}
            />
          )}

          <AddForm onSubmit={handleAdd}>
            <Plus size={18} aria-hidden="true" />
            <input
              aria-label="Nova tarefa"
              placeholder="Adicionar uma tarefa e apertar Enter"
              value={title}
              onChange={(event) => setTitle(event.target.value)}
            />
            <Button
              type="submit"
              variant="primary"
              loading={m.addItem.loading}
              disabled={!title.trim()}
            >
              Adicionar
            </Button>
          </AddForm>
          <FormError message={m.addItem.error ?? error} />

          {loading && items.length === 0 && <Loading />}

          {!loading && ordered.length === 0 && (
            <Hint>
              <strong>Esta lista está vazia</strong>
              Escreva a primeira tarefa acima. Os resultados das automações também chegam aqui.
            </Hint>
          )}

          {ordered.length > 0 && (
            <Group aria-label="A fazer">
              <SectionTitle>
                A fazer <span>{pending.length}</span>
              </SectionTitle>
              {pending.length === 0 ? (
                <Hint>
                  <strong>Nada pendente</strong>
                  Tudo o que estava nesta lista foi concluído.
                </Hint>
              ) : (
                <DndContext
                  sensors={sensors}
                  collisionDetection={closestCenter}
                  onDragEnd={handleDragEnd}
                >
                  <SortableContext
                    items={pending.map((item) => item.id)}
                    strategy={verticalListSortingStrategy}
                  >
                    <Items>
                      {pending.map((item) => (
                        <TodoItemRow
                          key={item.id}
                          item={item}
                          onToggle={handleToggle}
                          onOpen={openDetails}
                        />
                      ))}
                    </Items>
                  </SortableContext>
                </DndContext>
              )}
            </Group>
          )}

          <DoneSection items={done} onToggle={handleToggle} onOpen={openDetails} />
        </Panel>
      </Stack>

      {dialog?.type === 'new-list' && (
        <NameDialog
          title="Nova lista"
          label="Nome"
          loading={m.createList.loading}
          error={m.createList.error}
          onClose={() => setDialog(null)}
          onSave={async (name) => {
            const created = await m.createList.execute(name);
            if (created) {
              setDialog(null);
              reloadLists();
              navigate(`/todos/${created.id}`);
            }
          }}
        />
      )}
      {dialog?.type === 'delete-list' && id && (
        <ConfirmDialog
          title="Excluir lista"
          confirmLabel="Excluir"
          danger
          loading={m.removeList.loading}
          error={m.removeList.error}
          onConfirm={async () => {
            if ((await m.removeList.execute(id)) !== null) {
              setDialog(null);
              reloadLists();
              navigate('/todos', { replace: true });
            }
          }}
          onCancel={() => setDialog(null)}
        >
          Excluir a lista e todos os itens? Listas usadas por automações ativas não podem ser
          excluídas (RN-K04).
        </ConfirmDialog>
      )}
      {openItem && id && (
        <TaskDetailModal
          kind="todo-item"
          task={{
            id: openItem.id,
            title: openItem.title,
            summary: openItem.summary,
            labels: openItem.labels,
            date: openItem.date,
            artifacts: openItem.artifacts,
            runState: openItem.runState,
            automationId: openItem.automationId,
            runId: openItem.runId,
            recurrences: openItem.recurrences,
          }}
          saving={m.updateItem.loading}
          error={m.updateItem.error}
          onSave={async (payload) => {
            if (await m.updateItem.execute(id, openItem.id, payload)) {
              toast.show('Item salvo.', 'success');
              setDialog(null);
              refresh();
            }
          }}
          onDelete={() => setDialog({ type: 'delete-item', item: openItem })}
          onChanged={refresh}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'delete-item' && id && (
        <ConfirmDialog
          title="Excluir item"
          confirmLabel="Excluir"
          danger
          loading={m.removeItem.loading}
          error={m.removeItem.error}
          onConfirm={async () => {
            if ((await m.removeItem.execute(id, dialog.item.id)) !== null) {
              setDialog(null);
              refresh();
            }
          }}
          onCancel={() => setDialog(null)}
        >
          Excluir <strong>{dialog.item.title}</strong>?
        </ConfirmDialog>
      )}
    </>
  );
}
