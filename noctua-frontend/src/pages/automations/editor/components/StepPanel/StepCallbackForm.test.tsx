import { fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../../../../components/common';
import { StepPanel } from './StepPanel';
import {
  emptyCallback,
  emptyHttp,
  type StepCallback,
  type StepDocument,
} from '../../../../../types/automation';
import { exampleCallbackUrl, StepCallbackForm, usesCallbackMarker } from './StepCallbackForm';

const state = vi.hoisted(() => ({
  publicBaseUrl: null as string | null,
  secrets: [{ name: 'ASSINATURA' }, { name: 'API_TOKEN' }] as { name: string }[],
}));

vi.mock('../../../../../hooks/useSecrets', () => ({
  useSecrets: () => ({ secrets: state.secrets, loading: false, error: null, reload: vi.fn() }),
}));

vi.mock('../../../../../hooks/useSettings', () => ({
  useHttpHosts: () => ({ hosts: [], loading: false, error: null }),
  useCallbackSettings: () => ({
    settings: {
      publicBaseUrl: state.publicBaseUrl,
      localBaseUrl: 'http://127.0.0.1:15000',
      maxBodyBytes: 1048576,
      maxPerTokenPerMinute: 10,
      maxPerOriginPerMinute: 60,
      defaultDeadlineMinutes: 1440,
      maxDeadlineMinutes: 43200,
    },
    loading: false,
    error: null,
  }),
}));

vi.mock('../../../../../hooks/useHttpStep', () => ({
  useHttpPreview: () => ({
    execute: vi.fn(),
    loading: false,
    error: null,
    errors: [],
    getErrors: () => [],
    reset: vi.fn(),
  }),
}));

const callback = (patch: Partial<StepCallback> = {}): StepCallback => ({
  ...emptyCallback(),
  request: {
    ...emptyHttp(),
    method: 'Post',
    url: 'https://api.exemplo.com/jobs',
    body: { kind: 'Json', text: '{"callback":"{callback.url}"}' },
  },
  ...patch,
});

const stepWith = (
  patch: Partial<StepDocument> = {},
  callbackPatch: Partial<StepCallback> = {},
): StepDocument => ({
  key: 'relatorio',
  name: 'Relatório',
  instruction: '',
  actionType: 'HttpCallback',
  callback: callback(callbackPatch),
  ...patch,
});

function renderForm(step: StepDocument, errors?: Record<string, string>) {
  const onChange = vi.fn();
  render(
    <MemoryRouter>
      <ToastProvider>
        <StepCallbackForm
          step={step}
          steps={[step]}
          variables={[]}
          errors={errors}
          maxRepeatItems={step.repeat?.maxItems ?? undefined}
          onChange={onChange}
        />
      </ToastProvider>
    </MemoryRouter>,
  );
  return onChange;
}

const lastCallback = (onChange: ReturnType<typeof vi.fn>): StepCallback =>
  onChange.mock.lastCall![0].callback;

describe('StepCallbackForm', () => {
  beforeEach(() => {
    state.publicBaseUrl = null;
    state.secrets = [{ name: 'ASSINATURA' }, { name: 'API_TOKEN' }];
  });

  it('reconhece os marcadores do callback em qualquer texto da requisição', () => {
    expect(usesCallbackMarker(callback().request)).toBe(true);
    expect(usesCallbackMarker({ ...emptyHttp(), url: 'https://x.com/?t={callback.token}' })).toBe(
      true,
    );
    expect(usesCallbackMarker({ ...emptyHttp(), url: 'https://x.com' })).toBe(false);
  });

  it('monta o endereço de exemplo com a URL pública, ou com o endereço local', () => {
    expect(exampleCallbackUrl('https://abc.ngrok.app/')).toBe(
      'https://abc.ngrok.app/api/v1/callbacks/<token>',
    );
    renderForm(stepWith());

    expect(screen.getByLabelText('Endereço de exemplo do callback').textContent).toBe(
      'http://127.0.0.1:15000/api/v1/callbacks/<token>',
    );
  });

  it('com URL pública, o exemplo a usa e o aviso de endereço local some', () => {
    state.publicBaseUrl = 'https://abc.ngrok.app';
    renderForm(stepWith());

    expect(screen.getByLabelText('Endereço de exemplo do callback').textContent).toBe(
      'https://abc.ngrok.app/api/v1/callbacks/<token>',
    );
    expect(screen.queryByText('Sem URL pública configurada')).toBeNull();
  });

  it('avisa quando falta a URL pública e recomenda o polling', () => {
    renderForm(stepWith());

    expect(screen.getByText('Sem URL pública configurada')).toBeTruthy();
    expect(screen.getByText(/prefira a etapa|use o polling/)).toBeTruthy();
  });

  it('avisa quando a requisição não usa nenhum marcador do callback, sem impedir de salvar', () => {
    renderForm(
      stepWith(
        {},
        { request: { ...emptyHttp(), method: 'Post', url: 'https://api.exemplo.com/jobs' } },
      ),
    );

    expect(screen.getByText('Nenhum marcador do callback na requisição')).toBeTruthy();
    expect(screen.getByText(/precisa já ter o callback configurado/)).toBeTruthy();
  });

  it('com marcador, o aviso de marcador some', () => {
    renderForm(stepWith());

    expect(screen.queryByText('Nenhum marcador do callback na requisição')).toBeNull();
  });

  it('o botão insere o marcador no corpo existente', async () => {
    const onChange = renderForm(stepWith());

    await userEvent.click(
      screen.getByRole('button', { name: 'Inserir {callback.token} no corpo' }),
    );

    expect(lastCallback(onChange).request.body?.text).toBe(
      '{"callback":"{callback.url}"}{callback.token}',
    );
  });

  it('sem corpo, o botão cria um JSON com o endereço e passa GET para POST', async () => {
    const onChange = renderForm(
      stepWith({}, { request: { ...emptyHttp(), method: 'Get', url: 'https://api.exemplo.com' } }),
    );

    await userEvent.click(screen.getByRole('button', { name: 'Inserir {callback.url} no corpo' }));

    const request = lastCallback(onChange).request;
    expect(request.method).toBe('Post');
    expect(request.body?.kind).toBe('Json');
    expect(request.body?.text).toContain('{callback.url}');
  });

  it('o botão copia o endereço de exemplo', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    renderForm(stepWith());

    await userEvent.click(screen.getByRole('button', { name: 'Copiar endereço de exemplo' }));

    expect(writeText).toHaveBeenCalledWith('http://127.0.0.1:15000/api/v1/callbacks/<token>');
  });

  it('o prazo, a ação ao vencer e as prorrogações são editáveis', async () => {
    const onChange = renderForm(stepWith());

    fireEvent.change(screen.getByLabelText(/Prazo para o serviço chamar/), {
      target: { value: '90' },
    });
    expect(lastCallback(onChange).deadlineMinutes).toBe(90);

    fireEvent.change(screen.getByLabelText(/Prorrogações permitidas/), { target: { value: '5' } });
    expect(lastCallback(onChange).maxExtensions).toBe(5);

    await userEvent.click(screen.getByRole('combobox', { name: /Ao vencer o prazo/ }));
    await userEvent.click(screen.getByRole('option', { name: 'Seguir com "sem resposta"' }));
    expect(lastCallback(onChange).onExpire).toBe('Continue');
  });

  it('um prazo acima de 30 dias e prorrogações acima de 10 mostram o erro antes de salvar', () => {
    renderForm(stepWith({}, { deadlineMinutes: 45 * 24 * 60, maxExtensions: 11 }));

    expect(screen.getByText('O prazo máximo é de 30 dias.')).toBeTruthy();
    expect(screen.getByText(/de 0 a 10/)).toBeTruthy();
  });

  it('o erro da API vence o aviso local e os erros gerais aparecem na lista', () => {
    renderForm(stepWith(), {
      'callback.deadlineMinutes': 'O prazo máximo é de 30 dias (API).',
      'callback.failure[0]': 'Use uma condição sobre um campo do que foi recebido.',
    });

    expect(screen.getByText('O prazo máximo é de 30 dias (API).')).toBeTruthy();
    expect(screen.getByText('Use uma condição sobre um campo do que foi recebido.')).toBeTruthy();
  });

  it('liga a validação do remetente com o segredo pelo nome e avisa quando está desligada', async () => {
    const onChange = renderForm(stepWith());
    expect(screen.getByText('Sem validação do remetente')).toBeTruthy();

    await userEvent.click(screen.getByRole('switch', { name: 'Validar o remetente' }));

    expect(lastCallback(onChange).sender).toEqual({
      kind: 'HmacSha256',
      header: 'X-Signature',
      secretName: '',
    });
  });

  it('com remetente, escolhe o segredo do cofre pelo nome e nunca mostra valor', async () => {
    const onChange = renderForm(
      stepWith({}, { sender: { kind: 'HmacSha256', header: 'X-Signature', secretName: '' } }),
    );

    await userEvent.click(screen.getByRole('combobox', { name: /Segredo do cofre/ }));
    await userEvent.click(screen.getByRole('option', { name: 'ASSINATURA' }));

    expect(lastCallback(onChange).sender?.secretName).toBe('ASSINATURA');
    expect(screen.queryByText('Sem validação do remetente')).toBeNull();
  });

  it('adiciona uma condição de falha sobre o corpo recebido', async () => {
    const onChange = renderForm(stepWith());

    await userEvent.click(screen.getByRole('button', { name: /Adicionar condição/ }));

    expect(lastCallback(onChange).failure).toHaveLength(1);
    expect(lastCallback(onChange).failure[0].kind).toBe('Field');
  });

  it('em repetição por item mostra o prazo total máximo (itens × prazo)', () => {
    renderForm(
      stepWith(
        { repeat: { sourceStepKey: 'lista', field: 'itens', maxItems: 3 } },
        { deadlineMinutes: 24 * 60 },
      ),
    );

    expect(screen.getByText('Prazo total da repetição')).toBeTruthy();
    expect(screen.getByText(/até 3 dias \(itens × prazo\)/)).toBeTruthy();
  });

  it('sem repetição não mostra o aviso do prazo total', () => {
    renderForm(stepWith());

    expect(screen.queryByText('Prazo total da repetição')).toBeNull();
  });
});

