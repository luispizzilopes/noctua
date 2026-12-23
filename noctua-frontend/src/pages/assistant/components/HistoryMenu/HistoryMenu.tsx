import { Fragment, useEffect, useState } from 'react';
import { createPortal } from 'react-dom';
import { History, Pencil, Trash2, X } from 'lucide-react';
import { Button, ConfirmDialog, FormError, Input, Modal } from '../../../../components/common';
import type { ConversationSummary } from '../../../../services/assistant/assistantService';
import { formatRelative } from '../../../../utils/formatters';
import {
  Actions,
  Backdrop,
  Drawer,
  Empty,
  Header,
  IconButton,
  Item,
  Items,
  Open,
} from './HistoryMenu.styles';

interface HistoryMenuProps {
  conversations: ConversationSummary[];
  activeId: string | null;
  loading: boolean;
  error: string | null;
  disabled: boolean;
  onOpen: (id: string) => void;
  onRename: (id: string, title: string) => Promise<boolean>;
  onDelete: (id: string) => Promise<boolean>;
  renameError: string | null;
  deleteError: string | null;
}

// O histórico das conversas gravadas (RN-I14), numa gaveta que abre pelo botão "Histórico": abrir, renomear e excluir. Excluir não
// mexe nas automações que a conversa criou ou editou.
export function HistoryMenu({
  conversations,
  activeId,
  loading,
  error,
  disabled,
  onOpen,
  onRename,
  onDelete,
  renameError,
  deleteError,
}: HistoryMenuProps) {
  const [open, setOpen] = useState(false);
  const [renaming, setRenaming] = useState<ConversationSummary | null>(null);
  const [title, setTitle] = useState('');
  const [deleting, setDeleting] = useState<ConversationSummary | null>(null);
  const [busy, setBusy] = useState(false);

  // Fecha com Esc; os diálogos de renomear e excluir têm o próprio fechamento.
  useEffect(() => {
    if (!open || renaming || deleting) return;
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && setOpen(false);
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [open, renaming, deleting]);

  async function confirmRename() {
    if (!renaming || !title.trim()) return;
    setBusy(true);
    if (await onRename(renaming.id, title.trim())) setRenaming(null);
    setBusy(false);
  }

  async function confirmDelete() {
    if (!deleting) return;
    setBusy(true);
    if (await onDelete(deleting.id)) setDeleting(null);
    setBusy(false);
  }

  return (
    <Fragment>
      <Button
        aria-haspopup="true"
        aria-expanded={open}
        disabled={disabled}
        onClick={() => setOpen((current) => !current)}
      >
        <History size={14} /> Histórico
      </Button>

      {open &&
        createPortal(
          <>
            <Backdrop onMouseDown={() => setOpen(false)} />
            <Drawer aria-label="Histórico de conversas">
              <Header>
                Histórico
                <IconButton
                  type="button"
                  aria-label="Fechar histórico"
                  onClick={() => setOpen(false)}
                >
                  <X size={16} />
                </IconButton>
              </Header>
              <FormError message={error} />
              {!loading && conversations.length === 0 && <Empty>Nenhuma conversa ainda.</Empty>}
              <Items>
                {conversations.map((conversation) => (
                  <Item key={conversation.id} $active={conversation.id === activeId}>
                    <Open
                      type="button"
                      aria-current={conversation.id === activeId ? 'true' : undefined}
                      onClick={() => {
                        setOpen(false);
                        onOpen(conversation.id);
                      }}
                    >
                      <strong>{conversation.title}</strong>
                      <span>
                        {conversation.targetAutomationId
                          ? (conversation.targetAutomationName ?? 'Automação excluída')
                          : 'Nova automação'}
                        {' · '}
                        {formatRelative(conversation.updatedAtUtc)}
                      </span>
                    </Open>
                    <Actions>
                      <IconButton
                        type="button"
                        aria-label={`Renomear ${conversation.title}`}
                        onClick={() => {
                          setTitle(conversation.title);
                          setRenaming(conversation);
                        }}
                      >
                        <Pencil size={14} />
                      </IconButton>
                      <IconButton
                        type="button"
                        aria-label={`Excluir ${conversation.title}`}
                        onClick={() => setDeleting(conversation)}
                      >
                        <Trash2 size={14} />
                      </IconButton>
                    </Actions>
                  </Item>
                ))}
              </Items>
            </Drawer>
          </>,
          document.body,
        )}

      {/* Fora do cabeçalho da página: o estilo dele aumentaria o título do diálogo (h2 de 24px). */}
      {createPortal(
        <>
          {renaming && (
            <Modal
              title="Renomear conversa"
              onClose={() => setRenaming(null)}
              actions={
                <>
                  <Button onClick={() => setRenaming(null)}>Cancelar</Button>
                  <Button
                    variant="primary"
                    loading={busy}
                    disabled={!title.trim()}
                    onClick={confirmRename}
                  >
                    Salvar
                  </Button>
                </>
              }
            >
              <Input
                label="Título"
                value={title}
                maxLength={120}
                onChange={(event) => setTitle(event.target.value)}
              />
              <FormError message={renameError} />
            </Modal>
          )}

          {deleting && (
            <ConfirmDialog
              title="Excluir conversa"
              confirmLabel="Excluir"
              danger
              loading={busy}
              error={deleteError}
              onConfirm={confirmDelete}
              onCancel={() => setDeleting(null)}
            >
              A conversa “{deleting.title}” será apagada. As automações que ela criou ou editou
              continuam como estão.
            </ConfirmDialog>
          )}
        </>,
        document.body,
      )}
    </Fragment>
  );
}
