import { ErrorBoundary } from './components/ErrorBoundary';
import { AppRoutes } from './routes/routes';
import { BrowserRouter } from 'react-router-dom';

export function App() {
  return (
    <ErrorBoundary>
      <BrowserRouter>
        <AppRoutes />
      </BrowserRouter>
    </ErrorBoundary>
  );
}
