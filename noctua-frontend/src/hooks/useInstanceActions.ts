import { useCallback } from 'react';
import { instanceService } from '../services/instance/instanceService';
import { useMutation } from './useMutation';

export function useTestModel() {
  return useMutation(useCallback((model: string) => instanceService.testModel(model), []));
}

export function useRotateToken() {
  return useMutation(useCallback(() => instanceService.rotateToken(), []));
}
