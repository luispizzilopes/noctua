import { useCallback } from 'react';
import {
  assistantService,
  type CreateFromAssistantPayload,
} from '../services/assistant/assistantService';
import { useMutation } from './useMutation';

export function useCreateFromAssistant() {
  return useMutation(
    useCallback((payload: CreateFromAssistantPayload) => assistantService.create(payload), []),
  );
}
