import type { PaginatedResult } from '../../types/pagination';
import { fetchAllPages } from '../../utils/pagination';
import type { TaskArtifact, TaskRecurrence, TaskRunState } from '../../types/task';
import api from '../api/api';

export interface ColumnResponse {
  id: string;
  name: string;
  position: number;
}

export interface BoardResponse {
  id: string;
  name: string;
  columns: ColumnResponse[];
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface CardResponse {
  id: string;
  boardId: string;
  columnId: string;
  position: number;
  title: string;
  summary: string | null;
  runState: TaskRunState | null;
  labels: string[];
  date: string | null;
  artifacts: TaskArtifact[];
  runId: string | null;
  automationId: string | null;
  movedByUser: boolean;
  archivedAtUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  recurrences: TaskRecurrence[];
}

export interface CardPayload {
  title: string;
  summary: string | null;
  labels: string[];
  date: string | null;
  artifacts: TaskArtifact[];
}

export const boardService = {
  // Todos os quadros, de todas as páginas.
  getAll(): Promise<PaginatedResult<BoardResponse>> {
    return fetchAllPages(async (page, pageSize) => {
      const { data } = await api.get<PaginatedResult<BoardResponse>>('/api/v1/boards', {
        params: { page, pageSize },
      });
      return data;
    });
  },

  async getById(id: string): Promise<BoardResponse> {
    const { data } = await api.get<BoardResponse>(`/api/v1/boards/${id}`);
    return data;
  },

  async create(name: string, columns?: string[]): Promise<BoardResponse> {
    const { data } = await api.post<BoardResponse>('/api/v1/boards', { name, columns });
    return data;
  },

  async rename(id: string, name: string): Promise<BoardResponse> {
    const { data } = await api.put<BoardResponse>(`/api/v1/boards/${id}`, { name });
    return data;
  },

  async remove(id: string): Promise<void> {
    await api.delete(`/api/v1/boards/${id}`);
  },

  async addColumn(id: string, name: string): Promise<BoardResponse> {
    const { data } = await api.post<BoardResponse>(`/api/v1/boards/${id}/columns`, { name });
    return data;
  },

  async reorderColumns(id: string, columnIds: string[]): Promise<BoardResponse> {
    const { data } = await api.put<BoardResponse>(`/api/v1/boards/${id}/columns/order`, {
      columnIds,
    });
    return data;
  },

  async renameColumn(id: string, columnId: string, name: string): Promise<BoardResponse> {
    const { data } = await api.put<BoardResponse>(`/api/v1/boards/${id}/columns/${columnId}`, {
      name,
    });
    return data;
  },

  // Cartões da coluna removida vão para `destinationColumnId` (quando houver).
  async removeColumn(id: string, columnId: string, destinationColumnId?: string): Promise<void> {
    await api.delete(`/api/v1/boards/${id}/columns/${columnId}`, {
      params: { destinationColumnId },
    });
  },

  async getCards(id: string, includeArchived = false): Promise<CardResponse[]> {
    // Todos os cartões, de todas as páginas: um quadro com mais de 100 cartões não pode perder nenhum.
    const all = await fetchAllPages(async (page, pageSize) => {
      const { data } = await api.get<PaginatedResult<CardResponse>>(`/api/v1/boards/${id}/cards`, {
        params: { includeArchived, page, pageSize },
      });
      return data;
    });
    return all.items;
  },

  async createCard(id: string, columnId: string, payload: CardPayload): Promise<CardResponse> {
    const { data } = await api.post<CardResponse>(`/api/v1/boards/${id}/cards`, {
      columnId,
      ...payload,
    });
    return data;
  },

  async updateCard(id: string, cardId: string, payload: CardPayload): Promise<CardResponse> {
    const { data } = await api.put<CardResponse>(`/api/v1/boards/${id}/cards/${cardId}`, payload);
    return data;
  },

  async moveCard(
    id: string,
    cardId: string,
    columnId: string,
    index: number,
  ): Promise<CardResponse> {
    const { data } = await api.post<CardResponse>(`/api/v1/boards/${id}/cards/${cardId}/move`, {
      columnId,
      index,
    });
    return data;
  },

  async archiveCard(id: string, cardId: string): Promise<void> {
    await api.post(`/api/v1/boards/${id}/cards/${cardId}/archive`);
  },

  async removeCard(id: string, cardId: string): Promise<void> {
    await api.delete(`/api/v1/boards/${id}/cards/${cardId}`);
  },
};
