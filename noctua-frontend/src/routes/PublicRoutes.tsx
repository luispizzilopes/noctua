import { Navigate, Outlet } from 'react-router-dom';
import { getToken } from '../services/api/api';

export function PublicRoutes() {
  return getToken() ? <Navigate to="/" replace /> : <Outlet />;
}
