import type { StepRunResponse } from '../types/run';

// Campos de retorno da etapa em JSON indentado; nulo quando não há nenhum.
export function stepOutputFields(step: StepRunResponse): string | null {
  const json = step.output?.fieldsJson;
  if (!json || json === '{}') return null;
  try {
    return JSON.stringify(JSON.parse(json), null, 2);
  } catch {
    return json;
  }
}
