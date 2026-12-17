import { useCallback } from 'react';
import {
  portabilityService,
  type ExportPayload,
  type ImportDecision,
} from '../services/portability/portabilityService';
import { useMutation } from './useMutation';

function download(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}

export function useExport() {
  return useMutation(
    useCallback(async (payload: ExportPayload) => {
      const { blob, fileName } = await portabilityService.exportPackage(payload);
      download(blob, fileName);
      return fileName;
    }, []),
  );
}

export function useAnalyzeImport() {
  return useMutation(useCallback((file: File) => portabilityService.analyzeImport(file), []));
}

export function useConfirmImport() {
  return useMutation(
    useCallback(
      (file: File, hash: string, decisions: ImportDecision[]) =>
        portabilityService.confirmImport(file, hash, decisions),
      [],
    ),
  );
}
