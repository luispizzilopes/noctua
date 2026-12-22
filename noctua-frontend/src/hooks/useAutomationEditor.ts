import { useCallback, useEffect, useMemo, useState } from 'react';
import { emptyDocument, isDirty } from '../utils/automationDraft';
import type { AutomationResponse } from '../services/automation/automationService';
import type { AutomationDocument } from '../types/automation';
import { useAutomation, useSaveAutomation } from './useAutomation';

// Estado do editor: rascunho local do documento, comparação com o salvo e gravação (documento inteiro).
export function useAutomationEditor(id: string | undefined) {
  const { automation, loading, error, setAutomation, reload } = useAutomation(id);
  const save = useSaveAutomation();
  const [draft, setDraft] = useState<AutomationDocument>(emptyDocument);
  const [baseline, setBaseline] = useState<AutomationDocument>(emptyDocument);

  // Carregou (ou recarregou) do servidor: o rascunho passa a ser o documento salvo.
  useEffect(() => {
    const document = automation?.definition ?? emptyDocument();
    setDraft(document);
    setBaseline(document);
  }, [automation]);

  const update = useCallback((patch: Partial<AutomationDocument>) => {
    setDraft((current) => ({ ...current, ...patch }));
  }, []);

  const dirty = useMemo(() => isDirty(draft, baseline), [draft, baseline]);

  const saveDraft = useCallback(async (): Promise<AutomationResponse | null> => {
    const saved = await save.execute(id, draft);
    if (saved) {
      setAutomation(saved);
      setDraft(saved.definition);
      setBaseline(saved.definition);
    }
    return saved;
  }, [id, draft, save, setAutomation]);

  return {
    automation,
    draft,
    update,
    dirty,
    loading,
    loadError: error,
    saving: save.loading,
    saveErrors: save.errors,
    saveFieldErrors: save.fieldErrors,
    saveDraft,
    reload,
    setAutomation,
  };
}
