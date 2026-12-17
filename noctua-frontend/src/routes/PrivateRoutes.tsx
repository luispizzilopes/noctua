import { useEffect } from 'react';
import { Navigate, Outlet, useNavigate } from 'react-router-dom';
import { InstanceProvider } from '../contexts/InstanceContext';
import { NotificationsProvider } from '../contexts/NotificationsContext';
import { RealtimeProvider } from '../contexts/RealtimeContext';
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
  return (
    <RealtimeProvider>
      <InstanceProvider>
        <NotificationsProvider>
          <Outlet />
        </NotificationsProvider>
      </InstanceProvider>
    </RealtimeProvider>
  );
}
