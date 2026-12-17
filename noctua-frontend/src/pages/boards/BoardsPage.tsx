import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  DndContext,
  PointerSensor,
  closestCorners,
  useSensor,
  useSensors,
  type DragEndEvent,
} from '@dnd-kit/core';
import { Pencil, Plus, Trash2 } from 'lucide-react';
import {
  Button,
  ConfirmDialog,
  EmptyState,
  FormError,
  Loading,
  PageHeader,
  Row,
  Select,
  useToast,
} from '../../components/common';
import { TaskDetailModal } from '../../components/forms/TaskDetailModal/TaskDetailModal';
import { useBoard, useBoardMutations } from '../../hooks/useBoard';
import { useBoards } from '../../hooks/useBoards';
import type { CardResponse, ColumnResponse } from '../../services/board/boardService';
import { cardsOfColumn, dropIndex, moveCardLocally } from '../../utils/kanban';
import { BoardColumn } from './components/BoardColumn/BoardColumn';
import { NameDialog } from './components/NameDialog/NameDialog';
import { Scroller } from './BoardsPage.styles';

type Dialog =
  | { type: 'new-board' }
  | { type: 'rename-board' }
  | { type: 'delete-board' }
  | { type: 'new-column' }
  | { type: 'rename-column'; column: ColumnResponse }
  | { type: 'delete-column'; column: ColumnResponse }
  | { type: 'card'; cardId: string }
  | { type: 'delete-card'; card: CardResponse }
  | null;

