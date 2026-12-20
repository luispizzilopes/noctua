import type { PaginatedResult } from '../../types/pagination';
import type { TaskArtifact, TaskRecurrence, TaskRunState } from '../../types/task';
import api from '../api/api';

export type TodoItemStatus = 'Pending' | 'Completed';

export interface TodoListResponse {
  id: string;
  name: string;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface TodoItemResponse {
  id: string;
  todoListId: string;
  position: number;
  title: string;
  summary: string | null;
  runState: TaskRunState | null;
  labels: string[];
  date: string | null;
  artifacts: TaskArtifact[];
  runId: string | null;
  automationId: string | null;
  status: TodoItemStatus;
  completedAtUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  recurrences: TaskRecurrence[];
}

export interface TodoItemPayload {
  title: string;
  summary: string | null;
  labels: string[];
  date: string | null;
  artifacts: TaskArtifact[];
}

export const todoService = {
  async getAll(page = 1, pageSize = 100): Promise<PaginatedResult<TodoListResponse>> {
    const { data } = await api.get<PaginatedResult<TodoListResponse>>('/api/v1/todo-lists', {
      params: { page, pageSize },
    });
    return data;
  },

  async create(name: string): Promise<TodoListResponse> {
    const { data } = await api.post<TodoListResponse>('/api/v1/todo-lists', { name });
    return data;
  },

  async remove(id: string): Promise<void> {
    await api.delete(`/api/v1/todo-lists/${id}`);
  },

  async getItems(id: string): Promise<TodoItemResponse[]> {
    const { data } = await api.get<PaginatedResult<TodoItemResponse>>(
      `/api/v1/todo-lists/${id}/items`,
      {
        // Sem includeCompleted o servidor devolve só os pendentes; a tela mostra o que já foi feito.
        params: { includeCompleted: true, page: 1, pageSize: 100 },
      },
    );
    return data.items;
  },

  async addItem(id: string, payload: TodoItemPayload): Promise<TodoItemResponse> {
    const { data } = await api.post<TodoItemResponse>(`/api/v1/todo-lists/${id}/items`, payload);
    return data;
  },

  async updateItem(
    id: string,
    itemId: string,
    payload: TodoItemPayload,
  ): Promise<TodoItemResponse> {
    const { data } = await api.put<TodoItemResponse>(
      `/api/v1/todo-lists/${id}/items/${itemId}`,
      payload,
    );
    return data;
  },

  async toggleItem(id: string, itemId: string): Promise<TodoItemResponse> {
    const { data } = await api.post<TodoItemResponse>(
      `/api/v1/todo-lists/${id}/items/${itemId}/toggle`,
    );
    return data;
  },

  async moveItem(id: string, itemId: string, index: number): Promise<TodoItemResponse> {
    const { data } = await api.post<TodoItemResponse>(
      `/api/v1/todo-lists/${id}/items/${itemId}/move`,
      { index },
    );
    return data;
  },

  async removeItem(id: string, itemId: string): Promise<void> {
    await api.delete(`/api/v1/todo-lists/${id}/items/${itemId}`);
  },
};
