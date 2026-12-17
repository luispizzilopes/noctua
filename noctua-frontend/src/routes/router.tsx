import { createBrowserRouter } from 'react-router-dom';
import { RouteErrorFallback } from '../components/common';
import { AppLayout } from '../components/layout/AppLayout/AppLayout';
import { NotFoundPage } from '../pages/notfound/NotFoundPage';
import { PlaceholderPage } from '../pages/placeholder/PlaceholderPage';
import { SetupPage } from '../pages/setup/SetupPage';
import { PrivateRoutes } from './PrivateRoutes';

const placeholder = (title: string) => <PlaceholderPage title={title} />;

export const router = createBrowserRouter([
  { path: '/setup', element: <SetupPage /> },
  {
    element: <PrivateRoutes />,
    children: [
      {
        element: <AppLayout />,
        errorElement: <RouteErrorFallback />,
        children: [
          { path: '/', element: placeholder('Painel') },
          { path: '/automations', element: placeholder('Automações') },
          { path: '/automations/new', element: placeholder('Nova automação') },
          { path: '/automations/:id', element: placeholder('Automação') },
          { path: '/runs', element: placeholder('Execuções') },
          { path: '/runs/:id', element: placeholder('Execução') },
          { path: '/boards/:id?', element: placeholder('Quadros') },
          { path: '/todos/:id?', element: placeholder('TODO lists') },
          { path: '/notifications', element: placeholder('Notificações') },
          { path: '/model-profiles', element: placeholder('Perfis de modelo') },
          { path: '/settings', element: placeholder('Configurações') },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
]);