export function BoardsPage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const toast = useToast();
  const { boards, loading: loadingBoards, reload: reloadBoards } = useBoards();
  const view = useBoard(id);
  const m = useBoardMutations();
  const [dialog, setDialog] = useState<Dialog>(null);
  const [destination, setDestination] = useState('');
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 5 } }));

  // Sem quadro na rota: abre o primeiro.
  useEffect(() => {
    if (!id && boards.length > 0) navigate(`/boards/${boards[0].id}`, { replace: true });
  }, [id, boards, navigate]);

  if (loadingBoards) return <Loading />;
  if (boards.length === 0 && dialog?.type !== 'new-board') {
    return (
      <>
        <PageHeader title="Quadros" />
        <EmptyState
          title="Nenhum quadro"
          description="Crie um quadro para receber as tarefas das automações."
          action={
            <Button variant="primary" onClick={() => setDialog({ type: 'new-board' })}>
              Novo quadro
            </Button>
          }
        />
      </>
    );
  }

  const { board, cards } = view;
  const columns = board?.columns ?? [];
  const openCard =
    dialog?.type === 'card' ? cards.find((card) => card.id === dialog.cardId) : undefined;

  const fail = (message: string | null) =>
    toast.show(message ?? 'Não foi possível concluir.', 'error');

  async function handleDragEnd(event: DragEndEvent) {
    if (!board || !event.over) return;
    const movingId = String(event.active.id);
    const overId = String(event.over.id);
    const moving = cards.find((card) => card.id === movingId);
    if (!moving) return;

    const overCard = cards.find((card) => card.id === overId);
    const columnId = overCard ? overCard.columnId : overId.replace('col:', '');
    if (!columns.some((column) => column.id === columnId)) return;

    let index = dropIndex(cards, columnId, overCard ? overCard.id : null, movingId);
    // Arrastar para baixo na mesma coluna: o cartão cai depois daquele sobre o qual foi solto.
    if (overCard && moving.columnId === columnId) {
      const original = cardsOfColumn(cards, columnId).findIndex((card) => card.id === movingId);
      const target = cardsOfColumn(cards, columnId).findIndex((card) => card.id === overCard.id);
      if (original < target) index += 1;
    }

    view.setCards(moveCardLocally(cards, movingId, columnId, index));
    const moved = await m.moveCard.execute(board.id, movingId, columnId, index);
    if (!moved) {
      fail(m.moveCard.error);
      view.refreshCards();
    }
  }

  async function handleAddCard(columnId: string, title: string) {
    if (!board) return;
    const created = await m.createCard.execute(board.id, columnId, {
      title,
      summary: null,
      labels: [],
      date: null,
      artifacts: [],
    });
    if (created) view.refreshCards();
    else fail(m.createCard.error);
  }

  async function handleShift(column: ColumnResponse, direction: -1 | 1) {
    if (!board) return;
    const ids = columns.map((c) => c.id);
    const index = ids.indexOf(column.id);
    const target = index + direction;
    if (target < 0 || target >= ids.length) return;
    [ids[index], ids[target]] = [ids[target], ids[index]];
    const updated = await m.reorderColumns.execute(board.id, ids);
    if (updated) view.refreshBoard();
    else fail(m.reorderColumns.error);
  }

  async function handleDeleteBoard() {
    if (!board) return;
    const done = await m.remove.execute(board.id);
    if (done !== null) {
      toast.show('Quadro excluído.', 'success');
      setDialog(null);
      const rest = boards.filter((b) => b.id !== board.id);
      reloadBoards();
      navigate(rest[0] ? `/boards/${rest[0].id}` : '/boards', { replace: true });
    }
  }

  async function handleDeleteColumn(column: ColumnResponse) {
    if (!board) return;
    const done = await m.removeColumn.execute(board.id, column.id, destination || undefined);
    if (done !== null) {
      toast.show('Coluna removida.', 'success');
      setDialog(null);
      view.reload();
    }
  }

  return (
    <>
      <PageHeader
        title="Quadros"
        subtitle="Destino das tarefas das automações. Arraste os cartões entre as colunas."
        actions={
          <Row $wrap>
            <Select
              aria-label="Quadro"
              value={id ?? ''}
              onChange={(event) => navigate(`/boards/${event.target.value}`)}
              options={boards.map((b) => ({ value: b.id, label: b.name }))}
            />
            <Button onClick={() => setDialog({ type: 'new-board' })}>
              <Plus size={14} /> Novo quadro
            </Button>
            {board && (
              <>
                <Button
                  aria-label="Renomear quadro"
                  onClick={() => setDialog({ type: 'rename-board' })}
                >
                  <Pencil size={14} />
                </Button>
                <Button
                  variant="danger"
                  aria-label="Excluir quadro"
                  onClick={() => {
                    m.remove.reset();
                    setDialog({ type: 'delete-board' });
                  }}
                >
                  <Trash2 size={14} />
                </Button>
              </>
            )}
          </Row>
        }
      />
      {view.loading && !board && <Loading />}
      <FormError message={view.error} />
      {board && (
        <DndContext sensors={sensors} collisionDetection={closestCorners} onDragEnd={handleDragEnd}>
          <Scroller>
            {columns.map((column, index) => (
              <BoardColumn
                key={column.id}
                column={column}
                cards={cardsOfColumn(cards, column.id)}
                isFirst={index === 0}
                isLast={index === columns.length - 1}
                onOpenCard={(card) => {
                  m.updateCard.reset();
                  setDialog({ type: 'card', cardId: card.id });
                }}
                onAddCard={handleAddCard}
                onRename={(c) => setDialog({ type: 'rename-column', column: c })}
                onRemove={(c) => {
                  m.removeColumn.reset();
                  setDestination('');
                  setDialog({ type: 'delete-column', column: c });
                }}
                onShift={handleShift}
              />
            ))}
            <Button onClick={() => setDialog({ type: 'new-column' })}>
              <Plus size={14} /> Nova coluna
            </Button>
          </Scroller>
        </DndContext>
      )}

      {dialog?.type === 'new-board' && (
        <NameDialog
          title="Novo quadro"
          label="Nome"
          loading={m.create.loading}
          error={m.create.error}
          onClose={() => setDialog(null)}
          onSave={async (name) => {
            const created = await m.create.execute(name);
            if (created) {
              setDialog(null);
              reloadBoards();
              navigate(`/boards/${created.id}`);
            }
          }}
        />
      )}
      {dialog?.type === 'rename-board' && board && (
        <NameDialog
          title="Renomear quadro"
          label="Nome"
          initial={board.name}
          loading={m.rename.loading}
          error={m.rename.error}
          onClose={() => setDialog(null)}
          onSave={async (name) => {
            if (await m.rename.execute(board.id, name)) {
              setDialog(null);
              reloadBoards();
              view.refreshBoard();
            }
          }}
        />
      )}
      {dialog?.type === 'new-column' && board && (
        <NameDialog
          title="Nova coluna"
          label="Nome"
          loading={m.addColumn.loading}
          error={m.addColumn.error}
          onClose={() => setDialog(null)}
          onSave={async (name) => {
            if (await m.addColumn.execute(board.id, name)) {
              setDialog(null);
              view.refreshBoard();
            }
          }}
        />
      )}
      {dialog?.type === 'rename-column' && board && (
        <NameDialog
          title="Renomear coluna"
          label="Nome"
          initial={dialog.column.name}
          loading={m.renameColumn.loading}
          error={m.renameColumn.error}
          onClose={() => setDialog(null)}
          onSave={async (name) => {
            if (await m.renameColumn.execute(board.id, dialog.column.id, name)) {
              setDialog(null);
              view.refreshBoard();
            }
          }}
        />
      )}
      {dialog?.type === 'delete-board' && board && (
        <ConfirmDialog
          title="Excluir quadro"
          confirmLabel="Excluir"
          danger
          loading={m.remove.loading}
          error={m.remove.error}
          onConfirm={handleDeleteBoard}
          onCancel={() => setDialog(null)}
        >
          Excluir <strong>{board.name}</strong> e todos os cartões? Quadros usados por automações
          ativas não podem ser excluídos (RN-K04).
        </ConfirmDialog>
      )}
      {dialog?.type === 'delete-column' && (
        <ConfirmDialog
          title="Remover coluna"
          confirmLabel="Remover"
          danger
          loading={m.removeColumn.loading}
          error={m.removeColumn.error}
          onConfirm={() => handleDeleteColumn(dialog.column)}
          onCancel={() => setDialog(null)}
        >
          <Select
            label={`Para onde vão os cartões de "${dialog.column.name}"`}
            value={destination}
            onChange={(event) => setDestination(event.target.value)}
            options={[
              { value: '', label: 'Escolha a coluna de destino…' },
              ...columns
                .filter((c) => c.id !== dialog.column.id)
                .map((c) => ({ value: c.id, label: c.name })),
            ]}
          />
        </ConfirmDialog>
      )}
      {openCard && board && (
        <TaskDetailModal
          kind="card"
          task={{
            id: openCard.id,
            title: openCard.title,
            summary: openCard.summary,
            labels: openCard.labels,
            date: openCard.date,
            artifacts: openCard.artifacts,
            runState: openCard.runState,
            automationId: openCard.automationId,
            runId: openCard.runId,
            recurrences: openCard.recurrences,
          }}
          saving={m.updateCard.loading}
          error={m.updateCard.error}
          onSave={async (payload) => {
            if (await m.updateCard.execute(board.id, openCard.id, payload)) {
              toast.show('Cartão salvo.', 'success');
              setDialog(null);
              view.refreshCards();
            }
          }}
          onArchive={async () => {
            if ((await m.archiveCard.execute(board.id, openCard.id)) !== null) {
              setDialog(null);
              view.refreshCards();
            }
          }}
          onDelete={() => setDialog({ type: 'delete-card', card: openCard })}
          onChanged={view.refreshCards}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'delete-card' && board && (
        <ConfirmDialog
          title="Excluir cartão"
          confirmLabel="Excluir"
          danger
          loading={m.removeCard.loading}
          error={m.removeCard.error}
          onConfirm={async () => {
            if ((await m.removeCard.execute(board.id, dialog.card.id)) !== null) {
              setDialog(null);
              view.refreshCards();
            }
          }}
          onCancel={() => setDialog(null)}
        >
          Excluir <strong>{dialog.card.title}</strong>?
        </ConfirmDialog>
      )}
    </>
  );
}
