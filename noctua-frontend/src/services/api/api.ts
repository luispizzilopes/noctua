import axios, { type AxiosError } from 'axios';
import { domains } from '../../data/domains';

const TOKEN_KEY = 'noctua:token';
export const UNAUTHORIZED_EVENT = 'noctua:unauthorized';

export const getToken = (): string | null => {
  try {
    return localStorage.getItem(TOKEN_KEY);
  } catch {
    return null;
  }
};

export const setToken = (token: string) => {
  localStorage.setItem(TOKEN_KEY, token);
};

export const removeToken = () => {
  try {
    localStorage.removeItem(TOKEN_KEY);
  } catch {
    // sem armazenamento disponível: nada a remover
  }
};

const api = axios.create({
  baseURL: domains.api,
  headers: { 'Content-Type': 'application/json' },
});

api.interceptors.request.use((config) => {
  const token = getToken();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

// Token recusado (RN-P09): limpa e avisa; PrivateRoutes leva o usuário a /setup.
api.interceptors.response.use(
  (response) => response,
  (error: AxiosError) => {
    if (error.response?.status === 401 && getToken()) {
      removeToken();
      window.dispatchEvent(new CustomEvent(UNAUTHORIZED_EVENT));
    }
    return Promise.reject(error);
  },
);

export default api;
