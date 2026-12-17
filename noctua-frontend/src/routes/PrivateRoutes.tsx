import { useEffect } from 'react';
import { Navigate, Outlet, useNavigate } from 'react-router-dom';
import { getToken, UNAUTHORIZED_EVENT } from '../services/api/api';

// Sem token local (ou com token recusado pela API) o único caminho é /setup (RN-P09).
export function PrivateRoutes() {
  const navigate = useNavigate();

  useEffect(() => {
    const onUnauthorized = () => navigate('/setup', { replace: true, state: { expired: true } });
    window.addEventListener(UNAUTHORIZED_EVENT, onUnauthorized);
    return () => window.removeEventListener(UNAUTHORIZED_EVENT, onUnauthorized);
  }, [navigate]);

  if (!getToken()) return <Navigate to="/setup" replace />;
  return <Outlet />;
}
