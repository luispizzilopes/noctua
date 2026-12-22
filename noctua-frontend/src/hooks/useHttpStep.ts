import { useCallback } from 'react';
import { httpStepService, type HttpPreviewPayload } from '../services/httpStep/httpStepService';
import { useMutation } from './useMutation';

// "Testar requisição" (RN-H14): envia com dados de exemplo, sem salvar a etapa nem criar execução.
export function useHttpPreview() {
  return useMutation(
    useCallback((payload: HttpPreviewPayload) => httpStepService.preview(payload), []),
  );
}
