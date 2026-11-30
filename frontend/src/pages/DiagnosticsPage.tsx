import { useState } from 'react';
import {
  Badge,
  Button,
  ButtonLink,
  Callout,
  Card,
  CardHeader,
  Container,
  ErrorState,
  LoadingState,
  PageHeader,
  PageSection,
  SectionHeader,
} from '../components/ui';
import { Icon } from '../components/ui/Icon';
import { HealthPanel } from '../features/system/HealthPanel';
import { getSystemReadiness } from '../features/system/healthApi';
import { useApiResource } from '../hooks/useApiResource';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { apiRequest } from '../lib/api/client';
import { toApiError, type ApiError } from '../lib/api/errors';
import { toneForStatus } from '../lib/status';
import { environment, env } from '../config/env';
import systemStyles from '../features/system/system.module.css';
import styles from './pages.module.css';

const expectedEndpoints = [
  { method: 'GET', path: '/api/v1/system/health', expected: '200 · application/json' },
  { method: 'GET', path: '/api/v1/system/readiness', expected: '503 until UD-01 + UD-02 · application/json' },
  { method: 'GET', path: '/api/v1/does-not-exist', expected: '404 · application/problem+json' },
  { method: 'GET', path: '/openapi/v1.json', expected: '200 in Development only' },
];