describe('StepPanel com callback', () => {
  it('ao escolher o tipo HTTP com callback nasce o formulário de callback e some o do Claude', async () => {
    const onChange = vi.fn();
    const step: StepDocument = { key: 'a', name: 'A', instruction: 'x', actionType: 'Free' };
    render(
      <MemoryRouter>
        <ToastProvider>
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
        </ToastProvider>
      </MemoryRouter>,
    );

    await userEvent.click(screen.getByRole('combobox', { name: /Tipo de ação/ }));
    await userEvent.click(screen.getByRole('option', { name: 'HTTP com callback' }));

    expect(onChange).toHaveBeenCalledWith(
      expect.objectContaining({
        actionType: 'HttpCallback',
        callback: emptyCallback(),
        http: null,
        polling: null,
      }),
    );
  });

  it('mostra o formulário de callback para a etapa desse tipo, sem permissões e sem perfil de modelo', () => {
    const step = stepWith();
    render(
      <MemoryRouter>
        <ToastProvider>
          <StepPanel
            step={step}
            steps={[step]}
            profiles={[]}
            workspaces={[]}
            destinations={[]}
            isStart
            variables={[]}
            onWorkspacesChanged={vi.fn()}
            onChange={vi.fn()}
            onRename={vi.fn()}
            onRemove={vi.fn()}
          />
        </ToastProvider>
      </MemoryRouter>,
    );

    expect(screen.getByText('Validação do remetente (opcional)')).toBeTruthy();
    expect(screen.queryByRole('tab', { name: 'Permissões' })).toBeNull();
    expect(screen.queryByText('Perfil de modelo')).toBeNull();
  });
});
