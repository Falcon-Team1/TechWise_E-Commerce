import { Component, type ErrorInfo, type ReactNode } from 'react';
import { Button } from './ui/Button';
import { Container } from './ui/Layout';

interface ErrorBoundaryProps {
  children: ReactNode;
}

interface ErrorBoundaryState {
  error: Error | null;
}

/**
 * Last-resort render boundary. Async failures are handled by `ErrorState`;
 * this catches unexpected rendering errors so the page never goes blank.
 */
export class ErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState> {
  state: ErrorBoundaryState = { error: null };

  static getDerivedStateFromError(error: Error): ErrorBoundaryState {
    return { error };
  }

  componentDidCatch(error: Error, info: ErrorInfo): void {
    console.error('Unhandled UI error', error, info.componentStack);
  }

  render() {
    if (this.state.error) {
      return (
        <Container>
          <div className="stack stack--4" style={{ padding: '56px 0' }}>
            <div className="eyebrow">Unexpected error</div>
            <h1>The interface could not be rendered</h1>
            <p className="muted" style={{ maxWidth: '64ch' }}>
              The shell caught a rendering error instead of leaving a blank page. Reload to recover.
              If the problem persists, the technical message below is safe to share.
            </p>
            <pre
              className="mono"
              style={{
                background: 'var(--dark)',
                color: '#e4e4e7',
                padding: 16,
                borderRadius: 14,
                overflow: 'auto',
                fontSize: 12,
              }}
            >
              {this.state.error.message}
            </pre>
            <div>
              <Button onClick={() => window.location.reload()}>Reload the application</Button>
            </div>
          </div>
        </Container>
      );
    }

    return this.props.children;
  }
}