export function DiagnosticsPage() {
  useDocumentTitle('API diagnostics');
  const readiness = useApiResource(getSystemReadiness, { key: 'system-readiness' });

  const [probeError, setProbeError] = useState<ApiError | null>(null);
  const [probeMessage, setProbeMessage] = useState<string | null>(null);
  const [probeLoading, setProbeLoading] = useState(false);

  const runProbe = async () => {
    setProbeLoading(true);
    setProbeError(null);
    setProbeMessage(null);

    try {
      const data = await apiRequest<unknown>('/api/v1/does-not-exist');
      setProbeMessage(`Unexpected success. The route returned: ${JSON.stringify(data)}`);
    } catch (error) {
      setProbeError(toApiError(error));
    } finally {
      setProbeLoading(false);
    }
  };

  return (
    <>
      <PageHeader
        eyebrow="Foundation · System"
        title="API diagnostics"
        lede="Every result on this page comes from a real browser request to the configured ASP.NET Core API. Nothing is mocked; failures are shown as failures."
        breadcrumbs={[{ label: 'Home', to: '/home' }, { label: 'Diagnostics' }]}
        actions={
          <>
            <ButtonLink to="/design-system" variant="secondary" iconLeft={<Icon name="sparkles" size={16} />}>
              Design system
            </ButtonLink>
            <ButtonLink to="/home" variant="ghost" iconLeft={<Icon name="home" size={16} />}>
              Home
            </ButtonLink>
          </>
        }
      />

      <Container>
        {environment.configurationError ? (
          <Callout tone="danger" title="Configuration error">
            {environment.configurationError}
          </Callout>
        ) : null}

        <div className={styles.diagGrid}>
          <div className="stack stack--5">
            <HealthPanel showRaw />

            <Card>
              <CardHeader
                kicker="Readiness"
                title="Readiness probe"
                description="GET /api/v1/system/readiness. A 503 is the honest foundation result: no DBMS (UD-01) or authentication provider (UD-02) has been selected."
                action={
                  <Button
                    variant="secondary"
                    size="sm"
                    iconLeft={<Icon name="refresh" size={14} />}
                    onClick={() => void readiness.reload()}
                    disabled={readiness.isLoading || readiness.isRefreshing}
                  >
                    {readiness.isRefreshing ? 'Refreshing…' : 'Refresh'}
                  </Button>
                }
              />

              {readiness.isLoading ? <LoadingState label="Checking readiness…" /> : null}

              {readiness.error ? (
                <div className="stack stack--4">
                  <Callout tone="danger" title="Readiness request failed">
                    The frontend could not obtain a readiness document from the API. This is a
                    transport or parsing failure, not the expected 503 state.
                  </Callout>
                  <ErrorState
                    error={readiness.error}
                    title="Readiness request failed"
                    description={readiness.error.userMessage}
                    onRetry={() => void readiness.reload()}
                    retryLabel="Retry readiness"
                  />
                </div>
              ) : null}

              {readiness.data ? (
                <>
                  {readiness.data.status !== 'ready' ? (
                    <Callout tone="warning" title="Not ready — expected at this stage">
                      The API returned HTTP 503 with a valid state document. Readiness stays
                      unavailable until the persistence (UD-01) and authentication (UD-02) decisions
                      are made and real probes are registered. The API itself is healthy.
                    </Callout>
                  ) : null}
                  <div className={systemStyles.statusLine} style={{ marginTop: 12 }}>
                    <Badge tone={toneForStatus(readiness.data.status)} dot>
                      {readiness.data.status}
                    </Badge>
                    <span className="text-xs dim">{readiness.data.service}</span>
                  </div>
                  <div className={systemStyles.checks}>
                    {readiness.data.checks.map((check) => (
                      <div className={systemStyles.checkRow} key={check.name}>
                        <span className={systemStyles.checkName}>
                          <Icon name="check-circle" size={15} />
                          {check.name}
                        </span>
                        <span className={systemStyles.checkDetail}>
                          <Badge tone={toneForStatus(check.status)} variant="status" dot>
                            {check.status}
                          </Badge>
                          {check.detail ? ` · ${check.detail}` : null}
                        </span>
                      </div>
                    ))}
                  </div>
                  <details className={systemStyles.rawDetails}>
                    <summary>Raw readiness response</summary>
                    <pre className={systemStyles.codeBlock}>
                      {JSON.stringify(readiness.data, null, 2)}
                    </pre>
                  </details>
                </>
              ) : null}
            </Card>

            <Card>
              <CardHeader
                kicker="Failure path"
                title="Problem+json 404 probe"
                description="Calls a route that does not exist. This proves the client normalises RFC 7807 errors and surfaces a correlation ID."
                action={
                  <Button
                    variant="secondary"
                    size="sm"
                    loading={probeLoading}
                    onClick={() => void runProbe()}
                  >
                    Run 404 probe
                  </Button>
                }
              />

              {probeError ? (
                <div className="stack stack--3">
                  {probeError.status === 404 ? (
                    <Callout tone="success" title="Failure path verified">
                      The API returned 404 with <span className="mono">application/problem+json</span>.
                      The client produced a typed error instead of crashing or showing a fake success.
                    </Callout>
                  ) : null}
                  <ErrorState
                    error={probeError}
                    title="Normalised API error"
                    description={probeError.userMessage}
                    onRetry={() => void runProbe()}
                    retryLabel="Run again"
                  />
                </div>
              ) : null}

              {probeMessage ? (
                <Callout tone="warning" title="Unexpected success">
                  {probeMessage}
                </Callout>
              ) : null}

              {!probeError && !probeMessage ? (
                <p className="text-sm muted">
                  Run the probe to exercise the error contract. The expected result is a 404 problem
                  document with a stable <code>code</code> and a <code>traceId</code>.
                </p>
              ) : null}
            </Card>
          </div>

          <div className="stack stack--5">
            <Card>
              <CardHeader
                kicker="Configuration"
                title="Environment contract"
                description="Only non-secret values are exposed. Every VITE_* value is embedded in the browser bundle."
              />
              <dl className={styles.envList}>
                <dt>API base URL</dt>
                <dd>{env.apiBaseUrl}</dd>
                <dt>Mode</dt>
                <dd>{env.mode}</dd>
                <dt>Development</dt>
                <dd>{env.isDevelopment ? 'yes' : 'no'}</dd>
                <dt>Env banner</dt>
                <dd>{env.showEnvBanner ? 'visible' : 'hidden'}</dd>
                <dt>Config status</dt>
                <dd>{environment.configurationError ? 'invalid' : 'valid'}</dd>
                <dt>API version path</dt>
                <dd>/api/v1</dd>
              </dl>
              <div className={styles.testRow}>
                <Badge tone={environment.configurationError ? 'danger' : 'success'} dot>
                  {environment.configurationError ? 'invalid' : 'valid'}
                </Badge>
                <span className="text-xs dim">
                  <code>VITE_API_BASE_URL</code> must be an absolute http(s) origin.
                </span>
              </div>
            </Card>

            <Card>
              <CardHeader
                kicker="Browser integration"
                title="CORS and origin allow-list"
                description="The browser enforces CORS. A successful health panel is direct evidence that the configured frontend origin is allowed."
              />
              <div className={systemStyles.checks}>
                <div className={systemStyles.checkRow}>
                  <span className={systemStyles.checkName}>
                    <Icon name="globe" size={15} />
                    Frontend origin
                  </span>
                  <span className={systemStyles.checkDetail}>
                    {typeof window !== 'undefined' ? window.location.origin : '—'}
                  </span>
                </div>
                <div className={systemStyles.checkRow}>
                  <span className={systemStyles.checkName}>
                    <Icon name="server" size={15} />
                    API origin
                  </span>
                  <span className={systemStyles.checkDetail}>
                    {env.apiBaseUrl || 'Same origin (relative /api requests)'}
                  </span>
                </div>
                <div className={systemStyles.checkRow}>
                  <span className={systemStyles.checkName}>
                    <Icon name="shield-check" size={15} />
                    Allowed in Development
                  </span>
                  <span className={systemStyles.checkDetail}>
                    Configured backend CORS origins (development only)
                  </span>
                </div>
              </div>
              <Callout tone="info" title="Deny by default" className="mt-4">
                If <code>Cors:AllowedOrigins</code> is empty, the backend denies every browser origin.
                There is no wildcard fallback.
              </Callout>
            </Card>

            <Card>
              <CardHeader
                kicker="Contract"
                title="Expected API surface"
                description="The foundation exposes diagnostics only — no business endpoints."
              />
              <div className={systemStyles.checks}>
                {expectedEndpoints.map((endpoint) => (
                  <div className={systemStyles.checkRow} key={endpoint.path}>
                    <span className={systemStyles.checkName}>
                      <Badge variant="tag">{endpoint.method}</Badge>
                      <span className="mono text-xs">{endpoint.path}</span>
                    </span>
                    <span className={systemStyles.checkDetail}>{endpoint.expected}</span>
                  </div>
                ))}
              </div>
            </Card>
          </div>
        </div>
      </Container>

      <PageSection tight>
        <Container>
          <SectionHeader
            headingLevel={3}
            kicker="Stopping the backend"
            title="How to verify the failure state"
            description="Stop the API process and refresh this page. The health and readiness cards switch to a network error with a retry action; the shell and navigation remain usable."
          />
          <Callout tone="warning" title="No fake fallback">
            A fixture fallback would make the foundation look healthier than it is. The client
            surfaces network, timeout, aborted, HTTP, parse, and configuration failures as distinct
            kinds.
          </Callout>
        </Container>
      </PageSection>
    </>
  );
}
