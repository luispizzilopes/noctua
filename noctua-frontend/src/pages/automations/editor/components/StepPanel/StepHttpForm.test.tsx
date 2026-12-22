import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { HttpPreviewResult } from '../../../../../services/httpStep/httpStepService';
import { emptyHttp, type StepDocument } from '../../../../../types/automation';
import { StepHttpForm } from './StepHttpForm';
import { StepPanel } from './StepPanel';

const state = vi.hoisted(() => ({
  secrets: [{ name: 'API_TOKEN' }, { name: 'GH_TOKEN' }],
  hosts: [] as string[],
  preview: vi.fn(),
}));

vi.mock('../../../../../hooks/useSecrets', () => ({
  useSecrets: () => ({ secrets: state.secrets, loading: false, error: null, reload: vi.fn() }),
}));

vi.mock('../../../../../hooks/useSettings', () => ({
  useHttpHosts: () => ({ hosts: state.hosts, loading: false, error: null }),
}));

vi.mock('../../../../../hooks/useHttpStep', () => ({
  useHttpPreview: () => ({
    execute: state.preview,
    loading: false,
    error: null,
    errors: [],
    getErrors: () => [],
    reset: vi.fn(),
  }),
}));

vi.mock('../../../../../hooks/useWorkspaces', () => ({
  useWorkspaceMutations: () => ({
    create: { execute: vi.fn(), loading: false, error: null, reset: vi.fn() },
  }),
}));

const base: StepDocument = {
  key: 'criar',
  name: 'Criar',
  instruction: '',
  actionType: 'Http',
  http: { ...emptyHttp(), url: 'https://api.exemplo.com/jobs' },
};

function renderForm(step: StepDocument = base, errors?: Record<string, string>) {
  const onChange = vi.fn();
  render(
    <MemoryRouter>
      <StepHttpForm step={step} steps={[step]} variables={[]} errors={errors} onChange={onChange} />
    </MemoryRouter>,
  );
  return onChange;
}

// O Select é um combobox próprio: abre e escolhe pelo texto da opção.
async function choose(name: string | RegExp, option: string | RegExp) {
  await userEvent.click(screen.getByRole('combobox', { name }));
  await userEvent.click(screen.getByRole('option', { name: option }));
}

describe('StepHttpForm', () => {
  beforeEach(() => {
    state.hosts = [];
    state.preview.mockReset();
  });

  it('monta uma requisição POST com header e body JSON', async () => {
    const onChange = renderForm();

    await choose('Método', 'POST');
    expect(onChange).toHaveBeenLastCalledWith({
      http: expect.objectContaining({ method: 'Post', url: 'https://api.exemplo.com/jobs' }),
    });

    await userEvent.click(screen.getByRole('button', { name: /Adicionar header/ }));
    expect(onChange).toHaveBeenLastCalledWith({
      http: expect.objectContaining({ headers: [{ name: '', value: '' }] }),
    });
  });

  it('com POST na etapa, edita o body JSON e troca o formato', async () => {
    const onChange = renderForm({
      ...base,
      http: { ...base.http!, method: 'Post', body: { kind: 'Json', text: '{}', form: null } },
    });

    await userEvent.click(screen.getByRole('tab', { name: 'Body' }));
    const content = screen.getByRole('textbox', { name: 'Conteúdo' });
    await userEvent.type(content, 'x');

    expect(onChange).toHaveBeenLastCalledWith({
      http: expect.objectContaining({ body: { kind: 'Json', text: '{}x', form: null } }),
    });

    await choose('Formato do body', /Formulário/);
    expect(onChange).toHaveBeenLastCalledWith({
      http: expect.objectContaining({ body: { kind: 'Form', form: [], text: null } }),
    });
  });

  it('GET não aceita body e avisa', async () => {
    renderForm();

    await userEvent.click(screen.getByRole('tab', { name: 'Body' }));

    expect(screen.getByText('O método GET não aceita body.')).toBeTruthy();
  });

  it('o seletor de segredos mostra só nomes e insere {segredos.NOME}, nunca um valor', async () => {
    const onChange = renderForm({
      ...base,
      http: { ...base.http!, headers: [{ name: 'Authorization', value: 'Bearer ' }] },
    });

    await userEvent.click(screen.getByRole('combobox', { name: 'Header 1: inserir segredo' }));
    const options = screen.getAllByRole('option').map((option) => option.textContent);
    expect(options).toEqual(['API_TOKEN', 'GH_TOKEN']);
    await userEvent.click(screen.getByRole('option', { name: 'API_TOKEN' }));

    expect(onChange).toHaveBeenLastCalledWith({
      http: expect.objectContaining({
        headers: [{ name: 'Authorization', value: 'Bearer {segredos.API_TOKEN}' }],
      }),
    });
  });

  it('avisa quando a validação de TLS está desligada', () => {
    renderForm({ ...base, http: { ...base.http!, verifyTls: false } });

    expect(screen.getByText('Validação do certificado TLS desligada')).toBeTruthy();
  });

  it('avisa quando o destino é de rede interna e não está liberado; liberado, o aviso some', () => {
    renderForm({ ...base, http: { ...base.http!, url: 'http://localhost:3000/health' } });
    expect(screen.getByText('Destino fora da lista de hosts permitidos')).toBeTruthy();
    expect(screen.getByText(/localhost:3000 é de rede interna/)).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Configurações' }).getAttribute('href')).toBe(
      '/settings',
    );
  });

  it('não avisa de destino público nem de host liberado', () => {
    state.hosts = ['localhost:3000'];
    renderForm({ ...base, http: { ...base.http!, url: 'http://localhost:3000/health' } });
    expect(screen.queryByText('Destino fora da lista de hosts permitidos')).toBeNull();
  });

  it('mostra os erros da API ligados ao campo e à referência', () => {
    renderForm(base, {
      'http.url': 'Só os esquemas http e https são aceitos na URL.',
      http: 'A etapa "Criar" referencia o campo "nada" de "Antes", que ela não produz.',
    });

    expect(screen.getByText('Só os esquemas http e https são aceitos na URL.')).toBeTruthy();
    expect(screen.getByRole('alert').textContent).toContain('referencia o campo "nada"');
  });

  it('só oferece repetir em POST e PATCH', async () => {
    renderForm();
    expect(screen.queryByRole('switch', { name: 'Repetir também em falha temporária' })).toBeNull();

    document.body.innerHTML = '';
    renderForm({ ...base, http: { ...base.http!, method: 'Post' } });
    expect(screen.getByRole('switch', { name: 'Repetir também em falha temporária' })).toBeTruthy();
  });
});

