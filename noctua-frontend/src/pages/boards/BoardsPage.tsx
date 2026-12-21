import { useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { DndContext, DragOverlay } from '@dnd-kit/core';
import { Pencil, Plus, SquareKanban, Trash2 } from 'lucide-react';
import {
  Button,
  CollectionTabs,
  ConfirmDialog,
  EmptyState,
  FormError,
  Loading,
  PageHeader,
  Stack,
  Row,
  Select,
  useToast,
  type TabbedItem,
} from '../../components/common';
import { TaskDetailModal } from '../../components/forms/TaskDetailModal/TaskDetailModal';
import { useBoard, useBoardMutations } from '../../hooks/useBoard';
import { useKanbanDrag } from '../../hooks/useKanbanDrag';
import { useBoardSummaries } from '../../hooks/useBoardSummaries';
import { useBoards } from '../../hooks/useBoards';
import type { CardResponse, ColumnResponse } from '../../services/board/boardService';
import { cardsOfColumn } from '../../utils/kanban';
import { CardView } from './components/TaskCard/TaskCard';
import { BoardColumn } from './components/BoardColumn/BoardColumn';
import { BoardsOverview } from './components/BoardsOverview/BoardsOverview';
import { NameDialog } from './components/NameDialog/NameDialog';
import { BoardHead, Detail, Scroller } from './BoardsPage.styles';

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
  const summaries = useBoardSummaries(boards);
  const m = useBoardMutations();
  const [dialog, setDialog] = useState<Dialog>(null);
  const [destination, setDestination] = useState('');

  const { board, cards } = view;
  const columns = board?.columns ?? [];

  const fail = (message: string | null) =>
    toast.show(message ?? 'Não foi possível concluir.', 'error');

  // Hooks ficam antes de qualquer return antecipado: a ordem deles não pode mudar entre renders.
  const drag = useKanbanDrag({
    cards,
    columns,
    setCards: view.setCards,
    onCommit: async (cardId, columnId, index) => {
      if (!board) return;
      const moved = await m.moveCard.execute(board.id, cardId, columnId, index);
      if (!moved) {
        fail(m.moveCard.error);
        view.refreshCards();
      }
    },
  });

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

  const openCard =
    dialog?.type === 'card' ? cards.find((card) => card.id === dialog.cardId) : undefined;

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
      reloadBoards();
      navigate('/boards', { replace: true });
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

  const countColumns = (total: number) => `${total} ${total === 1 ? 'coluna' : 'colunas'}`;
  const tabItems: TabbedItem[] = boards.map((b) => ({
    id: b.id,
    name: b.name,
    meta: b.columns ? countColumns(b.columns.length) : undefined,
  }));

  if (!id) {
    return (
      <>
        <PageHeader
          title="Quadros"
          subtitle="Destino das tarefas das automações. Escolha um quadro para abrir"
          actions={
            <Button variant="primary" onClick={() => setDialog({ type: 'new-board' })}>
              <Plus size={14} /> Novo quadro
            </Button>
          }
        />
        <BoardsOverview
          boards={boards}
          summaries={summaries}
          onOpen={(item) => navigate(`/boards/${item.id}`)}
          onCreate={() => setDialog({ type: 'new-board' })}
        />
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
      </>
    );
  }

  return (
    <>
      <PageHeader
        title="Quadros"
        subtitle="Destino das tarefas das automações. Arraste os cartões entre as colunas"
      />
      <Stack $gap={20}>
        <CollectionTabs
          title="Quadros"
          icon={SquareKanban}
          items={tabItems}
          activeId={id}
          createLabel="Novo quadro"
          emptyText="Nenhum quadro ainda."
          onSelect={(boardId) => navigate(`/boards/${boardId}`)}
          onCreate={() => setDialog({ type: 'new-board' })}
          showAllLabel="Todos os quadros"
          onShowAll={() => navigate('/boards')}
        />
        <Detail>
          {board && (
            <BoardHead>
              <div>
                <h3>{board.name}</h3>
                <p>{countColumns(columns.length)}</p>
              </div>
              <Row $wrap>
                <Button onClick={() => setDialog({ type: 'new-column' })}>
                  <Plus size={14} /> Nova coluna
                </Button>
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
              </Row>
            </BoardHead>
          )}
          {view.loading && !board && <Loading />}
          <FormError message={view.error} />
          {board && (
            <DndContext
              sensors={drag.sensors}
              collisionDetection={drag.collisionDetection}
              onDragStart={drag.onDragStart}
              onDragOver={drag.onDragOver}
              onDragEnd={drag.onDragEnd}
              onDragCancel={drag.onDragCancel}
            >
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
              </Scroller>
              <DragOverlay
                dropAnimation={{ duration: 220, easing: 'cubic-bezier(0.22, 1, 0.36, 1)' }}
              >
                {drag.active ? <CardView card={drag.active} overlay /> : null}
              </DragOverlay>
            </DndContext>
          )}
        </Detail>
      </Stack>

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
