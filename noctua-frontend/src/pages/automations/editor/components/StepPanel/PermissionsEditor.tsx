import { Button, Muted, Row, Stack, Toggle } from '../../../../../components/common';
import type { PermissionSet } from '../../../../../types/automation';
import { ListEditor } from './ListEditor';

interface PermissionsEditorProps {
  permissions: PermissionSet | null | undefined;
  onChange: (permissions: PermissionSet | null) => void;
}

const BLOCKED: PermissionSet = {
  writeFiles: false,
  deleteFiles: false,
  webAccess: false,
  allowedSites: [],
  allowedCommands: [],
  allowedMcpServers: [],
  pushCode: false,
};

// Permissões da etapa (RN-P01 e seguintes): leitura é sempre liberada; o resto precisa ser ligado.
export function PermissionsEditor({ permissions, onChange }: PermissionsEditorProps) {
  if (!permissions) {
    return (
      <Stack $gap={10}>
        <Muted>Esta etapa usa as permissões padrão do tipo de ação, definidas ao salvar.</Muted>
        <div>
          <Button size="sm" onClick={() => onChange(BLOCKED)}>
            Personalizar permissões
          </Button>
        </div>
      </Stack>
    );
  }

  const set = (patch: Partial<PermissionSet>) => onChange({ ...permissions, ...patch });
  const widened =
    permissions.deleteFiles || permissions.pushCode || permissions.allowedCommands.length > 0;

  return (
    <Stack $gap={12}>
      <Muted>Ler arquivos do espaço de trabalho é sempre permitido.</Muted>
      <Row>
        <Toggle
          label="Escrever arquivos"
          checked={permissions.writeFiles}
          onChange={(writeFiles) => set({ writeFiles })}
        />
        Criar e alterar arquivos
      </Row>
      <Row>
        <Toggle
          label="Apagar arquivos"
          checked={permissions.deleteFiles}
          onChange={(deleteFiles) => set({ deleteFiles })}
        />
        Apagar arquivos
      </Row>
      <Row>
        <Toggle
          label="Acessar a web"
          checked={permissions.webAccess}
          onChange={(webAccess) => set(webAccess ? { webAccess } : { webAccess, allowedSites: [] })}
        />
        Buscar e ler páginas na web
      </Row>
      {permissions.webAccess && (
        <ListEditor
          label="Sites liberados"
          hint="Vazio libera a busca em qualquer site."
          items={permissions.allowedSites}
          placeholder="exemplo.com"
          onChange={(allowedSites) => set({ allowedSites })}
        />
      )}
      <ListEditor
        label="Comandos liberados"
        hint="Só estes comandos podem ser executados."
        items={permissions.allowedCommands}
        placeholder="npm test"
        onChange={(allowedCommands) => set({ allowedCommands })}
      />
      <ListEditor
        label="Integrações (MCP) liberadas"
        items={permissions.allowedMcpServers}
        placeholder="nome-do-servidor"
        onChange={(allowedMcpServers) => set({ allowedMcpServers })}
      />
      <Row>
        <Toggle
          label="Enviar código"
          checked={permissions.pushCode}
          onChange={(pushCode) => set({ pushCode })}
        />
        Enviar código (push) e abrir PR
      </Row>
      {widened && (
        <Muted>Permissões ampliadas: confira o que esta etapa pode fazer antes de ativar.</Muted>
      )}
      <div>
        <Button size="sm" onClick={() => onChange(null)}>
          Voltar ao padrão do tipo
        </Button>
      </div>
    </Stack>
  );
}