describe('Testar requisição', () => {
  const result: HttpPreviewResult = {
    request: {
      method: 'POST',
      url: 'https://api.exemplo.com/jobs?t=••••',
      headers: [{ name: 'Authorization', value: 'Bearer ••••' }],
      body: '{"a":1}',
    },
    response: {
      status: 201,
      headers: [{ name: 'Set-Cookie', value: '••••' }],
      body: '{"id":"42"}',
      truncated: false,
      durationMs: 18,
      accepted: true,
    },
    failure: null,
  };

  beforeEach(() => {
    state.preview.mockReset();
    state.preview.mockResolvedValue(result);
  });

  it('GET envia direto e mostra request e response mascarados', async () => {
    renderForm();

    await userEvent.click(screen.getByRole('button', { name: /Testar requisição/ }));
    const dialog = screen.getByRole('dialog', { name: /Testar requisição/ });
    await userEvent.click(within(dialog).getByRole('button', { name: 'Enviar teste' }));

    expect(state.preview).toHaveBeenCalledWith(
      expect.objectContaining({
        confirmed: false,
        http: expect.objectContaining({ method: 'Get' }),
      }),
    );
    expect(await within(dialog).findByText('Bearer ••••', { exact: false })).toBeTruthy();
    expect(within(dialog).getByText('{"id":"42"}')).toBeTruthy();
    expect(within(dialog).getByText(/201 · 18 ms/)).toBeTruthy();
  });

  it('POST pede confirmação com método e host antes de enviar', async () => {
    renderForm({ ...base, http: { ...base.http!, method: 'Post' } });

    await userEvent.click(screen.getByRole('button', { name: /Testar requisição/ }));
    await userEvent.click(screen.getByRole('button', { name: 'Enviar teste' }));

    expect(state.preview).not.toHaveBeenCalled();
    const confirm = screen.getByRole('dialog', { name: 'Enviar a requisição?' });
    expect(confirm.textContent).toContain('POST para api.exemplo.com:443');

    await userEvent.click(within(confirm).getByRole('button', { name: 'Enviar POST' }));
    expect(state.preview).toHaveBeenCalledWith(expect.objectContaining({ confirmed: true }));
  });

  it('pede valores de exemplo para variáveis e etapas citadas e confere o JSON', async () => {
    renderForm({
      ...base,
      http: { ...base.http!, url: 'https://api.exemplo.com/{tema}/{etapas.antes.corpo.id}' },
    });

    await userEvent.click(screen.getByRole('button', { name: /Testar requisição/ }));
    await userEvent.type(screen.getByRole('textbox', { name: 'Variável {tema}' }), 'metas');
    const sample = screen.getByRole('textbox', { name: /Retorno de exemplo de antes/ });
    await userEvent.clear(sample);
    await userEvent.type(sample, '{{"corpo":{{"id":"42"}}');
    await userEvent.click(screen.getByRole('button', { name: 'Enviar teste' }));

    expect(state.preview).toHaveBeenCalledWith(
      expect.objectContaining({
        variables: { tema: 'metas' },
        steps: { antes: { corpo: { id: '42' } } },
      }),
    );
  });

  it('JSON de exemplo inválido não envia nada', async () => {
    renderForm({
      ...base,
      http: { ...base.http!, url: 'https://api.exemplo.com/{etapas.antes.corpo.id}' },
    });

    await userEvent.click(screen.getByRole('button', { name: /Testar requisição/ }));
    const sample = screen.getByRole('textbox', { name: /Retorno de exemplo de antes/ });
    await userEvent.clear(sample);
    await userEvent.type(sample, 'isto não é json');
    await userEvent.click(screen.getByRole('button', { name: 'Enviar teste' }));

    expect(state.preview).not.toHaveBeenCalled();
    expect(screen.getByText(/não é um JSON válido/)).toBeTruthy();
  });

  it('destino bloqueado volta como falha, sem resposta', async () => {
    state.preview.mockResolvedValue({
      request: result.request,
      response: null,
      failure: {
        kind: 'Configuration',
        message: 'O destino 10.0.0.5:80 é de rede interna e não é permitido.',
      },
    });
    renderForm({ ...base, http: { ...base.http!, url: 'http://10.0.0.5/' } });

    await userEvent.click(screen.getByRole('button', { name: /Testar requisição/ }));
    await userEvent.click(screen.getByRole('button', { name: 'Enviar teste' }));

    expect(await screen.findByText(/não é permitido/)).toBeTruthy();
    expect(screen.queryByLabelText('Resposta recebida')).toBeNull();
  });
});

