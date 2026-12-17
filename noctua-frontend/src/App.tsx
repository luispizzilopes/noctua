import GlobalStyle from './globalStyle';
import AppRoutes from './routes/AppRoutes';
import { ToastProvider, ErrorBoundary } from './components/common';
import { ThemeProvider } from './contexts/ThemeContext';

function App() {
  return (
    <ThemeProvider>
      <ToastProvider>
        <GlobalStyle />
        <ErrorBoundary>
          <AppRoutes />
        </ErrorBoundary>
      </ToastProvider>
    </ThemeProvider>
  );
}

export default App;
