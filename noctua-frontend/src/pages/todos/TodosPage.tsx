import { useEffect, useState, type FormEvent } from 'react';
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
import { Plus, Trash2 } from 'lucide-react';
import {
  Button,
  ConfirmDialog,
  EmptyState,
  FormError,
  Input,
  Loading,
  Muted,
  PageHeader,
  Row,
  Select,
  Stack,
  Toggle,
  useToast,
} from '../../components/common';
import { TaskDetailModal } from '../../components/forms/TaskDetailModal/TaskDetailModal';
import { useTodoLists } from '../../hooks/useTodoLists';
import { useTodoItems, useTodoMutations } from '../../hooks/useTodoList';
import type { TodoItemResponse } from '../../services/todo/todoService';
import { NameDialog } from '../boards/components/NameDialog/NameDialog';
import { TodoItemRow } from './components/TodoItemRow/TodoItemRow';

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
  const m = useTodoMutations();
  const [dialog, setDialog] = useState<Dialog>(null);
  const [title, setTitle] = useState('');
  const [showDone, setShowDone] = useState(true);
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 5 } }));

  useEffect(() => {
    if (!id && lists.length > 0) navigate(`/todos/${lists[0].id}`, { replace: true });
  }, [id, lists, navigate]);

  if (loadingLists) return <Loading />;
  if (lists.length === 0 && dialog?.type !== 'new-list') {
    return (
      <>
        <PageHeader title="TODO lists" />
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

  const ordered = [...items].sort((a, b) => a.position - b.position);
  const visible = showDone ? ordered : ordered.filter((item) => item.status !== 'Completed');
  const pending = ordered.filter((item) => item.status === 'Pending').length;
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
    const updated = await m.toggleItem.execute(id, item.id);
    if (updated) refresh();
    else toast.show(m.toggleItem.error ?? 'Não foi possível alterar.', 'error');
  }

  async function handleDragEnd(event: DragEndEvent) {
    if (!id || !event.over || event.active.id === event.over.id) return;
    const from = visible.findIndex((item) => item.id === event.active.id);
    const to = visible.findIndex((item) => item.id === event.over?.id);
    if (from < 0 || to < 0) return;
    const reordered = arrayMove(visible, from, to);
    // Atualização otimista; o servidor devolve a posição definitiva.
    setItems(reordered.map((item, index) => ({ ...item, position: index })));
    const moved = await m.moveItem.execute(id, String(event.active.id), to);
    if (!moved) {
      toast.show(m.moveItem.error ?? 'Não foi possível reordenar.', 'error');
      refresh();
    }
  }

  return (
    <>
      <PageHeader
        title="TODO lists"
        subtitle="Itens automáticos (das automações) e manuais."
        actions={
          <Row $wrap>
            <Select
              aria-label="Lista"
              value={id ?? ''}
              onChange={(event) => navigate(`/todos/${event.target.value}`)}
              options={lists.map((list) => ({ value: list.id, label: list.name }))}
            />
            <Button onClick={() => setDialog({ type: 'new-list' })}>
              <Plus size={14} /> Nova lista
            </Button>
            {id && (
              <Button
                variant="danger"
                aria-label="Excluir lista"
                onClick={() => {
                  m.removeList.reset();
                  setDialog({ type: 'delete-list' });
                }}
              >
                <Trash2 size={14} />
              </Button>
            )}
          </Row>
        }
      />
      <Stack $gap={12}>
        <form onSubmit={handleAdd}>
          <Row>
            <Input
              aria-label="Novo item"
              placeholder="Novo item"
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
          </Row>
        </form>
        <FormError message={m.addItem.error ?? error} />
        <Row>
          <Toggle label="Mostrar concluídos" checked={showDone} onChange={setShowDone} />
          <Muted>Mostrar concluídos · {pending} pendentes</Muted>
        </Row>
        {loading && items.length === 0 && <Loading />}
        {!loading && visible.length === 0 && <EmptyState title="Lista vazia" />}
        <DndContext sensors={sensors} collisionDetection={closestCenter} onDragEnd={handleDragEnd}>
          <SortableContext
            items={visible.map((item) => item.id)}
            strategy={verticalListSortingStrategy}
          >
            <Stack $gap={8}>
              {visible.map((item) => (
                <TodoItemRow
                  key={item.id}
                  item={item}
                  onToggle={handleToggle}
                  onOpen={(it) => {
                    m.updateItem.reset();
                    setDialog({ type: 'item', itemId: it.id });
                  }}
                />
              ))}
            </Stack>
          </SortableContext>
        </DndContext>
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
              const rest = lists.filter((list) => list.id !== id);
              reloadLists();
              navigate(rest[0] ? `/todos/${rest[0].id}` : '/todos', { replace: true });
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