describe('StepPanel com o tipo HTTP', () => {
  function renderPanel(step: StepDocument) {
    const onChange = vi.fn();
    render(
      <MemoryRouter>
        <StepPanel
          step={step}
          steps={[step]}
          profiles={[]}
          workspaces={[]}
          destinations={[]}
          isStart
          variables={[]}
          onWorkspacesChanged={vi.fn()}
          onChange={onChange}
          onRename={vi.fn()}
          onRemove={vi.fn()}
        />
      </MemoryRouter>,
    );
    return onChange;
  }

  it('escolher o tipo HTTP cria a requisição vazia e limpa e-mail', async () => {
    const onChange = renderPanel({ key: 'a', name: 'A', instruction: 'x', actionType: 'Free' });

    await userEvent.click(screen.getByRole('combobox', { name: 'Tipo de ação' }));
    await userEvent.click(screen.getByRole('option', { name: 'HTTP' }));

    expect(onChange).toHaveBeenCalledWith(
      expect.objectContaining({
        actionType: 'Http',
        email: null,
        http: expect.objectContaining({ method: 'Get', url: '', verifyTls: true }),
      }),
    );
  });

  it('o painel da etapa HTTP mostra a requisição e esconde modelo, espaço e permissões', () => {
    renderPanel(base);

    expect(screen.getByRole('textbox', { name: /^URL/ })).toBeTruthy();
    expect(screen.queryByText('Perfil de modelo')).toBeNull();
    expect(screen.queryByText('Espaço de trabalho')).toBeNull();
    expect(screen.queryByRole('button', { name: /Importar pasta/ })).toBeNull();
    expect(screen.queryByRole('tab', { name: 'Permissões' })).toBeNull();
    expect(screen.getByRole('tab', { name: 'Retorno' })).toBeTruthy();
  });

  it('sair do tipo HTTP descarta a requisição', async () => {
    const onChange = renderPanel(base);

    await userEvent.click(screen.getByRole('combobox', { name: 'Tipo de ação' }));
    await userEvent.click(screen.getByRole('option', { name: 'Livre' }));

    expect(onChange).toHaveBeenCalledWith(
      expect.objectContaining({ actionType: 'Free', http: null }),
    );
  });
});
