import { useEffect, useState, type FormEvent } from 'react';
import { FolderOpen, GitBranch } from 'lucide-react';
import {
  Button,
  Chip,
  FormError,
  FormGrid,
  Input,
  Modal,
  Select,
  Stack,
  Textarea,
} from '../../common';
import { useOperatingSystem } from '../../../contexts/InstanceContext';
import { useWorkspacePicker } from '../../../hooks/useWorkspaces';
import { fileManagerName, pathExample } from '../../../utils/pathExample';
import type {
  LocalChangesPolicy,
  WorkspacePathInfo,
  WorkspacePayload,
  WorkspaceResponse,
} from '../../../services/workspace/workspaceService';

interface WorkspaceFormModalProps {
  workspace: WorkspaceResponse | null;
  saving: boolean;
  error: string | null;
  onSave: (payload: WorkspacePayload) => void;
  onClose: () => void;
}

const POLICIES = [
  { value: 'IsolatedCopy', label: 'Trabalhar em cópia isolada (recomendado)' },
  { value: 'Fail', label: 'Falhar se houver alterações locais' },
];

export function WorkspaceFormModal({
  workspace,
  saving,
  error,
  onSave,
  onClose,
}: WorkspaceFormModalProps) {
  const operatingSystem = useOperatingSystem();
  const [name, setName] = useState(workspace?.name ?? '');
  const [path, setPath] = useState(workspace?.path ?? '');
  const [description, setDescription] = useState(workspace?.description ?? '');
  const [baseBranch, setBaseBranch] = useState(workspace?.baseBranch ?? '');
  const [policy, setPolicy] = useState<LocalChangesPolicy>(
    workspace?.localChangesPolicy ?? 'IsolatedCopy',
  );

  const { pick, inspect } = useWorkspacePicker();
  const [info, setInfo] = useState<WorkspacePathInfo | null>(null);

  // Confere a pasta (com .git é repositório) e preenche o que dá para deduzir.
  async function inspectPath(value: string, fillDefaults: boolean) {
    const found = value.trim() ? await inspect.execute(value.trim()) : null;
    setInfo(found);
    if (!found || !fillDefaults) return;
    setPath(found.path);
    setName((current) => current.trim() || found.suggestedName);
    setBaseBranch(found.kind === 'Repository' ? (found.defaultBranch ?? '') : '');
  }

  async function handlePick() {
    const picked = await pick.execute();
    if (picked?.path) await inspectPath(picked.path, true);
  }

  // Ao editar, já mostra se a pasta é repositório.
  useEffect(() => {
    if (workspace) void inspectPath(workspace.path, false);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const isRepository = info?.kind === 'Repository';

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSave({
      name: name.trim(),
      path: path.trim(),
      description: description.trim() || null,
      baseBranch: baseBranch.trim() || null,
      localChangesPolicy: policy,
    });
  }

  return (
    <Modal
      title={workspace ? 'Editar espaço de trabalho' : 'Novo espaço de trabalho'}
      onClose={onClose}
    >
      <form onSubmit={handleSubmit}>
        <Stack $gap={12}>
          <Input label="Nome" value={name} onChange={(e) => setName(e.target.value)} required />
          <Stack $gap={8}>
            <Button onClick={handlePick} loading={pick.loading}>
              <FolderOpen size={14} /> Escolher pasta…
            </Button>
            <Input
              label="Pasta"
              value={path}
              onChange={(e) => {
                setPath(e.target.value);
                setInfo(null);
              }}
              onBlur={() => path.trim() && !info && void inspectPath(path, true)}
              placeholder={pathExample(operatingSystem)}
              error={inspect.error ?? pick.error ?? undefined}
              hint={`Escolha no ${fileManagerName(operatingSystem)} ou digite o caminho. Com .git, a pasta é um repositório. Pastas sensíveis (pessoal, chaves, sistema) são recusadas.`}
              required
            />
            {info && (
              <div>
                <Chip tone={isRepository ? 'accent' : 'muted'}>
                  {isRepository ? (
                    <>
                      <GitBranch size={12} /> Repositório git
                    </>
                  ) : (
                    'Pasta comum'
                  )}
                </Chip>
              </div>
            )}
          </Stack>
          <Textarea
            label="Descrição"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
          <FormGrid>
            {isRepository && info.branches.length > 0 ? (
              <Select
                label="Branch base"
                value={baseBranch || (info.defaultBranch ?? '')}
                onChange={(e) => setBaseBranch(e.target.value)}
                options={info.branches.map((branch) => ({ value: branch, label: branch }))}
              />
            ) : (
              <Input
                label="Branch base"
                value={baseBranch}
                onChange={(e) => setBaseBranch(e.target.value)}
                placeholder="main"
                disabled={!isRepository}
                hint="Só para repositórios."
              />
            )}
            <Select
              label="Alterações locais"
              value={policy}
              onChange={(e) => setPolicy(e.target.value as LocalChangesPolicy)}
              options={POLICIES}
            />
          </FormGrid>
          <FormError message={error} />
          <Stack $gap={8}>
            <Button
              type="submit"
              variant="primary"
              loading={saving}
              disabled={!name.trim() || !path.trim()}
            >
              Salvar
            </Button>
            <Button onClick={onClose}>Cancelar</Button>
          </Stack>
        </Stack>
      </form>
    </Modal>
  );
}
