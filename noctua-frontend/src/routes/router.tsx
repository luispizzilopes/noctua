import { Navigate, createBrowserRouter, useParams } from 'react-router-dom';
import { RouteErrorFallback } from '../components/common';
import { AppLayout } from '../components/layout/AppLayout/AppLayout';
import { NotFoundPage } from '../pages/notfound/NotFoundPage';
import { SetupPage } from '../pages/setup/SetupPage';
import { AssistantPage } from '../pages/assistant/AssistantPage';
import { AutomationsPage } from '../pages/automations/AutomationsPage';
import { AutomationEditorPage } from '../pages/automations/editor/AutomationEditorPage';
import { BoardsPage } from '../pages/boards/BoardsPage';
import { ModelProfilesPage } from '../pages/model-profiles/ModelProfilesPage';
import { DashboardPage } from '../pages/dashboard/DashboardPage';
import { NotificationsPage } from '../pages/notifications/NotificationsPage';
import { TodosPage } from '../pages/todos/TodosPage';
import { RunsPage } from '../pages/runs/RunsPage';
import { SettingsPage } from '../pages/settings/SettingsPage';
import { EmailPage } from '../pages/email/EmailPage';
import { SecretsPage } from '../pages/secrets/SecretsPage';
import { WorkspacesPage } from '../pages/workspaces/WorkspacesPage';
import { ToolsPage } from '../pages/tools/ToolsPage';
import { McpPage } from '../pages/mcp/McpPage';
import { PrivateRoutes } from './PrivateRoutes';

// Os endereços antigos do assistente (RN-I20) levam à tela própria; o de edição já escolhe a automação como alvo.
export function EditWithAssistantRedirect() {
  const { id } = useParams();
  return <Navigate to={`/assistant?automation=${id}`} replace />;
}

export const router = createBrowserRouter([
  { path: '/setup', element: <SetupPage /> },
  {
    element: <PrivateRoutes />,
    children: [
      {
        element: <AppLayout />,
        errorElement: <RouteErrorFallback />,
        children: [
          { path: '/', element: <DashboardPage /> },
          { path: '/automations', element: <AutomationsPage /> },
          { path: '/assistant/:conversationId?', element: <AssistantPage /> },
          { path: '/automations/assistant', element: <Navigate to="/assistant" replace /> },
          { path: '/automations/new', element: <AutomationEditorPage /> },
          { path: '/automations/:id', element: <AutomationEditorPage /> },
          { path: '/automations/:id/assistant', element: <EditWithAssistantRedirect /> },
          { path: '/runs', element: <RunsPage /> },
          { path: '/runs/:id', element: <RunsPage /> },
          { path: '/boards/:id?', element: <BoardsPage /> },
          { path: '/todos/:id?', element: <TodosPage /> },
          { path: '/notifications', element: <NotificationsPage /> },
          { path: '/model-profiles', element: <ModelProfilesPage /> },
          { path: '/workspaces', element: <WorkspacesPage /> },
          { path: '/tools', element: <ToolsPage /> },
          { path: '/mcp', element: <McpPage /> },
          { path: '/email', element: <EmailPage /> },
          { path: '/secrets', element: <SecretsPage /> },
          { path: '/settings', element: <SettingsPage /> },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
]);
