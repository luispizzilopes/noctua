import { beforeEach, describe, expect, it, vi } from 'vitest';
import api from '../api/api';
import { emailService } from './emailService';

vi.mock('../api/api', () => ({
  default: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() },
}));

const http = vi.mocked(api);

describe('emailService', () => {
  beforeEach(() => vi.resetAllMocks());

  it('trata 404 da configuração de e-mail da automação como "sem configuração"', async () => {
    http.get.mockResolvedValue({ status: 404, data: { code: 'Email.RuleNotFound' } });

    expect(await emailService.getAutomationEmail('a1')).toBeNull();
    expect(http.get).toHaveBeenCalledWith(
      '/api/v1/automations/a1/email',
      expect.objectContaining({ validateStatus: expect.any(Function) }),
    );
  });

  it('devolve a configuração existente', async () => {
    http.get.mockResolvedValue({ status: 200, data: { automationId: 'a1', enabled: true } });

    expect(await emailService.getAutomationEmail('a1')).toEqual({
      automationId: 'a1',
      enabled: true,
    });
  });

  it('só considera 200 e 404 como respostas esperadas da configuração', async () => {
    http.get.mockResolvedValue({ status: 200, data: {} });
    await emailService.getAutomationEmail('a1');

    const { validateStatus } = http.get.mock.calls[0][1] as {
      validateStatus: (status: number) => boolean;
    };
    expect(validateStatus(200)).toBe(true);
    expect(validateStatus(404)).toBe(true);
    expect(validateStatus(500)).toBe(false);
    expect(validateStatus(401)).toBe(false);
  });

  it('envia o teste da conta para o destinatário informado', async () => {
    http.post.mockResolvedValue({ data: undefined });

    await emailService.testAccount('acc1', 'eu@exemplo.com');

    expect(http.post).toHaveBeenCalledWith('/api/v1/email-accounts/acc1/test', {
      to: 'eu@exemplo.com',
    });
  });
});
